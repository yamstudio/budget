using System.Net;
using System.Net.Http.Json;

using Microsoft.Extensions.DependencyInjection;

using YamStudio.Belfast.WebApi.Controllers;
using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>The security master and matching (docs/portfolio-design.md, 4.5). Every value is invented.</summary>
public class SecurityMasterApiTests(ApiFixture api) : ApiTestBase(api)
{
    private static string Name() => "s" + Guid.NewGuid().ToString("N")[..10];

    private Task<Instrument> SecurityAsync(string symbol, string? cusip = null) =>
        PostAsync<Instrument>("/api/instruments", new { symbol, cusip, name = "Invented " + symbol, isCashEquivalent = false });

    /// <summary>An account whose holdings report lists these printed values.</summary>
    private async Task<string> HoldsAsync(params (string? Symbol, string? Name)[] printed)
    {
        var institution = Name()[..8];
        var db = Services.CreateScope().ServiceProvider.GetRequiredService<BudgetDbContext>();
        db.Snapshots.Add(new Snapshot
        {
            Account = new Account { Institution = institution, Last4 = "0001", DisplayName = "invented" },
            ImportBatch = new ImportBatch { Kind = ImportBatchKind.Import, Sha256 = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"), ReaderVersion = "1", ContentHash = Name(), RecordedAt = DateTimeOffset.UtcNow },
            AsOf = new DateOnly(2030, 1, 1),
            ReportsHoldings = true,
            Lines = [.. printed.Select(p => new SnapshotLine { Symbol = p.Symbol, Name = p.Name, Quantity = 1, Value = 1 })],
        });
        await db.SaveChangesAsync();
        return institution;
    }

    private async Task<List<PendingValue>> PendingAsync(string institution) =>
        [.. (await Client.GetFromJsonAsync<List<PendingValue>>("/api/instrument-aliases/pending"))!.Where(p => p.Institution == institution)];

    private async Task<bool> HeldAsync(int id) =>
        (await Client.GetFromJsonAsync<List<InstrumentRow>>("/api/instruments?asOf=2030-12-31"))!.Single(i => i.InstrumentID == id).Held;

    private async Task AliasAsync(string? institution, AliasKind kind, string value, int? instrumentId, bool removed = false) =>
        (await Client.PostAsJsonAsync("/api/instrument-aliases", new { institution, kind, value, instrumentID = instrumentId, removed })).EnsureSuccessStatusCode();

    [Fact]
    public async Task A_printed_identifier_matches_the_symbol_or_cusip_and_the_rest_wait()
    {
        var (bySymbol, unknown, described) = (Name(), Name(), Name());
        var first = await SecurityAsync(bySymbol);
        var institution = await HoldsAsync((bySymbol, "any words"), (unknown, "a name"), (null, described));

        Assert.True(await HeldAsync(first.InstrumentID));
        var pending = await PendingAsync(institution);
        Assert.Equal(new[] { (AliasKind.Name, described), (AliasKind.Symbol, unknown) }.ToHashSet(), pending.Select(p => (p.Kind, p.Value)).ToHashSet());
        Assert.Equal("a name", pending.Single(p => p.Value == unknown).SampleName);
    }

    [Fact]
    public async Task An_alias_points_a_value_somewhere_or_marks_it_no_security_and_can_be_taken_back()
    {
        var security = await SecurityAsync(Name());
        var (printed, noise) = (Name(), Name());
        var institution = await HoldsAsync((null, printed), (null, noise));
        Assert.False(await HeldAsync(security.InstrumentID));

        await AliasAsync(institution, AliasKind.Name, printed, security.InstrumentID);
        await AliasAsync(null, AliasKind.Name, noise, null);
        Assert.True(await HeldAsync(security.InstrumentID));
        Assert.Empty(await PendingAsync(institution));
        var holding = (await Client.GetFromJsonAsync<List<AccountHoldings>>("/api/holdings"))!.SelectMany(a => a.Holdings);
        Assert.Contains(holding, h => h.InstrumentID == security.InstrumentID && h.Symbol == security.Symbol);
        Assert.Equal(HttpStatusCode.Conflict, (await Client.DeleteAsync($"/api/instruments/{security.InstrumentID}")).StatusCode);

        await AliasAsync(institution, AliasKind.Name, printed, null, removed: true);
        Assert.False(await HeldAsync(security.InstrumentID));
        Assert.Equal(printed, Assert.Single(await PendingAsync(institution)).Value);
    }

    [Fact]
    public async Task Identifiers_are_checked_and_taken_once()
    {
        var symbol = Name();
        await SecurityAsync(symbol);

        var again = await Client.PostAsJsonAsync("/api/instruments", new { symbol, name = "other", isCashEquivalent = false });
        var badCusip = await Client.PostAsJsonAsync("/api/instruments", new { cusip = "000000001", name = "bad", isCashEquivalent = false });
        var seedAgain = await Client.PostAsJsonAsync("/api/instruments/seed", new[] { new { instrument = new { name = "x", isCashEquivalent = false } } });

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badCusip.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, seedAgain.StatusCode);
    }
}
