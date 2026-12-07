using Microsoft.Extensions.Configuration;

using YamStudio.Belfast.WebApi.Data;

namespace YamStudio.Belfast.WebApi.Tests;

public class DatabaseConnectionTests
{
    private static IConfiguration Config(params (string Key, string? Value)[] settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value))).Build();

    [Fact]
    public void An_explicit_connection_string_wins_over_the_pg_variables()
    {
        var connection = DatabaseConnection.Resolve(
            Config(("ConnectionStrings:BudgetDbConnection", "Host=127.0.0.1;Database=explicit"), ("PGHOST", "/run/pg"), ("PGUSER", "app"), ("PGDATABASE", "app"))
        );

        Assert.Equal("Host=127.0.0.1;Database=explicit", connection);
    }

    [Fact]
    public void The_pg_variables_become_a_local_socket_connection_without_a_password()
    {
        var connection = DatabaseConnection.Resolve(Config(("PGHOST", "/run/postgresql"), ("PGUSER", "app-a"), ("PGDATABASE", "app-a")));

        Assert.True(LocalDatabaseGuard.IsLocal(connection));
        Assert.Contains("Host=/run/postgresql", connection);
        Assert.Contains("Username=app-a", connection);
        Assert.Contains("Database=app-a", connection);
        Assert.DoesNotContain("Password", connection, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(null, "app")]
    [InlineData("app", null)]
    [InlineData("", "app")]
    public void Pghost_needs_a_user_and_a_database(string? user, string? database) =>
        Assert.Throws<InvalidOperationException>(() => DatabaseConnection.Resolve(Config(("PGHOST", "/run/postgresql"), ("PGUSER", user), ("PGDATABASE", database))));

    [Fact]
    public void Nothing_set_is_an_error_that_says_what_to_set() =>
        Assert.Contains("ConnectionStrings__BudgetDbConnection", Assert.Throws<InvalidOperationException>(() => DatabaseConnection.Resolve(Config())).Message);
}
