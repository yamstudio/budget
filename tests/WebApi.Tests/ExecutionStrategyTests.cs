using Microsoft.EntityFrameworkCore;
using YamStudio.Belfast.WebApi.Data;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>
/// Azure SQL drops connections now and then, so the app retries transient SQL errors. This pins that setting; the comment
/// in Program.cs says what must be true of the code for retries to be safe (no hand-opened transactions).
/// </summary>
public class ExecutionStrategyTests(ApiFixture api) : ApiTestBase(api)
{
    [Fact]
    public void The_database_context_retries_transient_failures()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BudgetDbContext>();

        Assert.True(db.Database.CreateExecutionStrategy().RetriesOnFailure);
    }
}
