using System.Net.Http.Json;

using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>
/// The database itself refuses to delete a lookup row that entries or budgets still use. The controllers answer 409 first;
/// these tests go around them, because the point is what protects the data when something does.
/// </summary>
public class RestrictedDeletesTests(ApiFixture api) : ApiTestBase(api)
{
    [Fact]
    public async Task No_foreign_key_cascades_or_nulls_on_delete()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BudgetDbContext>();

        // confdeltype: 'r' is RESTRICT (what EF's Restrict becomes) and 'a' NO ACTION; both refuse the delete. 'c' is CASCADE, 'n' SET NULL, 'd' SET DEFAULT. Only the foreign keys of this schema.
        var notRestricted = await db.Database
            .SqlQueryRaw<string>("SELECT conname AS \"Value\" FROM pg_constraint WHERE contype = 'f' AND connamespace = current_schema()::regnamespace AND confdeltype NOT IN ('a', 'r')")
            .ToListAsync();
        var total = await db.Database
            .SqlQueryRaw<int>("SELECT COUNT(*)::int AS \"Value\" FROM pg_constraint WHERE contype = 'f' AND connamespace = current_schema()::regnamespace")
            .SingleAsync();

        Assert.Empty(notRestricted);
        Assert.True(total >= 6, $"expected the six lookup foreign keys, found {total}");
    }

    [Fact]
    public async Task Deleting_a_vendor_that_an_expense_uses_fails_and_keeps_the_expense()
    {
        var (category, vendor, method) = await CreateLookupsAsync();
        var expense = await CreateExpenseAsync(category, vendor, method, 5m, "2008-01-02");

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BudgetDbContext>();
        db.Remove(new Vendor { VendorID = vendor, DisplayName = "x", Description = "x" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        var listed = await Client.GetFromJsonAsync<List<Expense>>("/api/expenses?fromDate=2008-01-01&toDate=2008-01-31");
        Assert.Contains(listed!, e => e.ExpenseID == expense.ExpenseID);
    }

    [Fact]
    public async Task Deleting_an_income_category_that_an_income_uses_fails_and_keeps_the_income()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var category = await PostAsync<IncomeCategory>("/api/income-categories", new { displayName = $"icat-{suffix}", description = "t" });
        var source = await PostAsync<IncomeSource>("/api/income-sources", new { displayName = $"isrc-{suffix}", description = "t" });
        var income = await PostAsync<Income>("/api/incomes", new
        {
            incomeCategoryID = category.IncomeCategoryID,
            incomeSourceID = source.IncomeSourceID,
            amount = 10m,
            date = "2008-01-03",
        });

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BudgetDbContext>();
        db.Remove(new IncomeCategory { IncomeCategoryID = category.IncomeCategoryID, DisplayName = "x", Description = "x" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        var listed = await Client.GetFromJsonAsync<List<Income>>("/api/incomes?fromDate=2008-01-01&toDate=2008-01-31");
        Assert.Contains(listed!, i => i.IncomeID == income.IncomeID);
    }

    [Fact]
    public async Task Deleting_an_expense_category_that_a_budget_uses_fails_and_keeps_the_budget()
    {
        var (category, _, _) = await CreateLookupsAsync();
        var response = await Client.PutAsJsonAsync("/api/budgets", new[] { new { expenseCategoryID = category, month = "2008-01-01", amount = 100m } });
        response.EnsureSuccessStatusCode();

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BudgetDbContext>();
        db.Remove(new ExpenseCategory { ExpenseCategoryID = category, DisplayName = "x", Description = "x" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        var budgets = await Client.GetFromJsonAsync<List<Models.Budget>>("/api/budgets?from=2008-01-01&to=2008-01-31");
        Assert.Contains(budgets!, b => b.ExpenseCategoryID == category);
    }
}
