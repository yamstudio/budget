using System.ComponentModel.DataAnnotations;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>Request records of categories, instrument settings and targets (docs/portfolio-design.md, section 5).</summary>
internal static class PlanRules
{
    /// <summary>A percentage that fits its column exactly.</summary>
    public static bool IsPercent(decimal value) => value is >= 0 and <= 100 && decimal.Round(value, 4) == value;

    public static bool IsDay(DateOnly day) => day.Year is >= 1990 and <= 2100;

    public const string DayMessage = "the day is not plausible.";
}

public sealed record AssetCategoryInput : IValidatableObject
{
    public int? ParentID { get; init; }

    [StringLength(64)]
    public required string Name { get; init; }

    public required int SortOrder { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            yield return new ValidationResult("name must not be blank.", [nameof(Name)]);
        }
    }
}

public sealed partial record InstrumentInput : IValidatableObject
{
    [StringLength(32)]
    public string? Symbol { get; init; }

    public string? Cusip { get; init; }

    public string? Isin { get; init; }

    [StringLength(256)]
    public required string Name { get; init; }

    public required bool IsCashEquivalent { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            yield return new ValidationResult("name must not be blank.", [nameof(Name)]);
        }
        if (!string.IsNullOrWhiteSpace(Cusip) && !IsCusip(Cusip.Trim()))
        {
            yield return new ValidationResult("not a CUSIP (9 characters with a correct check digit).", [nameof(Cusip)]);
        }
        if (!string.IsNullOrWhiteSpace(Isin) && !IsinShape().IsMatch(Isin.Trim()))
        {
            yield return new ValidationResult("not an ISIN (2 letters, 9 characters, a digit).", [nameof(Isin)]);
        }
    }

    public void ApplyTo(Instrument instrument)
    {
        static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        instrument.Symbol = Clean(Symbol);
        instrument.Cusip = Clean(Cusip);
        instrument.Isin = Clean(Isin);
        instrument.Name = Name.Trim();
        instrument.IsCashEquivalent = IsCashEquivalent;
    }

    private static bool IsCusip(string value)
    {
        if (value.Length != 9 || !char.IsAsciiDigit(value[8]) || !value.All(c => char.IsAsciiDigit(c) || char.IsAsciiLetterUpper(c)))
        {
            return false;
        }
        var sum = 0;
        for (var i = 0; i < 8; i++)
        {
            var n = char.IsAsciiDigit(value[i]) ? value[i] - '0' : value[i] - 'A' + 10;
            n *= i % 2 == 0 ? 1 : 2;
            sum += n / 10 + n % 10;
        }
        return (10 - sum % 10) % 10 == value[8] - '0';
    }

    [System.Text.RegularExpressions.GeneratedRegex("^[A-Z]{2}[0-9A-Z]{9}[0-9]$")]
    private static partial System.Text.RegularExpressions.Regex IsinShape();
}

/// <summary>A new version of what a printed value means. No instrument and not removed: it is not a security.</summary>
public sealed record InstrumentAliasInput : IValidatableObject
{
    [StringLength(32)]
    public string? Institution { get; init; }

    public required AliasKind Kind { get; init; }

    [StringLength(256)]
    public required string Value { get; init; }

    public int? InstrumentID { get; init; }

    public bool Removed { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Value) || !Enum.IsDefined(Kind))
        {
            yield return new ValidationResult("an alias needs a kind and a value.", [nameof(Value)]);
        }
        if (Removed && InstrumentID is not null)
        {
            yield return new ValidationResult("a removal names no instrument.", [nameof(InstrumentID)]);
        }
    }
}

/// <summary>One security of the reviewed list the master is first filled from, with the other ways files name it.</summary>
public sealed record SeedAlias(AliasKind Kind, string Value, string? Institution = null);

public sealed record SeedSecurity
{
    [System.ComponentModel.DataAnnotations.Required]
    public required InstrumentInput Instrument { get; init; }

    public IReadOnlyList<SeedAlias> Aliases { get; init; } = [];
}

public sealed record CategoryWeight(int AssetCategoryID, decimal Percent);

public sealed record InstrumentWeightsInput : IValidatableObject
{
    public required DateOnly EffectiveFrom { get; init; }

    /// <summary>Empty: unclassified from that day.</summary>
    [MaxLength(100)]
    public required IReadOnlyList<CategoryWeight> Weights { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!PlanRules.IsDay(EffectiveFrom))
        {
            yield return new ValidationResult(PlanRules.DayMessage, [nameof(EffectiveFrom)]);
        }
        if (Weights.Any(w => w is null || w.Percent == 0 || !PlanRules.IsPercent(w.Percent)))
        {
            yield return new ValidationResult("each weight must be above 0 and at most 100, with four decimals at most.", [nameof(Weights)]);
        }
        else if (Weights.Count > 0 && Weights.Sum(w => w.Percent) != 100)
        {
            yield return new ValidationResult("weights must add up to 100.", [nameof(Weights)]);
        }
        else if (Weights.Select(w => w.AssetCategoryID).Distinct().Count() != Weights.Count)
        {
            yield return new ValidationResult("a category appears twice.", [nameof(Weights)]);
        }
    }
}

public sealed record TargetLineRow(int AssetCategoryID, decimal Percent, int? PreferredInstrumentID = null);

public sealed record TargetSetInput : IValidatableObject
{
    public required DateOnly EffectiveFrom { get; init; }

    public required decimal CashReserve { get; init; }

    [MaxLength(500)]
    public required IReadOnlyList<TargetLineRow> Lines { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!PlanRules.IsDay(EffectiveFrom))
        {
            yield return new ValidationResult(PlanRules.DayMessage, [nameof(EffectiveFrom)]);
        }
        if (CashReserve is < 0 or >= 1_000_000_000_000m || decimal.Round(CashReserve, 2) != CashReserve)
        {
            yield return new ValidationResult("the reserve must be an amount of 0 or more, with two decimals at most.", [nameof(CashReserve)]);
        }
        if (Lines.Any(l => l is null || !PlanRules.IsPercent(l.Percent)))
        {
            yield return new ValidationResult("each proportion must be 0 to 100, with four decimals at most.", [nameof(Lines)]);
        }
        else if (Lines.Select(l => l.AssetCategoryID).Distinct().Count() != Lines.Count)
        {
            yield return new ValidationResult("a category appears twice.", [nameof(Lines)]);
        }
    }
}
