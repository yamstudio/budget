using Microsoft.EntityFrameworkCore;
using Npgsql;
using YamStudio.Belfast.DataMove;
using YamStudio.Belfast.WebApi.Data;

namespace YamStudio.Belfast.DataMove.Tests;

/// <summary>
/// Synthetic data only. Uses the local dev Postgres server (ConnectionStrings__BudgetDbConnection, as the API tests do) and a
/// throwaway database of its own. The SQL Server read is rehearsed by tools/DataMove/rehearse.zsh, not here.
/// </summary>
public sealed class DataMoveTests : IAsyncLifetime
{
    private string _connection = "";

    public ValueTask InitializeAsync()
    {
        var baseConnection = Environment.GetEnvironmentVariable("ConnectionStrings__BudgetDbConnection")
            ?? throw new InvalidOperationException("ConnectionStrings__BudgetDbConnection is not set; run scripts/test-api.zsh style setup.");
        _connection = new NpgsqlConnectionStringBuilder(baseConnection) { Database = $"DataMoveTest_{Guid.NewGuid():N}" }.ConnectionString;
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = Importer.OpenTarget(_connection);
        await db.Database.EnsureDeletedAsync();
    }

    private static ExportData Synthetic()
    {
        var data = new ExportData(
            [new(7, "Groceries", "g", 1), new(9, "Fun", "f", 2)],
            [new(3, "Salary", "s")],
            [new(4, "Employer", "e")],
            [new(5, "Card", "c")],
            [new(11, "Shop", "s", 1, "1 Main St", "Town", null, "XX", 12.345678m, -98.765432m), new(12, "Online", "o", 2, null, null, null, null, null, null)],
            [
                new(100, 7, 11, 5, 10.10m, new DateOnly(2030, 1, 5), "a"),
                new(101, 7, 12, 5, 20.20m, new DateOnly(2030, 1, 20), null),
                new(150, 9, 11, 5, 0.07m, new DateOnly(2030, 2, 1), null),
            ],
            [new(20, 3, 4, 1000.50m, new DateOnly(2030, 1, 31), null)],
            [new(30, 7, new DateOnly(2030, 1, 1), 300m), new(31, 7, new DateOnly(2030, 2, 1), 310.25m)],
            []
        );
        return data with { SourceTotals = Totals.FromRows(data) };
    }

    [Fact]
    public async Task An_import_keeps_ids_and_verifies_clean_and_new_rows_get_fresh_ids()
    {
        var data = Synthetic();
        await using (var db = Importer.OpenTarget(_connection))
        {
            await Importer.ImportAsync(db, data);
            Assert.Empty(await Verifier.VerifyAsync(db, data));
            Assert.Equal(150, await db.Expenses.MaxAsync(e => e.ExpenseID, cancellationToken: TestContext.Current.CancellationToken));
            Assert.Equal(12.345678m, (await db.Vendors.FindAsync(new object?[] { 11 }, TestContext.Current.CancellationToken))!.Latitude);
        }

        // The sequences were moved past the highest imported id, so the app's next insert does not collide.
        await using var after = Importer.OpenTarget(_connection);
        var next = new WebApi.Models.Vendor { DisplayName = "New", Description = "n" };
        after.Vendors.Add(next);
        await after.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.Equal(13, next.VendorID);
        var expense = new WebApi.Models.Expense { ExpenseCategoryID = 7, VendorID = 11, PaymentMethodID = 5, Amount = 1m, Date = new DateOnly(2030, 3, 1) };
        after.Expenses.Add(expense);
        await after.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.Equal(151, expense.ExpenseID);
    }

    [Fact]
    public async Task The_verifier_reports_a_changed_amount_a_missing_row_and_a_moved_date()
    {
        var data = Synthetic();
        await using var db = Importer.OpenTarget(_connection);
        await Importer.ImportAsync(db, data);

        (await db.Expenses.FindAsync(new object?[] { 100 }, TestContext.Current.CancellationToken))!.Amount = 10.11m;
        db.Incomes.Remove((await db.Incomes.FindAsync(new object?[] { 20 }, TestContext.Current.CancellationToken))!);
        (await db.Budgets.FindAsync(new object?[] { 31 }, TestContext.Current.CancellationToken))!.Month = new DateOnly(2030, 3, 1);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var problems = await Verifier.VerifyAsync(db, data);
        Assert.Contains(problems, p => p.StartsWith("sum:Expense:month:2030-01"));
        Assert.Contains(problems, p => p.StartsWith("sum:Expense:category:7"));
        Assert.Contains(problems, p => p.StartsWith("count:Income"));
        Assert.Contains(problems, p => p.StartsWith("sum:Budget:month:2030-02"));
    }

    [Fact]
    public async Task The_verifier_also_catches_a_file_that_does_not_match_what_the_source_reported()
    {
        var data = Synthetic();
        var truncated = data with { Expenses = data.Expenses.Take(2).ToList() };
        await using var db = Importer.OpenTarget(_connection);
        await Importer.ImportAsync(db, truncated);

        var problems = await Verifier.VerifyAsync(db, truncated with { SourceTotals = data.SourceTotals });

        Assert.Contains(problems, p => p.Contains("source=") && p.Contains("file="));
        Assert.Contains(problems, p => p.Contains("source=") && p.Contains("target="));
    }

    [Fact]
    public async Task The_import_refuses_a_database_that_already_has_data()
    {
        var data = Synthetic();
        await using var db = Importer.OpenTarget(_connection);
        await Importer.ImportAsync(db, data);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Importer.ImportAsync(db, data));
    }

    [Fact]
    public void The_target_must_pass_the_apps_database_guard()
    {
        Assert.Throws<InvalidOperationException>(() => Importer.OpenTarget("Host=db.example.com;Database=x"));
    }

    [Fact]
    public void The_export_file_is_created_mode_600_outside_a_repository_and_round_trips()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"datamove-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "export.json");
            var data = Synthetic();

            ExportFile.Write(path, data);

            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
            var back = ExportFile.Read(path);
            Assert.Empty(Totals.Differences("a", data.SourceTotals, "b", Totals.FromRows(back)));
            Assert.Equal(data.Vendors, back.Vendors);
            Assert.Throws<IOException>(() => ExportFile.Write(path, data)); // never overwrites

            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);
            Assert.Throws<InvalidOperationException>(() => ExportFile.Read(path));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void An_export_path_inside_a_git_repository_is_refused()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"datamove-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(dir, ".git"));
        try
        {
            Assert.Throws<InvalidOperationException>(() => ExportFile.Write(Path.Combine(dir, "export.json"), Synthetic()));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Theory]
    [InlineData("Server=db.example.net;Database=x")]
    [InlineData("Server=tcp:db.example.net,1433;Database=x")]
    public void A_remote_source_is_refused_without_the_explicit_variable(string source)
    {
        var previous = Environment.GetEnvironmentVariable("DATAMOVE_ALLOW_REMOTE_SOURCE");
        try
        {
            Environment.SetEnvironmentVariable("DATAMOVE_ALLOW_REMOTE_SOURCE", null);
            Assert.Throws<InvalidOperationException>(() => SourceReader.EnsureAllowed(source));
        }
        finally
        {
            Environment.SetEnvironmentVariable("DATAMOVE_ALLOW_REMOTE_SOURCE", previous);
        }
    }

    [Fact]
    public void A_local_source_is_allowed() => SourceReader.EnsureAllowed("Server=127.0.0.1,14334;Database=x;User Id=sa;Password=p");
}
