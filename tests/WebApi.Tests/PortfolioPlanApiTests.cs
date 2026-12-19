using System.Net;
using System.Net.Http.Json;

using YamStudio.Belfast.WebApi.Controllers;
using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>
/// Categories, instrument settings, weights and targets, with invented names. The top of the category tree is shared by every
/// test, so tests that save targets use categories at 100 of their own and give each set its own day.
/// </summary>
public class PortfolioPlanApiTests(ApiFixture api) : ApiTestBase(api)
{
    private static string Name() => "n" + Guid.NewGuid().ToString("N")[..10];

    private Task<AssetCategory> CategoryAsync(int? parentId = null) =>
        PostAsync<AssetCategory>("/api/asset-categories", new { parentID = parentId, name = Name(), sortOrder = 0 });

    private async Task<int> InstrumentAsync()
    {
        var db = Services.CreateScope().ServiceProvider.GetRequiredService<BudgetDbContext>();
        var instrument = new Instrument { Symbol = Name() };
        db.Instruments.Add(instrument);
        await db.SaveChangesAsync();
        return instrument.InstrumentID;
    }

    private async Task<InstrumentRow> RowAsync(int id, string asOf = "2030-12-31") =>
        (await Client.GetFromJsonAsync<List<InstrumentRow>>($"/api/instruments?asOf={asOf}"))!.Single(i => i.InstrumentID == id);

    private Task<HttpResponseMessage> WeighAsync(int instrumentId, string day, params (int Category, decimal Percent)[] weights) =>
        Client.PostAsJsonAsync($"/api/instruments/{instrumentId}/weights",
            new { effectiveFrom = day, weights = weights.Select(w => new { assetCategoryID = w.Category, percent = w.Percent }) });

    private Task<HttpResponseMessage> SettingsAsync(int instrumentId, bool cash, int? sameAs = null) =>
        Client.PutAsJsonAsync($"/api/instruments/{instrumentId}/settings", new { isCashEquivalent = cash, sameAsInstrumentID = sameAs });

    private Task<HttpResponseMessage> TargetAsync(string day, decimal reserve, params (int Category, decimal Percent, int? Preferred)[] lines) =>
        Client.PostAsJsonAsync("/api/targets", new
        {
            effectiveFrom = day,
            cashReserve = reserve,
            lines = lines.Select(l => new { assetCategoryID = l.Category, percent = l.Percent, preferredInstrumentID = l.Preferred }),
        });

    private async Task<TargetSetRow?> TargetOfAsync(string day) =>
        (await Client.GetFromJsonAsync<List<TargetSetRow>>("/api/targets"))!.SingleOrDefault(s => s.EffectiveFrom == DateOnly.ParseExact(day, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));

    [Fact]
    public async Task The_tree_is_three_levels_deep_and_names_are_unique_among_siblings()
    {
        var top = await CategoryAsync();
        var middle = await CategoryAsync(top.AssetCategoryID);
        var leaf = await CategoryAsync(middle.AssetCategoryID);

        var deeper = await Client.PostAsJsonAsync("/api/asset-categories", new { parentID = leaf.AssetCategoryID, name = Name(), sortOrder = 0 });
        var twin = await Client.PostAsJsonAsync("/api/asset-categories", new { parentID = top.AssetCategoryID, name = middle.Name.ToUpperInvariant(), sortOrder = 0 });
        var loop = await Client.PutAsJsonAsync($"/api/asset-categories/{top.AssetCategoryID}", new { parentID = leaf.AssetCategoryID, name = top.Name, sortOrder = 0 });
        // A branch of two levels does not fit under a second level.
        var other = await CategoryAsync((await CategoryAsync()).AssetCategoryID);
        var tooTall = await Client.PutAsJsonAsync($"/api/asset-categories/{middle.AssetCategoryID}", new { parentID = other.AssetCategoryID, name = middle.Name, sortOrder = 0 });

        Assert.Equal(HttpStatusCode.BadRequest, deeper.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, twin.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, loop.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooTall.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Client.DeleteAsync($"/api/asset-categories/{top.AssetCategoryID}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Client.DeleteAsync($"/api/asset-categories/{leaf.AssetCategoryID}")).StatusCode);
    }

    [Fact]
    public async Task Weights_are_versions_by_day_and_a_used_category_stays_put()
    {
        var (a, b) = (await CategoryAsync(), await CategoryAsync());
        var id = await InstrumentAsync();
        Assert.True((await RowAsync(id)).NeedsWeights);

        (await WeighAsync(id, "2030-01-01", (a.AssetCategoryID, 100))).EnsureSuccessStatusCode();
        (await WeighAsync(id, "2030-03-01", (a.AssetCategoryID, 25), (b.AssetCategoryID, 75))).EnsureSuccessStatusCode();
        // A correction of an earlier day: the later save of that day counts.
        (await WeighAsync(id, "2030-01-01", (b.AssetCategoryID, 100))).EnsureSuccessStatusCode();

        Assert.Equal(new[] { new CategoryWeight(b.AssetCategoryID, 100) }, (await RowAsync(id, "2030-02-01")).Weights);
        Assert.Equal(2, (await RowAsync(id, "2030-03-01")).Weights.Count);
        Assert.Empty((await RowAsync(id, "2029-12-31")).Weights);
        var db = Services.CreateScope().ServiceProvider.GetRequiredService<BudgetDbContext>();
        Assert.Equal(3, db.InstrumentWeightSets.Count(s => s.InstrumentID == id));

        // The superseded version still names a.
        var moved = await Client.PutAsJsonAsync($"/api/asset-categories/{a.AssetCategoryID}", new { parentID = b.AssetCategoryID, name = a.Name, sortOrder = 0 });
        Assert.Equal(HttpStatusCode.Conflict, moved.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Client.DeleteAsync($"/api/asset-categories/{a.AssetCategoryID}")).StatusCode);

        await CategoryAsync(b.AssetCategoryID);
        Assert.True((await RowAsync(id, "2030-02-01")).NeedsWeights);
    }

    [Fact]
    public async Task Weights_are_refused_off_a_leaf_or_off_100()
    {
        var top = await CategoryAsync();
        var leaf = await CategoryAsync(top.AssetCategoryID);
        var id = await InstrumentAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await WeighAsync(id, "2030-01-01", (leaf.AssetCategoryID, 99.9999m))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await WeighAsync(id, "2030-01-01", (top.AssetCategoryID, 100))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await WeighAsync(id, "2030-01-01", (leaf.AssetCategoryID, 50), (leaf.AssetCategoryID, 50))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await WeighAsync(id, "2030-01-01", (-1, 100))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await WeighAsync(-1, "2030-01-01", (leaf.AssetCategoryID, 100))).StatusCode);
    }

    [Fact]
    public async Task A_cash_equivalent_or_a_marked_instrument_takes_no_weights_and_marks_do_not_chain()
    {
        var category = await CategoryAsync();
        var (kept, other, third) = (await InstrumentAsync(), await InstrumentAsync(), await InstrumentAsync());
        (await WeighAsync(kept, "2030-01-01", (category.AssetCategoryID, 100))).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Conflict, (await SettingsAsync(kept, cash: true)).StatusCode);
        (await WeighAsync(kept, "2030-01-01")).EnsureSuccessStatusCode();
        (await SettingsAsync(kept, cash: true)).EnsureSuccessStatusCode();
        Assert.False((await RowAsync(kept)).NeedsWeights);
        Assert.Equal(HttpStatusCode.Conflict, (await WeighAsync(kept, "2030-02-01", (category.AssetCategoryID, 100))).StatusCode);

        (await SettingsAsync(other, cash: false, sameAs: kept)).EnsureSuccessStatusCode();
        Assert.False((await RowAsync(other)).NeedsWeights);
        Assert.Equal(HttpStatusCode.Conflict, (await SettingsAsync(third, cash: false, sameAs: other)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SettingsAsync(kept, cash: false, sameAs: third)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SettingsAsync(third, cash: false, sameAs: third)).StatusCode);
        (await SettingsAsync(other, cash: false)).EnsureSuccessStatusCode();
        Assert.Null((await RowAsync(other)).SameAsInstrumentID);
    }

    /// <summary>Lines for two new top categories beside whatever other tests left at the top, which count as 0.</summary>
    private async Task<(AssetCategory First, AssetCategory Second)> TwoTopsAsync() => (await CategoryAsync(), await CategoryAsync());

    [Fact]
    public async Task Saving_a_day_again_supersedes_it_and_a_removal_is_a_version_too()
    {
        var (a, b) = await TwoTopsAsync();
        var preferred = await InstrumentAsync();
        const string day = "2040-01-01";

        (await TargetAsync(day, 100, (a.AssetCategoryID, 60, preferred), (b.AssetCategoryID, 40, null))).EnsureSuccessStatusCode();
        (await TargetAsync(day, 250.50m, (a.AssetCategoryID, 30, null), (b.AssetCategoryID, 70, null))).EnsureSuccessStatusCode();

        var set = (await TargetOfAsync(day))!;
        Assert.Equal(250.50m, set.CashReserve);
        Assert.Equal((30m, 70m), (set.Lines[0].Percent, set.Lines[1].Percent));

        (await Client.DeleteAsync($"/api/targets/{day}")).EnsureSuccessStatusCode();
        Assert.Null(await TargetOfAsync(day));
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync($"/api/targets/{day}")).StatusCode);
        var db = Services.CreateScope().ServiceProvider.GetRequiredService<BudgetDbContext>();
        Assert.Equal(3, db.TargetSets.Count(s => s.EffectiveFrom == new DateOnly(2040, 1, 1)));
    }

    [Fact]
    public async Task Targets_add_to_100_at_every_level_that_is_divided()
    {
        var (a, b) = await TwoTopsAsync();
        var (x, y) = (await CategoryAsync(a.AssetCategoryID), await CategoryAsync(a.AssetCategoryID));
        const string day = "2041-01-01";
        var instrument = await InstrumentAsync();

        async Task Refused(params (int, decimal, int?)[] lines) => Assert.Equal(HttpStatusCode.BadRequest, (await TargetAsync(day, 0, lines)).StatusCode);

        await Refused((a.AssetCategoryID, 99, null));
        await Refused((a.AssetCategoryID, 100, null));
        await Refused((a.AssetCategoryID, 100, null), (x.AssetCategoryID, 90, null));
        await Refused((b.AssetCategoryID, 100, null), (x.AssetCategoryID, 100, null));
        await Refused((a.AssetCategoryID, 100, instrument), (x.AssetCategoryID, 100, null));
        await Refused((b.AssetCategoryID, 100, -1));
        await Refused((-1, 100, null));
        Assert.Equal(HttpStatusCode.BadRequest, (await TargetAsync(day, -1, (b.AssetCategoryID, 100, null))).StatusCode);

        (await TargetAsync(day, 0, (a.AssetCategoryID, 80, null), (b.AssetCategoryID, 20, null), (x.AssetCategoryID, 50, instrument), (y.AssetCategoryID, 50, null)))
            .EnsureSuccessStatusCode();
    }
}
