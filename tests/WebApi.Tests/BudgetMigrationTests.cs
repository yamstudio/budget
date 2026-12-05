using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using YamStudio.Belfast.WebApi.Data;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>
/// The one-time migration from FromDate/ToDate budget rows to one row per category and month, run on a private database that
/// is first brought to the old shape and filled with synthetic rows (docs/budgets.md, "One-time migration").
/// </summary>
[Collection(ApiCollection.Name)]
public class BudgetMigrationTests(ApiFixture api)
{
    private const string OldShape = "20261130004926_AddVendorLocation";

    private BudgetDbContext CreatePrivateContext()
    {
        Assert.NotNull(api.Services); // makes sure the fixture is running: it sets the connection variable below
        // The fixture keeps the test server's connection string in this variable while it runs; only the database name changes.
        var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__BudgetDbConnection"))
        {
            InitialCatalog = $"BudgetMigration_{Guid.NewGuid():N}",
        };
        LocalDatabaseGuard.EnsureSafe(builder.ConnectionString);
        return new BudgetDbContext(new DbContextOptionsBuilder<BudgetDbContext>().UseSqlServer(builder.ConnectionString).Options);
    }

    private static void InsertOldRows(BudgetDbContext db, params (string category, decimal amount, string from, string to)[] rows)
    {
        foreach (var name in rows.Select(r => r.category).Distinct())
        {
            db.Database.ExecuteSql($"INSERT INTO [ExpenseCategory] ([DisplayName], [Description], [Necessity]) VALUES ({name}, {"test"}, 0)");
        }
        foreach (var (category, amount, from, to) in rows)
        {
            db.Database.ExecuteSql(
                $"INSERT INTO [Budget] ([ExpenseCategoryID], [Amount], [FromDate], [ToDate]) SELECT [ExpenseCategoryID], {amount}, {from}, {to} FROM [ExpenseCategory] WHERE [DisplayName] = {category}"
            );
        }
    }

    private static Dictionary<string, List<(string month, decimal amount)>> ReadByCategory(BudgetDbContext db) =>
        db.Budgets.Join(db.ExpenseCategories, b => b.ExpenseCategoryID, c => c.ExpenseCategoryID, (b, c) => new { c.DisplayName, b.Month, b.Amount })
            .AsEnumerable()
            .GroupBy(r => r.DisplayName)
            .ToDictionary(g => g.Key, g => g.OrderBy(r => r.Month).Select(r => (r.Month.ToString("yyyy-MM"), r.Amount)).ToList());

    [Fact]
    public async Task Old_ranges_are_expanded_into_months_and_totals_are_kept()
    {
        await using var db = CreatePrivateContext();
        try
        {
            db.GetService<IMigrator>().Migrate(OldShape);
            InsertOldRows(
                db,
                ("whole year", 1200m, "2001-01-01", "2001-12-31"),
                ("three months", 100m, "2001-01-01", "2001-03-31"), // 33.34 + 33.33 + 33.33
                ("unaligned", 90m, "2002-01-20", "2002-03-05"), // every touched month counts as a whole month
                ("overlapping", 60m, "2003-01-01", "2003-02-28"),
                ("overlapping", 10m, "2003-02-01", "2003-02-28"), // added to February
                ("negative", -100m, "2004-01-01", "2004-03-31"),
                ("backwards", 500m, "2005-06-30", "2005-06-01") // describes no period: dropped
            );

            db.Database.Migrate();
            var rows = ReadByCategory(db);

            Assert.Equal(12, rows["whole year"].Count);
            Assert.All(rows["whole year"], r => Assert.Equal(100m, r.amount));
            Assert.Equal("2001-01", rows["whole year"][0].month);
            Assert.Equal("2001-12", rows["whole year"][11].month);

            Assert.Equal([("2001-01", 33.34m), ("2001-02", 33.33m), ("2001-03", 33.33m)], rows["three months"]);
            Assert.Equal([("2002-01", 30m), ("2002-02", 30m), ("2002-03", 30m)], rows["unaligned"]);
            Assert.Equal([("2003-01", 30m), ("2003-02", 40m)], rows["overlapping"]);
            Assert.Equal([("2004-01", -33.34m), ("2004-02", -33.33m), ("2004-03", -33.33m)], rows["negative"]);
            Assert.False(rows.ContainsKey("backwards"));
            Assert.Empty(db.Database.GetPendingMigrations());
            Assert.Equal(0, db.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [sys].[tables] WHERE [name] = 'BudgetLegacy'").Single()); // staging table is gone
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task A_range_too_long_to_expand_stops_the_migration_and_keeps_the_old_rows()
    {
        await using var db = CreatePrivateContext();
        try
        {
            db.GetService<IMigrator>().Migrate(OldShape);
            InsertOldRows(db, ("long", 1m, "2001-01-01", "2200-12-31"));

            Assert.ThrowsAny<Exception>(() => db.Database.Migrate());

            // The failed migration is still pending (later ones are too: they run in order and never get past it).
            Assert.Contains(db.Database.GetPendingMigrations(), m => m.EndsWith("_BudgetMonthRows", StringComparison.Ordinal));
            Assert.Equal(1, db.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [Budget] WHERE [ToDate] = '2200-12-31'").Single());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
