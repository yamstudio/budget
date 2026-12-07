using System.Net;
using System.Text;

using YamStudio.Belfast.WebApi.Http;

namespace YamStudio.Belfast.WebApi.Tests;

public class RequestLimitTests(ApiFixture fixture) : ApiTestBase(fixture)
{
    [Theory]
    [InlineData("POST", "/api/vendors")]
    [InlineData("PUT", "/api/budgets")]
    public async Task A_body_over_the_limit_is_refused(string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = new StringContent(new string(' ', (int)RequestLimits.ApiBodyLimit + 1), Encoding.UTF8, "application/json"),
        };

        var response = await Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
