using YamStudio.Belfast.WebApi.Data;

namespace YamStudio.Belfast.WebApi.Tests;

public class LocalDatabaseGuardTests
{
    [Theory]
    [InlineData("Host=localhost;Database=b")]
    [InlineData("Host=LOCALHOST;Database=b")]
    [InlineData("Host=127.0.0.1;Port=5432;Database=b;Username=u;Password=p")]
    [InlineData("Host=::1;Database=b")]
    [InlineData("Host=/run/postgresql;Database=b;Username=u")]
    [InlineData("Host=/var/run/some-app;Username=u;Database=b")]
    public void Unix_sockets_and_loopback_are_local(string connection) => Assert.True(LocalDatabaseGuard.IsLocal(connection));

    [Theory]
    [InlineData("Host=db.example.com;Database=b")]
    [InlineData("Host=10.0.0.5;Database=b")]
    [InlineData("Host=0.0.0.0;Database=b")]
    [InlineData("Host=localhost.example.com;Database=b")]
    [InlineData("Host=run/postgresql;Database=b")] // a relative path is a host name, not a socket directory
    [InlineData("Host=localhost,db.example.com;Database=b")] // one non-local host in a list is enough to refuse
    [InlineData("Database=b")] // no host: not provably local
    [InlineData("")]
    [InlineData(null)]
    public void Everything_else_is_not_local(string? connection) => Assert.False(LocalDatabaseGuard.IsLocal(connection));

    [Fact]
    public void A_remote_host_is_refused_unless_overridden_and_no_app_service_exemption_exists()
    {
        var previous = Environment.GetEnvironmentVariable("BUDGET_ALLOW_REMOTE_DB");
        var site = Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME");
        try
        {
            Environment.SetEnvironmentVariable("BUDGET_ALLOW_REMOTE_DB", null);
            Environment.SetEnvironmentVariable("WEBSITE_SITE_NAME", "anything"); // used to exempt App Service; must do nothing now
            Assert.Throws<InvalidOperationException>(() => LocalDatabaseGuard.EnsureSafe("Host=db.example.com;Database=b"));

            Environment.SetEnvironmentVariable("BUDGET_ALLOW_REMOTE_DB", "1");
            Assert.False(LocalDatabaseGuard.EnsureSafe("Host=db.example.com;Database=b"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("BUDGET_ALLOW_REMOTE_DB", previous);
            Environment.SetEnvironmentVariable("WEBSITE_SITE_NAME", site);
        }
    }

    [Fact]
    public void A_local_database_passes_without_any_override() => Assert.True(LocalDatabaseGuard.EnsureSafe("Host=/run/postgresql;Database=b"));
}
