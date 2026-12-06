using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using YamStudio.Belfast.Migrate;
using YamStudio.Belfast.WebApi.Data;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>The image's migrate executable: what union runs before a new version starts.</summary>
[Collection(ApiCollection.Name)] // the collection's fixture has pointed the connection variable at a local server
public class MigratorTests
{
    private static async Task<(int Code, string Out, string Error)> RunAsync(string connection)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection([new("ConnectionStrings:BudgetDbConnection", connection)]).Build();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = await Migrator.RunAsync(configuration, output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public async Task It_creates_the_schema_and_a_second_run_changes_nothing()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__BudgetDbConnection"))
        {
            Database = $"BudgetTest_{Guid.NewGuid():N}",
        }.ConnectionString;
        await using var db = new BudgetDbContext(new DbContextOptionsBuilder<BudgetDbContext>().UseNpgsql(connection).Options);
        try
        {
            var first = await RunAsync(connection);
            var second = await RunAsync(connection);

            Assert.Equal(0, first.Code);
            Assert.DoesNotContain("applied: 0", first.Out);
            Assert.Equal(0, second.Code);
            Assert.Contains("applied: 0", second.Out);
            Assert.Empty(await db.Database.GetPendingMigrationsAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("Host=db.example.com;Database=app")]
    public async Task Missing_or_remote_database_settings_exit_with_2(string connection)
    {
        var result = await RunAsync(connection);

        Assert.Equal(2, result.Code);
        Assert.NotEmpty(result.Error);
    }

    [Fact]
    public async Task A_database_that_cannot_be_reached_exits_with_1()
    {
        var result = await RunAsync("Host=127.0.0.1;Port=1;Database=app;Timeout=2;Command Timeout=2");

        Assert.Equal(1, result.Code);
        Assert.Contains("migration failed", result.Error);
    }

    [Fact]
    public void A_data_error_is_reported_by_its_code_alone()
    {
        var data = new PostgresException("invalid input syntax: \"1234.56\"", "ERROR", "ERROR", "22P02");
        var schema = new PostgresException("column \"x\" does not exist", "ERROR", "ERROR", "42703");

        Assert.Equal("PostgresException: SQLSTATE 22P02", Migrator.Describe(data));
        Assert.Contains("does not exist", Migrator.Describe(schema));
    }
}
