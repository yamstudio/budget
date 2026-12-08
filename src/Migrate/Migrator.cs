using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

using Npgsql;

using YamStudio.Belfast.WebApi.Data;

namespace YamStudio.Belfast.Migrate;

/// <summary>Applies every pending EF migration to the database named by the environment, then exits.</summary>
public static class Migrator
{
    /// <summary>0 on success, 1 when a migration failed, 2 when the database settings are missing or point somewhere not local.</summary>
    public static async Task<int> RunAsync(IConfiguration configuration, TextWriter output, TextWriter error)
    {
        string connection;
        try
        {
            connection = DatabaseConnection.Resolve(configuration);
            LocalDatabaseGuard.EnsureLocal(connection);
        }
        catch (InvalidOperationException e)
        {
            error.WriteLine(e.Message);
            return 2;
        }

        try
        {
            await using var db = new BudgetDbContext(new DbContextOptionsBuilder<BudgetDbContext>().UseNpgsql(connection).Options);
            var pending = (await db.Database.GetPendingMigrationsAsync()).Count();
            await db.Database.MigrateAsync();
            output.WriteLine($"migrations applied: {pending}");
            return 0;
        }
        catch (Exception e)
        {
            error.WriteLine($"migration failed: {Describe(e)}");
            return 1;
        }
    }

    /// <summary>
    /// What the migration prints, which must be safe to show in a public log. Postgres "data exception" messages (SQLSTATE class 22) quote
    /// the value they choked on, so only their code is printed.
    /// </summary>
    public static string Describe(Exception e) =>
        e is PostgresException { SqlState: ['2', '2', ..] } data ? $"{nameof(PostgresException)}: SQLSTATE {data.SqlState}" : $"{e.GetType().Name}: {e.Message}";
}
