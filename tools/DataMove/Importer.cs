using Microsoft.EntityFrameworkCore;
using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.DataMove;

/// <summary>Writes an export into an empty Postgres database through the app's own context, keeping every id.</summary>
public static class Importer
{
    public static BudgetDbContext OpenTarget(string connectionString)
    {
        LocalDatabaseGuard.EnsureSafe(connectionString);
        // No retry strategy: the import is one explicit transaction and must not run twice.
        return new BudgetDbContext(new DbContextOptionsBuilder<BudgetDbContext>().UseNpgsql(connectionString).Options);
    }

    public static async Task ImportAsync(BudgetDbContext db, ExportData data)
    {
        await db.Database.MigrateAsync();
        if (await db.Expenses.AnyAsync() || await db.Incomes.AnyAsync() || await db.Budgets.AnyAsync() || await db.Vendors.AnyAsync()
            || await db.ExpenseCategories.AnyAsync() || await db.IncomeCategories.AnyAsync() || await db.IncomeSources.AnyAsync() || await db.PaymentMethods.AnyAsync())
        {
            throw new InvalidOperationException("The target database is not empty; the import only fills an empty database.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        db.ExpenseCategories.AddRange(data.ExpenseCategories.Select(r => new ExpenseCategory
        { ExpenseCategoryID = r.Id, DisplayName = r.DisplayName, Description = r.Description, Necessity = (ExpenseNecessity)r.Necessity }));
        db.IncomeCategories.AddRange(data.IncomeCategories.Select(r => new IncomeCategory { IncomeCategoryID = r.Id, DisplayName = r.DisplayName, Description = r.Description }));
        db.IncomeSources.AddRange(data.IncomeSources.Select(r => new IncomeSource { IncomeSourceID = r.Id, DisplayName = r.DisplayName, Description = r.Description }));
        db.PaymentMethods.AddRange(data.PaymentMethods.Select(r => new PaymentMethod { PaymentMethodID = r.Id, DisplayName = r.DisplayName, Description = r.Description }));
        db.Vendors.AddRange(data.Vendors.Select(r => new Vendor
        {
            VendorID = r.Id,
            DisplayName = r.DisplayName,
            Description = r.Description,
            Kind = (VendorKind)r.Kind,
            Address = r.Address,
            City = r.City,
            Region = r.Region,
            Country = r.Country,
            Latitude = r.Latitude,
            Longitude = r.Longitude,
        }));
        db.Expenses.AddRange(data.Expenses.Select(r => new Expense
        {
            ExpenseID = r.Id,
            ExpenseCategoryID = r.ExpenseCategoryId,
            VendorID = r.VendorId,
            PaymentMethodID = r.PaymentMethodId,
            Amount = r.Amount,
            Date = r.Date,
            Note = r.Note,
        }));
        db.Incomes.AddRange(data.Incomes.Select(r => new Income
        { IncomeID = r.Id, IncomeCategoryID = r.IncomeCategoryId, IncomeSourceID = r.IncomeSourceId, Amount = r.Amount, Date = r.Date, Note = r.Note }));
        db.Budgets.AddRange(data.Budgets.Select(r => new WebApi.Models.Budget { BudgetID = r.Id, ExpenseCategoryID = r.ExpenseCategoryId, Month = r.Month, Amount = r.Amount }));
        await db.SaveChangesAsync();

        // The ids were explicit, so the identity sequences are still at 1: move each past its table's highest id.
        foreach (var (table, column) in new[]
        {
            ("ExpenseCategory", "ExpenseCategoryID"), ("IncomeCategory", "IncomeCategoryID"), ("IncomeSource", "IncomeSourceID"), ("PaymentMethod", "PaymentMethodID"),
            ("Vendor", "VendorID"), ("Expense", "ExpenseID"), ("Income", "IncomeID"), ("Budget", "BudgetID"),
        })
        {
#pragma warning disable EF1002 // names come from the literal list above, never from input
            await db.Database.ExecuteSqlRawAsync(
                $"""SELECT setval(pg_get_serial_sequence('"{table}"', '{column}'), COALESCE(MAX("{column}"), 1), MAX("{column}") IS NOT NULL) FROM "{table}" """
            );
#pragma warning restore EF1002
        }
        await transaction.CommitAsync();
    }
}
