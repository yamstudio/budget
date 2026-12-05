using Microsoft.EntityFrameworkCore;
using YamStudio.Belfast.WebApi.Data;

namespace YamStudio.Belfast.DataMove;

/// <summary>Three-way check: what SQL Server reported, what the file holds, and what Postgres holds, by row count and money sum per month and per category.</summary>
public static class Verifier
{
    public static async Task<SortedDictionary<string, decimal>> TargetTotalsAsync(BudgetDbContext db)
    {
        var t = new SortedDictionary<string, decimal>(StringComparer.Ordinal)
        {
            ["count:ExpenseCategory"] = await db.ExpenseCategories.CountAsync(),
            ["count:IncomeCategory"] = await db.IncomeCategories.CountAsync(),
            ["count:IncomeSource"] = await db.IncomeSources.CountAsync(),
            ["count:PaymentMethod"] = await db.PaymentMethods.CountAsync(),
            ["count:Vendor"] = await db.Vendors.CountAsync(),
            ["count:Expense"] = await db.Expenses.CountAsync(),
            ["count:Income"] = await db.Incomes.CountAsync(),
            ["count:Budget"] = await db.Budgets.CountAsync(),
        };
        // Amounts are read back from Postgres and summed here, so any rounding or truncation in storage shows up.
        Totals.AddSums(t, "Expense", (await db.Expenses.Select(e => new SumRow(e.Date, e.ExpenseCategoryID, e.Amount)).ToListAsync()).Select(r => (r.Date, r.Category, r.Amount)));
        Totals.AddSums(t, "Income", (await db.Incomes.Select(i => new SumRow(i.Date, i.IncomeCategoryID, i.Amount)).ToListAsync()).Select(r => (r.Date, r.Category, r.Amount)));
        Totals.AddSums(t, "Budget", (await db.Budgets.Select(b => new SumRow(b.Month, b.ExpenseCategoryID, b.Amount)).ToListAsync()).Select(r => (r.Date, r.Category, r.Amount)));
        return t;
    }

    private sealed record SumRow(DateOnly Date, int Category, decimal Amount);

    /// <returns>The lines describing every difference; empty means the move checks out.</returns>
    public static async Task<List<string>> VerifyAsync(BudgetDbContext db, ExportData file)
    {
        var problems = new List<string>();
        problems.AddRange(Totals.Differences("source", file.SourceTotals, "file", Totals.FromRows(file)));
        problems.AddRange(Totals.Differences("source", file.SourceTotals, "target", await TargetTotalsAsync(db)));
        return problems;
    }
}
