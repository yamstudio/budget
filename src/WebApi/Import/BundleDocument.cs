using System.Text.Json;
using System.Text.Json.Serialization;

namespace YamStudio.Belfast.WebApi.Import;

// The request records of the import bundle (docs/bundle/schema.json, the contract). Every property the schema requires is
// `required`, so a missing one fails binding; reading refuses unknown properties too. Amounts and dates arrive as strings
// and are checked by BundleValidator, because the contract says exact decimals and ISO days, never JSON numbers.

public sealed record BundleDocument
{
    [JsonPropertyName("schema_version")]
    public required int SchemaVersion { get; init; }
    [JsonPropertyName("source")]
    public required BundleSource Source { get; init; }
    [JsonPropertyName("accounts")]
    public required List<BundleAccountBlock> Accounts { get; init; }
}

public sealed record BundleSource
{
    [JsonPropertyName("sha256")]
    public required string Sha256 { get; init; }
    /// <summary><c>statement</c> or <c>export</c>.</summary>
    [JsonPropertyName("kind")]
    public string? Kind { get; init; }
    [JsonPropertyName("reader_version")]
    public required string ReaderVersion { get; init; }
    [JsonPropertyName("period")]
    public required BundlePeriod? Period { get; init; }
}

public sealed record BundlePeriod
{
    [JsonPropertyName("start")]
    public required string? Start { get; init; }
    [JsonPropertyName("end")]
    public required string? End { get; init; }
}

public sealed record BundleAccountRef
{
    [JsonPropertyName("institution")]
    public required string Institution { get; init; }
    [JsonPropertyName("last4")]
    public required string Last4 { get; init; }
}

public sealed record BundleAccountBlock
{
    [JsonPropertyName("account")]
    public required BundleAccountRef Account { get; init; }
    [JsonPropertyName("as_of")]
    public string? AsOf { get; init; }
    [JsonPropertyName("cash")]
    public BundleCash? Cash { get; init; }
    [JsonPropertyName("activity")]
    public List<BundleActivity> Activity { get; init; } = [];
    [JsonPropertyName("holdings")]
    /// <summary>Everything held on the day, when the document reports it (an empty list: nothing held). Absent: it does not say.</summary>
    public List<BundleHolding>? Holdings { get; init; }
    [JsonPropertyName("lots")]
    public List<BundleLot> Lots { get; init; } = [];
    [JsonPropertyName("checks")]
    public List<BundleCheck> Checks { get; init; } = [];
}

public sealed record BundleCash
{
    [JsonPropertyName("opening")]
    public required string? Opening { get; init; }
    [JsonPropertyName("closing")]
    public required string? Closing { get; init; }
    [JsonPropertyName("rows")]
    public required List<BundleCashRow> Rows { get; init; }
}

public sealed record BundleCashRow
{
    [JsonPropertyName("date")]
    public required string? Date { get; init; }
    [JsonPropertyName("amount")]
    public required string Amount { get; init; }
    [JsonPropertyName("balance_after")]
    public required string? BalanceAfter { get; init; }
    [JsonPropertyName("description")]
    public required string Description { get; init; }
    [JsonPropertyName("location")]
    public required BundleLocation Location { get; init; }
    [JsonPropertyName("detail")]
    public Dictionary<string, JsonElement>? Detail { get; init; }
}

public sealed record BundleActivity
{
    [JsonPropertyName("date")]
    public required string? Date { get; init; }
    [JsonPropertyName("action")]
    public required string? Action { get; init; }
    [JsonPropertyName("symbol")]
    public required string? Symbol { get; init; }
    [JsonPropertyName("name")]
    public required string? Name { get; init; }
    [JsonPropertyName("quantity")]
    public required string? Quantity { get; init; }
    [JsonPropertyName("price")]
    public required string? Price { get; init; }
    [JsonPropertyName("amount")]
    public required string? Amount { get; init; }
    [JsonPropertyName("raw")]
    public required string Raw { get; init; }
    [JsonPropertyName("location")]
    public required BundleLocation Location { get; init; }
    [JsonPropertyName("detail")]
    public Dictionary<string, JsonElement>? Detail { get; init; }
}

public sealed record BundleHolding
{
    [JsonPropertyName("symbol")]
    public required string? Symbol { get; init; }
    [JsonPropertyName("name")]
    public required string? Name { get; init; }
    [JsonPropertyName("quantity")]
    public required string Quantity { get; init; }
    [JsonPropertyName("price")]
    public required string? Price { get; init; }
    [JsonPropertyName("value")]
    public required string Value { get; init; }
    [JsonPropertyName("cost")]
    public required string? Cost { get; init; }
    [JsonPropertyName("verified")]
    public required bool Verified { get; init; }
    [JsonPropertyName("location")]
    public required BundleLocation Location { get; init; }
    [JsonPropertyName("detail")]
    public Dictionary<string, JsonElement>? Detail { get; init; }
}

/// <summary>Read and validated, not stored yet: lots are slice 3 (docs/portfolio-design.md, section 9).</summary>
public sealed record BundleLot
{
    [JsonPropertyName("symbol")]
    public required string Symbol { get; init; }
    [JsonPropertyName("acquired")]
    public required string Acquired { get; init; }
    [JsonPropertyName("quantity")]
    public required string Quantity { get; init; }
    [JsonPropertyName("cost")]
    public required string Cost { get; init; }
    [JsonPropertyName("value")]
    public required string? Value { get; init; }
    [JsonPropertyName("location")]
    public required BundleLocation Location { get; init; }
    [JsonPropertyName("detail")]
    public Dictionary<string, JsonElement>? Detail { get; init; }
}

public sealed record BundleCheck
{
    [JsonPropertyName("what")]
    public required string What { get; init; }
    [JsonPropertyName("printed")]
    public required string Printed { get; init; }
    [JsonPropertyName("parsed")]
    public required string Parsed { get; init; }
    [JsonPropertyName("tolerance")]
    public required string Tolerance { get; init; }
}

public sealed record BundleLocation
{
    [JsonPropertyName("page")]
    public required int? Page { get; init; }
    [JsonPropertyName("line")]
    public required int Line { get; init; }
}
