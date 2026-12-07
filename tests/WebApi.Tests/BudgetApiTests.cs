using System.Globalization;
using System.Net;
using System.Net.Http.Json;

using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>Monthly budgets: one row per category and month, saved in bulk (docs/budgets.md).</summary>
public class BudgetApiTests(ApiFixture api) : ApiTestBase(api)
{
    private sealed record Cell(int ExpenseCategoryID, string Month, decimal? Amount);

    private Task<HttpResponseMessage> SaveAsync(params Cell[] cells) => Client.PutAsJsonAsync("/api/budgets", cells);

    private async Task<List<Budget>> GetAsync(string from, string to) =>
        (await Client.GetFromJsonAsync<List<Budget>>($"/api/budgets?from={from}&to={to}"))!;

    private async Task<int> CreateCategoryIdAsync() => (await CreateLookupsAsync()).categoryId;

    [Fact]
    public async Task Cells_are_created_updated_and_deleted_in_one_call()
    {
        var category = await CreateCategoryIdAsync();
        var created = await SaveAsync(new(category, "2031-01-01", 100m), new(category, "2031-02-01", 110m), new(category, "2031-03-01", 120m));
        created.EnsureSuccessStatusCode();
        var createdRows = (await created.Content.ReadFromJsonAsync<List<Budget>>())!;
        Assert.Equal([100m, 110m, 120m], createdRows.Select(b => b.Amount));

        // Update February, delete March, add April: January is untouched.
        var changed = await SaveAsync(new(category, "2031-02-01", 115m), new(category, "2031-03-01", null), new(category, "2031-04-01", 130m));
        changed.EnsureSuccessStatusCode();
        var stored = (await changed.Content.ReadFromJsonAsync<List<Budget>>())!;
        Assert.Equal(["2031-02-01", "2031-04-01"], stored.Select(b => b.Month.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

        var rows = (await GetAsync("2031-01-01", "2031-12-31")).Where(b => b.ExpenseCategoryID == category).ToList();
        Assert.Equal([("2031-01-01", 100m), ("2031-02-01", 115m), ("2031-04-01", 130m)], rows.Select(b => (b.Month.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), b.Amount)));
        Assert.Equal(createdRows[0].BudgetID, rows[0].BudgetID); // an update keeps the row
    }

    [Fact]
    public async Task Saving_the_same_new_cell_at_once_never_errors_and_leaves_one_row()
    {
        // Two saves can both see "no row" and both insert; the unique index (SQLSTATE 23505) stops the second, which must be a
        // 409 rather than a 500. Whether a given run races or serialises, the outcome is one row and no server error.
        var category = await CreateCategoryIdAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => SaveAsync(new Cell(category, "2032-01-01", 10m + i))));

        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict, $"got {(int)r.StatusCode}"));
        Assert.Contains(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(await GetAsync("2032-01-01", "2032-01-31"), b => b.ExpenseCategoryID == category);
    }

    [Fact]
    public async Task Deleting_a_cell_that_does_not_exist_is_a_no_op_and_zero_is_a_real_budget()
    {
        var category = await CreateCategoryIdAsync();
        (await SaveAsync(new(category, "2032-05-01", null), new(category, "2032-06-01", 0m))).EnsureSuccessStatusCode();

        var rows = (await GetAsync("2032-01-01", "2032-12-31")).Where(b => b.ExpenseCategoryID == category).ToList();
        Assert.Equal(("2032-06-01", 0m), (rows.Single().Month.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), rows.Single().Amount));
    }

    [Fact]
    public async Task The_range_is_widened_to_whole_months()
    {
        var category = await CreateCategoryIdAsync();
        await SaveAsync(new(category, "2033-01-01", 1m), new(category, "2033-02-01", 2m), new(category, "2033-03-01", 3m));

        var middle = (await GetAsync("2033-02-10", "2033-02-20")).Where(b => b.ExpenseCategoryID == category).ToList();
        Assert.Equal(2m, middle.Single().Amount);
    }

    [Theory]
    [InlineData("/api/budgets?from=2033-01-01")]
    [InlineData("/api/budgets?to=2033-01-31")]
    [InlineData("/api/budgets?from=2033-02-01&to=2033-01-31")]
    public async Task A_range_needs_both_ends_in_order(string url)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.GetAsync(url)).StatusCode);
    }

    // The second cell is the bad one; the first is valid, so a pass also proves the valid cell was not saved.
    [Theory]
    [InlineData("not the first of a month", "2034-02-15", 10, false)]
    [InlineData("negative amount", "2034-02-01", -1, false)]
    [InlineData("same month twice in one call", "2034-01-01", 20, false)]
    [InlineData("unknown category", "2034-02-01", 10, true)]
    public async Task A_bad_cell_rejects_the_whole_call(string why, string month, int amount, bool unknownCategory)
    {
        var category = await CreateCategoryIdAsync();

        var response = await SaveAsync(new(category, "2034-01-01", 10m), new(unknownCategory ? int.MaxValue : category, month, amount));

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{why}: got {(int)response.StatusCode}");
        Assert.DoesNotContain(await GetAsync("2034-01-01", "2034-12-31"), b => b.ExpenseCategoryID == category);
    }

    [Fact]
    public async Task A_category_cannot_have_two_rows_for_one_month_even_around_the_api()
    {
        var category = await CreateCategoryIdAsync();
        await SaveAsync(new Cell(category, "2035-01-01", 10m));

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Data.BudgetDbContext>();
        db.Budgets.Add(new Budget { ExpenseCategoryID = category, Month = new DateOnly(2035, 1, 1), Amount = 99m });
        Assert.ThrowsAny<Microsoft.EntityFrameworkCore.DbUpdateException>(() => db.SaveChanges());
    }
}
