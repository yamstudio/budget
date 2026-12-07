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
    public void A_remote_database_is_refused() =>
        Assert.Throws<InvalidOperationException>(() => LocalDatabaseGuard.EnsureLocal("Host=db.example.com;Database=b"));

    [Fact]
    public void A_local_database_passes() => LocalDatabaseGuard.EnsureLocal("Host=/run/postgresql;Database=b");
}
