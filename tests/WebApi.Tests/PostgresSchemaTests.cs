using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>What the Postgres port pinned: the column types money, dates and coordinates must have, and that migrating twice is a no-op.</summary>
public class PostgresSchemaTests(ApiFixture api) : ApiTestBase(api)
{
    [Theory]
    [InlineData("Expense", "Amount", "numeric", 18, 2)]
    [InlineData("Income", "Amount", "numeric", 18, 2)]
    [InlineData("Budget", "Amount", "numeric", 18, 2)]
    [InlineData("Vendor", "Latitude", "numeric", 9, 6)]
    [InlineData("Vendor", "Longitude", "numeric", 9, 6)]
    [InlineData("LedgerEntry", "Amount", "numeric", 28, 10)]
    [InlineData("LedgerEntry", "Quantity", "numeric", 28, 10)]
    [InlineData("SnapshotLine", "Value", "numeric", 28, 10)]
    [InlineData("LedgerEntry", "Date", "date", null, null)]
    [InlineData("Expense", "Date", "date", null, null)]
    [InlineData("Income", "Date", "date", null, null)]
    [InlineData("Budget", "Month", "date", null, null)]
    public async Task Columns_have_the_pinned_types(string table, string column, string type, int? precision, int? scale)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BudgetDbContext>();

        var found = await db.Database
            .SqlQuery<ColumnInfo>(
                $"""SELECT data_type AS "Type", numeric_precision AS "Precision", numeric_scale AS "Scale" FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = {table} AND column_name = {column}"""
            )
            .SingleAsync();

        Assert.Equal(type, found.Type);
        Assert.Equal(precision, found.Precision);
        Assert.Equal(scale, found.Scale);
    }

    [Fact]
    public async Task Migrating_again_changes_nothing()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BudgetDbContext>();
        var before = (await db.Database.GetAppliedMigrationsAsync()).ToList();

        await db.Database.MigrateAsync();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(before, (await db.Database.GetAppliedMigrationsAsync()).ToList());
    }

    private sealed record ColumnInfo(string Type, int? Precision, int? Scale);
}
