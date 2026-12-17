using System.Text.Json;
using System.Text.Json.Nodes;

using Json.Schema;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>The import bundle contract (<c>docs/bundle/schema.json</c>): the invented samples are valid, and each kind of mistake is refused.</summary>
public class BundleSchemaTests
{
    private static readonly string Root = FindRoot();
    private static readonly JsonSchema Schema = JsonSchema.FromText(File.ReadAllText(Path.Combine(Root, "docs", "bundle", "schema.json")));

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "docs", "bundle", "schema.json"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("docs/bundle/schema.json not found above the test binaries");
    }

    private static JsonNode Sample(string name) => JsonNode.Parse(File.ReadAllText(Path.Combine(Root, "docs", "bundle", "samples", name + ".json")))!;

    private static bool IsValid(JsonNode document) => Schema.Evaluate(JsonSerializer.SerializeToElement(document)).IsValid;

    public static TheoryData<string> Samples => ["cash-statement", "brokerage-statement", "export"];

    [Theory]
    [MemberData(nameof(Samples))]
    public void A_sample_document_is_valid(string name) => Assert.True(IsValid(Sample(name)));

    [Fact]
    public void A_document_without_a_source_is_refused()
    {
        var document = Sample("cash-statement");
        document.AsObject().Remove("source");
        Assert.False(IsValid(document));
    }

    [Fact]
    public void An_unknown_top_level_property_is_refused()
    {
        var document = Sample("cash-statement");
        document["note"] = "x";
        Assert.False(IsValid(document));
    }

    [Fact]
    public void A_document_of_another_schema_version_is_refused()
    {
        var document = Sample("cash-statement");
        document["schema_version"] = 2;
        Assert.False(IsValid(document));
    }

    [Theory]
    [InlineData("12,50")]
    [InlineData("1e3")]
    [InlineData("$5.00")]
    [InlineData("")]
    public void An_amount_that_is_not_a_plain_decimal_string_is_refused(string amount)
    {
        var document = Sample("cash-statement");
        document["accounts"]![0]!["cash"]!["rows"]![0]!["amount"] = amount;
        Assert.False(IsValid(document));
    }

    [Fact]
    public void An_amount_that_is_a_json_number_is_refused()
    {
        var document = Sample("cash-statement");
        document["accounts"]![0]!["cash"]!["rows"]![0]!["amount"] = 25.0;
        Assert.False(IsValid(document));
    }

    [Theory]
    [InlineData("2020-3-5")]
    [InlineData("03/05/2020")]
    public void A_date_that_is_not_iso_is_refused(string date)
    {
        var document = Sample("cash-statement");
        document["accounts"]![0]!["cash"]!["rows"]![0]!["date"] = date;
        Assert.False(IsValid(document));
    }

    [Fact]
    public void A_source_hash_that_is_not_sha256_is_refused()
    {
        var document = Sample("cash-statement");
        document["source"]!["sha256"] = "abc";
        Assert.False(IsValid(document));
    }

    [Fact]
    public void A_nested_value_in_detail_is_refused()
    {
        var document = Sample("brokerage-statement");
        document["accounts"]![0]!["activity"]![0]!["detail"]!["nested"] = new JsonObject();
        Assert.False(IsValid(document));
    }

    [Fact]
    public void A_period_flag_that_is_not_a_boolean_is_refused()
    {
        var document = Sample("cash-statement");
        document["source"]!["period"]!["printed"] = "yes";
        Assert.False(IsValid(document));
    }

    [Fact]
    public void A_period_without_the_printed_flag_is_valid()
    {
        var document = Sample("cash-statement");
        document["source"]!["period"]!.AsObject().Remove("printed");
        Assert.True(IsValid(document));
    }

    [Fact]
    public void A_document_with_no_accounts_is_refused()
    {
        var document = Sample("export");
        document["accounts"] = new JsonArray();
        Assert.False(IsValid(document));
    }
}
