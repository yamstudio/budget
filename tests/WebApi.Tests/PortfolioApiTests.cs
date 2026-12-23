using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

using YamStudio.Belfast.WebApi.Controllers;
using YamStudio.Belfast.WebApi.Import;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>The accounts, import and holdings endpoints, with invented documents.</summary>
public class PortfolioApiTests(ApiFixture api) : ApiTestBase(api)
{
    private static string Tag() => "inst" + Guid.NewGuid().ToString("N")[..8];

    private static object AccountBody(string institution, string last4 = "0001", string? closed = null) =>
        new { institution, last4, displayName = "invented", taxTreatment = "Taxable", isTraded = false, closed };

    private static JsonNode Bundle(string institution, string end, string? closing = null, string? holdingValue = null) =>
        JsonNode.Parse($$"""
        {
          "schema_version": 1,
          "source": { "sha256": "{{Guid.NewGuid():N}}{{Guid.NewGuid():N}}", "reader_version": "1", "period": { "start": null, "end": "{{end}}" } },
          "accounts": [ {
            "account": { "institution": "{{institution}}", "last4": "0001" },
            "as_of": "{{end}}",
            "cash": {{(closing is null ? "null" : $$"""{ "opening": null, "closing": "{{closing}}", "rows": [] }""")}},
            {{(holdingValue is null ? "\"checks\": []" : $$"""
            "holdings": [
              { "symbol": "EXF", "name": "Example Fund", "quantity": "2", "price": null, "value": "{{holdingValue}}", "cost": null,
                "verified": false, "location": { "page": 1, "line": 1 } }
            ]
            """)}}
          } ]
        }
        """)!;

    private async Task<ImportCommit> CommitAsync(JsonNode bundle) => await PostAsync<ImportCommit>("/api/imports", bundle);

    private async Task<AccountHoldings> HoldingsAsync(int accountId) =>
        (await Client.GetFromJsonAsync<List<AccountHoldings>>("/api/holdings"))!.Single(h => h.AccountID == accountId);

    [Fact]
    public async Task An_unknown_account_is_previewed_as_unmapped_then_imported_once_created()
    {
        var tag = Tag();
        var bundle = Bundle(tag, "2020-03-31", closing: "10.00", holdingValue: "25.00");

        var before = await PostAsync<ImportPreview>("/api/imports/preview", bundle);
        Assert.Equal(new AccountKey(tag, "0001"), Assert.Single(before.UnmappedAccounts));
        Assert.Null((await CommitAsync(bundle)).ImportBatchID);

        var account = await PostAsync<Account>("/api/accounts", AccountBody(tag));
        Assert.NotNull((await CommitAsync(bundle)).ImportBatchID);
        Assert.Equal(ImportOutcome.AlreadyImported, (await CommitAsync(bundle)).Preview.Outcome);

        var held = await HoldingsAsync(account.AccountID);
        Assert.Equal((new DateOnly(2020, 3, 31), 10.00m), (held.CashAsOf!.Value, held.Cash!.Value));
        Assert.Equal(25.00m, Assert.Single(held.Holdings).Value);
    }

    [Fact]
    public async Task Holdings_and_cash_each_come_from_their_latest_day_and_a_revert_brings_the_earlier_one_back()
    {
        var tag = Tag();
        var account = await PostAsync<Account>("/api/accounts", AccountBody(tag));
        await CommitAsync(Bundle(tag, "2020-02-29", closing: "1.00", holdingValue: "20.00"));
        var march = await CommitAsync(Bundle(tag, "2020-03-31", holdingValue: "30.00"));
        await CommitAsync(Bundle(tag, "2020-01-31", closing: "5.00", holdingValue: "10.00"));

        var held = await HoldingsAsync(account.AccountID);
        Assert.Equal((new DateOnly(2020, 3, 31), 30.00m), (held.HoldingsAsOf!.Value, held.Holdings.Single().Value));
        Assert.Equal((new DateOnly(2020, 2, 29), 1.00m), (held.CashAsOf!.Value, held.Cash!.Value));

        var revert = $"/api/imports/{march.ImportBatchID}/revert";
        Assert.Equal(HttpStatusCode.NoContent, (await Client.PostAsync(revert, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Client.PostAsync(revert, null)).StatusCode);
        Assert.Equal(20.00m, (await HoldingsAsync(account.AccountID)).Holdings.Single().Value);
        Assert.NotNull((await Client.GetFromJsonAsync<List<ImportSummary>>("/api/imports"))!.Single(i => i.ImportBatchID == march.ImportBatchID).RevertedAt);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.PostAsync("/api/imports/0/revert", null)).StatusCode);
    }

    [Fact]
    public async Task An_account_nothing_was_reported_for_is_unknown_not_zero()
    {
        var account = await PostAsync<Account>("/api/accounts", AccountBody(Tag()));
        var held = await HoldingsAsync(account.AccountID);
        Assert.Null(held.HoldingsAsOf);
        Assert.Null(held.CashAsOf);
        Assert.Null(held.Cash);
    }

    [Fact]
    public async Task A_document_with_an_unknown_property_is_refused_without_echoing_it()
    {
        var bundle = Bundle(Tag(), "2020-03-31", closing: "1.00");
        bundle["accounts"]![0]!["account"]!["folder"] = "secretvalue";

        var response = await Client.PostAsJsonAsync("/api/imports/preview", bundle);

        var text = await response.Content.ReadAsStringAsync();
        Assert.Contains("Refused", text);
        Assert.DoesNotContain("secretvalue", text);
    }

    [Theory]
    [InlineData('-')]
    [InlineData(' ')]
    public async Task Text_shaped_like_a_tax_id_is_refused(char separator)
    {
        // Built here so that the source never holds the shape.
        var text = string.Join(separator, new string('0', 3), new string('0', 2), new string('0', 4));
        var bundle = Bundle(Tag(), "2020-03-31", holdingValue: "1.00");
        bundle["accounts"]![0]!["holdings"]![0]!["name"] = text;

        var preview = await PostAsync<ImportPreview>("/api/imports/preview", bundle);

        Assert.Equal(ImportOutcome.Refused, preview.Outcome);
        Assert.DoesNotContain(text, Assert.Single(preview.Problems));
    }

    [Theory]
    [InlineData("name", "2", true)]
    [InlineData("name", "3", false)]
    [InlineData("name", "20", false)]
    public async Task A_long_number_is_refused_unless_it_is_a_cusip_in_a_security_field(string field, string tail, bool accepted)
    {
        // Eight invented digits; "2" is their CUSIP check digit. Built here so that the source holds no long number.
        var number = string.Concat(Enumerable.Range(1, 8)) + tail;
        var bundle = Bundle(Tag(), "2020-03-31", holdingValue: "1.00");
        bundle["accounts"]![0]!["holdings"]![0]![field] = $"Example {number}";

        var preview = await PostAsync<ImportPreview>("/api/imports/preview", bundle);

        Assert.Equal(accepted ? ImportOutcome.New : ImportOutcome.Refused, preview.Outcome);
        Assert.DoesNotContain(number, string.Join(' ', preview.Problems));
    }

    [Fact]
    public async Task A_cash_line_may_not_hold_even_a_cusip()
    {
        var bundle = Bundle(Tag(), "2020-03-31", closing: "1.00");
        bundle["accounts"]![0]!["cash"]!["rows"] = new JsonArray(JsonNode.Parse($$"""
            { "date": "2020-03-01", "amount": "1.00", "balance_after": null, "description": "{{string.Concat(Enumerable.Range(1, 8))}}2",
              "location": { "page": 1, "line": 1 } }
            """));

        Assert.Equal(ImportOutcome.Refused, (await PostAsync<ImportPreview>("/api/imports/preview", bundle)).Outcome);
    }

    [Fact]
    public async Task Two_new_accounts_reported_for_one_day_are_both_listed_as_unmapped()
    {
        var tag = Tag();
        var bundle = Bundle(tag, "2020-03-31", closing: "1.00");
        var second = bundle["accounts"]![0]!.DeepClone();
        second["account"]!["last4"] = "0002";
        bundle["accounts"]!.AsArray().Add(second);

        var preview = await PostAsync<ImportPreview>("/api/imports/preview", bundle);

        Assert.Equal(ImportOutcome.New, preview.Outcome);
        Assert.Equal(2, preview.UnmappedAccounts.Count);
    }

    [Fact]
    public async Task A_price_with_twelve_decimals_is_stored_as_printed()
    {
        var tag = Tag();
        var account = await PostAsync<Account>("/api/accounts", AccountBody(tag));
        var bundle = Bundle(tag, "2020-03-31", holdingValue: "1.00");
        bundle["accounts"]![0]!["holdings"]![0]!["price"] = "1.000000000001";

        await CommitAsync(bundle);

        Assert.Equal(1.000000000001m, (await HoldingsAsync(account.AccountID)).Holdings.Single().Price);
    }

    [Fact]
    public async Task A_later_report_of_nothing_held_replaces_the_holdings_but_silence_does_not()
    {
        var tag = Tag();
        var account = await PostAsync<Account>("/api/accounts", AccountBody(tag));
        await CommitAsync(Bundle(tag, "2020-02-29", holdingValue: "20.00"));
        await CommitAsync(Bundle(tag, "2020-03-31", closing: "1.00"));
        Assert.Single((await HoldingsAsync(account.AccountID)).Holdings);

        var emptied = Bundle(tag, "2020-04-30");
        emptied["accounts"]![0]!["holdings"] = new JsonArray();
        await CommitAsync(emptied);

        var held = await HoldingsAsync(account.AccountID);
        Assert.Equal(new DateOnly(2020, 4, 30), held.HoldingsAsOf);
        Assert.Empty(held.Holdings);
    }

    [Fact]
    public async Task Accounts_are_unique_and_one_with_imports_cannot_be_deleted()
    {
        var tag = Tag();
        var account = await PostAsync<Account>("/api/accounts", AccountBody(tag));
        Assert.Equal(HttpStatusCode.Conflict, (await Client.PostAsJsonAsync("/api/accounts", AccountBody(tag))).StatusCode);
        var other = await PostAsync<Account>("/api/accounts", AccountBody(tag, "0002"));
        Assert.Equal(HttpStatusCode.Conflict, (await Client.PutAsJsonAsync($"/api/accounts/{other.AccountID}", AccountBody(tag))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.PostAsJsonAsync("/api/accounts", new { institution = tag })).StatusCode);

        await CommitAsync(Bundle(tag, "2020-03-31", closing: "1.00"));

        Assert.Equal(HttpStatusCode.Conflict, (await Client.DeleteAsync($"/api/accounts/{account.AccountID}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Client.DeleteAsync($"/api/accounts/{other.AccountID}")).StatusCode);
    }
}
