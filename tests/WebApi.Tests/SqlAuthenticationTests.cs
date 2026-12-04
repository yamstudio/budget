using Microsoft.Data.SqlClient;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>
/// Production connects with "Authentication=Active Directory Default" (managed identity). Since SqlClient 7 the Azure
/// AD providers live in Microsoft.Data.SqlClient.Extensions.Azure; without that package the app starts but every
/// database call fails. Tests use SQL authentication, so only this check guards the package.
/// </summary>
public class SqlAuthenticationTests
{
    [Fact]
    public void ActiveDirectoryDefaultProviderIsRegistered() =>
        Assert.NotNull(SqlAuthenticationProvider.GetProvider(SqlAuthenticationMethod.ActiveDirectoryDefault));
}
