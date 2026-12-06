using Microsoft.EntityFrameworkCore;
using Npgsql;
using YamStudio.Belfast.DataMove;
using YamStudio.Belfast.WebApi.Data;

namespace YamStudio.Belfast.DataMove.Tests;

/// <summary>The SQL around the dump, on the local dev Postgres server. The whole script is rehearsed by tools/DataMove/rehearse.zsh.</summary>
public sealed class ChecksTests : IAsyncLifetime
{
    private string _connection = "";
    private List<string> _migrations = [];

    public async ValueTask InitializeAsync()
    {
        var baseConnection = Environment.GetEnvironmentVariable("ConnectionStrings__BudgetDbConnection")
            ?? throw new InvalidOperationException("ConnectionStrings__BudgetDbConnection is not set; run scripts/test-api.zsh style setup.");
        _connection = new NpgsqlConnectionStringBuilder(baseConnection) { Database = $"DataMoveTest_{Guid.NewGuid():N}" }.ConnectionString;
        await using var db = Importer.OpenTarget(_connection);
        await db.Database.MigrateAsync();
        _migrations = db.Database.GetMigrations().ToList();
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = Importer.OpenTarget(_connection);
        await db.Database.EnsureDeletedAsync();
    }

    private static ExportData Data()
    {
        var data = new ExportData([new(7, "Groceries", "g", 1)], [], [], [], [], [], [], [new(30, 7, new DateOnly(2030, 1, 1), 300.25m)], []);
        return data with { SourceTotals = Totals.FromRows(data) };
    }

    // Stands in for the data-only dump: the rows, then the sequence positions.
    private const string Rows = """
        INSERT INTO public."ExpenseCategory" VALUES (7, 'Groceries', 'g', 1);
        INSERT INTO public."Budget" VALUES (30, 7, '2030-01-01', 300.25);
        """;

    private const string Sequences = """
        SELECT setval('public."ExpenseCategory_ExpenseCategoryID_seq"', 7);
        SELECT setval('public."Budget_BudgetID_seq"', 30);
        """;

    /// <summary>Runs the script and returns the SQLSTATE it failed with, or null. psql's own \echo line is left out.</summary>
    private async Task<string?> RunAsync(string dump, ExportData? data = null)
    {
        var after = Checks.After().Replace($"\\echo {Checks.Committed}", "");
        await using var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(_connection) { Pooling = false }.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(Checks.Before(data ?? Data(), _migrations) + dump + after, connection);
        try
        {
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            return null;
        }
        catch (PostgresException e)
        {
            return e.SqlState;
        }
    }

    private async Task<int> BudgetCountAsync()
    {
        await using var db = Importer.OpenTarget(_connection);
        return await db.Budgets.CountAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_matching_load_commits_and_a_second_one_is_refused()
    {
        Assert.Null(await RunAsync(Rows + Sequences));
        Assert.Equal(1, await BudgetCountAsync());

        Assert.Equal(Checks.NotEmpty, await RunAsync(Rows + Sequences));
    }

    [Theory]
    [InlineData("""UPDATE public."Budget" SET "Amount" = 300.26;""")]
    [InlineData("""UPDATE public."Budget" SET "Month" = '2030-02-01';""")]
    [InlineData("""DELETE FROM public."Budget";""")]
    public async Task A_difference_from_the_source_totals_commits_nothing(string damage)
    {
        Assert.Equal(Checks.TotalsDiffer, await RunAsync(Rows + Sequences + damage));
        Assert.Equal(0, await BudgetCountAsync());
    }

    [Fact]
    public async Task A_sequence_left_behind_its_ids_commits_nothing()
    {
        Assert.Equal(Checks.SequenceBehind, await RunAsync(Rows));
        Assert.Equal(0, await BudgetCountAsync());
    }

    [Fact]
    public async Task Another_migration_history_is_refused()
    {
        _migrations.Add("99999999999999_Later");

        Assert.Equal(Checks.SchemaDiffers, await RunAsync(Rows + Sequences));
    }

    [Fact]
    public void Totals_that_could_carry_sql_are_refused()
    {
        var data = Data() with { SourceTotals = new() { ["count:Budget'); DROP TABLE x; --"] = 1 } };

        Assert.Throws<InvalidOperationException>(() => Checks.Before(data, _migrations));
    }
}
