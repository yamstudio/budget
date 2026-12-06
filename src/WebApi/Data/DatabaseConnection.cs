using Npgsql;

namespace YamStudio.Belfast.WebApi.Data;

/// <summary>
/// Where the connection string comes from. Locally and in CI it is <c>ConnectionStrings:BudgetDbConnection</c>
/// (scripts/dev-db.zsh). On union (docs/hosting.md) the platform sets the standard libpq variables instead: <c>PGHOST</c> is the
/// unix-socket directory, <c>PGUSER</c> and <c>PGDATABASE</c> the app's label, and there is no password (peer authentication).
/// </summary>
public static class DatabaseConnection
{
    public const string Name = "BudgetDbConnection";

    /// <summary>The explicit connection string if one is set, otherwise one built from <c>PGHOST</c>, <c>PGUSER</c> and <c>PGDATABASE</c>.</summary>
    public static string Resolve(IConfiguration configuration)
    {
        var explicitConnection = configuration.GetConnectionString(Name);
        if (!string.IsNullOrWhiteSpace(explicitConnection)) return explicitConnection;

        var host = configuration["PGHOST"];
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new InvalidOperationException($"No database is configured: set ConnectionStrings__{Name} (locally: scripts/dev-api.zsh).");
        }

        var user = configuration["PGUSER"];
        var database = configuration["PGDATABASE"];
        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(database))
        {
            throw new InvalidOperationException("PGHOST is set, so PGUSER and PGDATABASE must be too.");
        }

        // Spelled out (not left to Npgsql's own environment defaults) so the local-database guard can read the host.
        return new NpgsqlConnectionStringBuilder { Host = host, Username = user, Database = database }.ConnectionString;
    }
}
