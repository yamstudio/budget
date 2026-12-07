using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Data;

/// <summary>Applies migrations and inserts synthetic data into an empty LOCAL dev database.</summary>
public static class DevSeeder
{
    private static readonly string[] CategoryNames = ["Groceries", "Rent", "Dining", "Transport", "Utilities"];
    private static readonly string[] VendorNames = ["Corner Market", "Landlord LLC", "Noodle House", "Metro", "Power Co"];
    private static readonly string[] MethodNames = ["Credit Card", "Debit Card", "Cash"];
    private static readonly string[] IncomeCategoryNames = ["Salary", "Interest"];
    private static readonly string[] IncomeSourceNames = ["Employer Inc", "Savings Bank"];

    /// <summary>
    /// Only in development, and never on the host: its database is a unix socket, which counts as local to the guard, and
    /// invented rows must not reach it even if the environment name is set wrong.
    /// </summary>
    public static bool ShouldRun(bool isDevelopment, bool isBehindUnion) => isDevelopment && !isBehindUnion;

    public static void MigrateAndSeed(BudgetDbContext db)
    {
        db.Database.Migrate();
        if (db.ExpenseCategories.Any()) return;

        var categories = CategoryNames
            .Select(n => new ExpenseCategory
            {
                DisplayName = n,
                Description = $"Fake {n}",
                Necessity = n == "Dining" ? ExpenseNecessity.Discretionary : ExpenseNecessity.Essential,
            }).ToList();
        var vendors = VendorNames
            .Select(n => new Vendor { DisplayName = n, Description = $"Fake {n}" }).ToList();
        var methods = MethodNames
            .Select(n => new PaymentMethod { DisplayName = n, Description = $"Fake {n}" }).ToList();
        var incomeCategories = IncomeCategoryNames
            .Select(n => new IncomeCategory { DisplayName = n, Description = $"Fake {n}" }).ToList();
        var incomeSources = IncomeSourceNames
            .Select(n => new IncomeSource { DisplayName = n, Description = $"Fake {n}" }).ToList();
        db.AddRange(categories); db.AddRange(vendors); db.AddRange(methods);
        db.AddRange(incomeCategories); db.AddRange(incomeSources);
        db.SaveChanges();

        var rng = new Random(42);
        var start = DateOnly.FromDateTime(DateTime.Today).AddMonths(-6);
        for (var day = 0; day < 180; day++)
        {
            var date = start.AddDays(day);
            for (var i = 0; i < rng.Next(0, 3); i++)
            {
                var k = rng.Next(categories.Count);
                db.Expenses.Add(new Expense
                {
                    ExpenseCategoryID = categories[k].ExpenseCategoryID,
                    VendorID = vendors[k].VendorID,
                    PaymentMethodID = methods[rng.Next(methods.Count)].PaymentMethodID,
                    Amount = Math.Round((decimal)(rng.NextDouble() * 80 + 5), 2),
                    Date = date,
                    Note = "Synthetic data",
                });
            }
            if (date.Day == 1 || date.Day == 15)
            {
                db.Incomes.Add(new Income
                {
                    IncomeCategoryID = incomeCategories[0].IncomeCategoryID,
                    IncomeSourceID = incomeSources[0].IncomeSourceID,
                    Amount = 2500m,
                    Date = date,
                    Note = "Synthetic data",
                });
            }
        }
        // Monthly budgets from the start of the spending history to the end of next year, with two shapes worth seeing:
        // a fixed cost that goes up part-way and a category with a larger December.
        var firstMonth = new DateOnly(start.Year, start.Month, 1);
        var lastMonth = new DateOnly(DateTime.Today.Year + 1, 12, 1);
        foreach (var c in categories)
        {
            for (var month = firstMonth; month <= lastMonth; month = month.AddMonths(1))
            {
                var amount = c.DisplayName switch
                {
                    "Rent" => month < firstMonth.AddMonths(3) ? 1200m : 1250m,
                    "Dining" => month.Month == 12 ? 300m : 150m,
                    _ => 400m,
                };
                db.Budgets.Add(new Models.Budget { ExpenseCategoryID = c.ExpenseCategoryID, Month = month, Amount = amount });
            }
        }
        db.SaveChanges();
    }
}
