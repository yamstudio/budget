using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace YamStudio.Belfast.WebApi.Import;

/// <summary>
/// Reads a bundle from JSON and checks it the way docs/bundle/schema.json does, plus what the database can hold. The server does
/// not trust the loader: an unknown property, a long run of digits in a text field (an account number; a security's CUSIP excepted) or a value too long for
/// its column refuses the whole document. A problem names the field and the reason, never the value.
/// </summary>
public static partial class BundleReader
{
    private const int MaxProblems = 20;

    public static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        WriteIndented = false,
    };

    public static (BundleDocument? Document, List<string> Problems) Read(string json)
    {
        try
        {
            var document = JsonSerializer.Deserialize<BundleDocument>(json, Options);
            if (document is null)
            {
                return (null, ["the document is empty"]);
            }
            var problems = Validate(document);
            return (problems.Count == 0 ? document : null, problems);
        }
        catch (JsonException e)
        {
            return (null, [$"{e.Path ?? "$"}: not valid for the bundle format"]);
        }
    }

    /// <summary>A hash of the document as a reader produced it, to tell whether the same file and version gave the same content.</summary>
    public static string ContentHash(BundleDocument document) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(document, Options))));

    public static List<string> Validate(BundleDocument document)
    {
        var problems = new List<string>();
        void Bad(string path, string reason)
        {
            if (problems.Count < MaxProblems)
            {
                problems.Add($"{path}: {reason}");
            }
        }

        if (document.SchemaVersion != 1)
        {
            Bad("schema_version", "must be 1");
        }
        if (!Sha256Pattern().IsMatch(document.Source.Sha256))
        {
            Bad("source.sha256", "must be 64 lowercase hex digits");
        }
        if (document.Source.Kind is not (null or "statement" or "export"))
        {
            Bad("source.kind", "must be statement or export");
        }
        Text("source.reader_version", document.Source.ReaderVersion, 32, Bad, required: true);
        Day("source.period.start", document.Source.Period?.Start, Bad);
        Day("source.period.end", document.Source.Period?.End, Bad);
        if (document.Accounts.Count == 0)
        {
            Bad("accounts", "must hold at least one account");
        }

        for (var a = 0; a < document.Accounts.Count; a++)
        {
            var block = document.Accounts[a];
            var at = $"accounts[{a}]";
            Text($"{at}.account.institution", block.Account.Institution, 32, Bad, required: true);
            Text($"{at}.account.last4", block.Account.Last4, 16, Bad, required: true);
            Day($"{at}.as_of", block.AsOf, Bad);
            if (block.Cash is { } cash)
            {
                Money($"{at}.cash.opening", cash.Opening, Bad);
                Money($"{at}.cash.closing", cash.Closing, Bad);
                for (var i = 0; i < cash.Rows.Count; i++)
                {
                    var row = cash.Rows[i];
                    var p = $"{at}.cash.rows[{i}]";
                    Day($"{p}.date", row.Date, Bad);
                    Money($"{p}.amount", row.Amount, Bad);
                    Money($"{p}.balance_after", row.BalanceAfter, Bad);
                    Text($"{p}.description", row.Description, 1024, Bad, noDigitRun: true);
                    Location($"{p}.location", row.Location, Bad);
                    Detail($"{p}.detail", row.Detail, Bad);
                }
            }
            for (var i = 0; i < block.Activity.Count; i++)
            {
                var x = block.Activity[i];
                var p = $"{at}.activity[{i}]";
                Day($"{p}.date", x.Date, Bad);
                Text($"{p}.action", x.Action, 256, Bad, noDigitRun: true, cusipAllowed: true);
                Text($"{p}.symbol", x.Symbol, 32, Bad, noDigitRun: true, cusipAllowed: true);
                Text($"{p}.name", x.Name, 256, Bad, noDigitRun: true, cusipAllowed: true);
                Money($"{p}.quantity", x.Quantity, Bad);
                Money($"{p}.price", x.Price, Bad, PriceDecimals);
                Money($"{p}.amount", x.Amount, Bad);
                Text($"{p}.raw", x.Raw, 1024, Bad, noDigitRun: true, cusipAllowed: true);
                Location($"{p}.location", x.Location, Bad);
                Detail($"{p}.detail", x.Detail, Bad);
            }
            for (var i = 0; i < (block.Holdings?.Count ?? 0); i++)
            {
                var h = block.Holdings![i];
                var p = $"{at}.holdings[{i}]";
                Text($"{p}.symbol", h.Symbol, 32, Bad, noDigitRun: true, cusipAllowed: true);
                Text($"{p}.name", h.Name, 256, Bad, noDigitRun: true, cusipAllowed: true);
                Money($"{p}.quantity", h.Quantity, Bad);
                Money($"{p}.price", h.Price, Bad, PriceDecimals);
                Money($"{p}.value", h.Value, Bad);
                Money($"{p}.cost", h.Cost, Bad);
                Location($"{p}.location", h.Location, Bad);
                Detail($"{p}.detail", h.Detail, Bad);
            }
            for (var i = 0; i < block.Lots.Count; i++)
            {
                var l = block.Lots[i];
                var p = $"{at}.lots[{i}]";
                Text($"{p}.symbol", l.Symbol, 32, Bad, noDigitRun: true, cusipAllowed: true);
                Day($"{p}.acquired", l.Acquired, Bad, required: true);
                Money($"{p}.quantity", l.Quantity, Bad);
                Money($"{p}.cost", l.Cost, Bad);
                Money($"{p}.value", l.Value, Bad);
                Location($"{p}.location", l.Location, Bad);
                Detail($"{p}.detail", l.Detail, Bad);
            }
            for (var i = 0; i < block.Checks.Count; i++)
            {
                var c = block.Checks[i];
                var p = $"{at}.checks[{i}]";
                Text($"{p}.what", c.What, 256, Bad, required: true, noDigitRun: true);
                Money($"{p}.printed", c.Printed, Bad);
                Money($"{p}.parsed", c.Parsed, Bad);
                Money($"{p}.tolerance", c.Tolerance, Bad);
            }
        }
        return problems;
    }

    /// <summary>The exact decimal a validated money string holds.</summary>
    public static decimal ToDecimal(string value) => decimal.Parse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    public static DateOnly ToDay(string value) => DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static void Text(string path, string? value, int max, Action<string, string> bad, bool required = false, bool noDigitRun = false, bool cusipAllowed = false)
    {
        if (value is null)
        {
            return;
        }
        if (required && string.IsNullOrWhiteSpace(value))
        {
            bad(path, "must not be blank");
        }
        else if (value.Length > max)
        {
            bad(path, $"longer than {max} characters");
        }
        else if (noDigitRun && HoldsDigitRun(value, cusipAllowed))
        {
            bad(path, "holds a long run of digits");
        }
        else if (noDigitRun && TaxId().IsMatch(value))
        {
            bad(path, "holds something shaped like a tax id");
        }
    }

    private static bool HoldsDigitRun(string value, bool cusipAllowed) => DigitRun().Matches(value).Any(run => !cusipAllowed || !IsCusip(run.Value));

    /// <summary>Nine digits whose last is the CUSIP check digit of the eight before it.</summary>
    private static bool IsCusip(string run)
    {
        if (run.Length != 9)
        {
            return false;
        }
        var sum = 0;
        for (var i = 0; i < 8; i++)
        {
            var digit = (run[i] - '0') * (i % 2 == 0 ? 1 : 2);
            sum += digit / 10 + digit % 10;
        }
        return (10 - sum % 10) % 10 == run[8] - '0';
    }

    private static void Day(string path, string? value, Action<string, string> bad, bool required = false)
    {
        if (value is null)
        {
            if (required)
            {
                bad(path, "is required");
            }
            return;
        }
        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            bad(path, "not an ISO day");
        }
    }

    /// <summary>A price may carry more decimals than an amount of money.</summary>
    private const int PriceDecimals = 12;

    private static void Money(string path, string? value, Action<string, string> bad, int decimals = 10)
    {
        if (value is null)
        {
            return;
        }
        if (!MoneyPattern().IsMatch(value) || !decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number))
        {
            bad(path, "not an exact decimal string");
        }
        else if (number.Scale > decimals || Math.Abs(number) >= (decimals > 10 ? 1e16m : 1e18m))
        {
            // numeric(28,10), or (28,12) for a price; anything else would be rounded or refused by the database, so say it here.
            bad(path, $"more than {decimals} decimals or {28 - decimals} integer digits");
        }
    }

    private static void Location(string path, BundleLocation location, Action<string, string> bad)
    {
        if (location.Line < 1 || location.Page < 1)
        {
            bad(path, "page and line start at 1");
        }
    }

    private static void Detail(string path, Dictionary<string, JsonElement>? detail, Action<string, string> bad)
    {
        if (detail is null)
        {
            return;
        }
        foreach (var (key, value) in detail)
        {
            if (value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
            {
                bad($"{path}.{key}", "must be a plain value");
            }
            else if (value.ValueKind == JsonValueKind.String && value.GetString() is { } text && (text.Length > 256 || HoldsDigitRun(text, cusipAllowed: key == "cusip") || TaxId().IsMatch(text)))
            {
                bad($"{path}.{key}", "too long, or holds a long run of digits or a tax id");
            }
        }
    }

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex Sha256Pattern();

    [GeneratedRegex(@"^-?\d+(\.\d+)?$")]
    private static partial Regex MoneyPattern();

    /// <summary>Nine digits in a row: an account number, not an amount (those carry separators or fewer digits).</summary>
    [GeneratedRegex(@"\d{9,}")]
    private static partial Regex DigitRun();

    /// <summary>Three, two and four digits set apart: the way a tax id is printed, which the digit run does not catch.</summary>
    [GeneratedRegex(@"(?<![\d-])\d{3}[- ]\d{2}[- ]\d{4}(?![\d-])")]
    private static partial Regex TaxId();
}
