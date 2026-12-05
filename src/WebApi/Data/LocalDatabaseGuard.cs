using Npgsql;

namespace YamStudio.Belfast.WebApi.Data;

/// <summary>
/// Refuses to start against a non-local database unless explicitly overridden. This protects production data from local
/// runs, tests and `dotnet ef` commands. Local means a unix-socket directory (a host starting with "/", which is how the
/// production database is reached), localhost, or a loopback address. The override is BUDGET_ALLOW_REMOTE_DB=1; see
/// docs/migrations.md.
/// </summary>
public static class LocalDatabaseGuard
{
    private static readonly string[] LocalHosts = ["localhost", "127.0.0.1", "::1"];

    /// <returns>true if the database is local.</returns>
    public static bool EnsureSafe(string? connectionString)
    {
        var isLocal = IsLocal(connectionString);
        var overridden = Environment.GetEnvironmentVariable("BUDGET_ALLOW_REMOTE_DB") == "1";
        if (!isLocal && !overridden)
        {
            throw new InvalidOperationException(
                "Refusing to use a non-local database. " +
                "Run scripts/dev-api.zsh to use the local dev DB (see CLAUDE.md and docs/migrations.md).");
        }
        return isLocal;
    }

    /// <summary>True only if every host in the string is a unix socket path or loopback; a missing host is not local.</summary>
    public static bool IsLocal(string? connectionString)
    {
        var host = new NpgsqlConnectionStringBuilder(connectionString ?? "").Host;
        if (string.IsNullOrWhiteSpace(host)) return false;
        return host.Split(',').Select(h => h.Trim()).All(h => h.StartsWith('/') || LocalHosts.Contains(h, StringComparer.OrdinalIgnoreCase));
    }
}
