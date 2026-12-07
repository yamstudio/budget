using Npgsql;

namespace YamStudio.Belfast.WebApi.Data;

/// <summary>
/// Refuses to start against a non-local database. This protects real data from local runs, tests and `dotnet ef` commands.
/// Local means a unix-socket directory (a host starting with "/", which is how the production database is reached),
/// localhost, or a loopback address. There is no override.
/// </summary>
public static class LocalDatabaseGuard
{
    private static readonly string[] LocalHosts = ["localhost", "127.0.0.1", "::1"];

    /// <summary>Throws unless the connection string is local.</summary>
    public static void EnsureLocal(string? connectionString)
    {
        if (!IsLocal(connectionString))
        {
            throw new InvalidOperationException(
                "Refusing to use a non-local database. " +
                "Run scripts/dev-api.zsh to use the local dev DB (see CLAUDE.md and docs/migrations.md).");
        }
    }

    /// <summary>True only if every host in the string is a unix socket path or loopback; a missing host is not local.</summary>
    public static bool IsLocal(string? connectionString)
    {
        var host = new NpgsqlConnectionStringBuilder(connectionString ?? "").Host;
        if (string.IsNullOrWhiteSpace(host)) return false;
        return host.Split(',').Select(h => h.Trim()).All(h => h.StartsWith('/') || LocalHosts.Contains(h, StringComparer.OrdinalIgnoreCase));
    }
}
