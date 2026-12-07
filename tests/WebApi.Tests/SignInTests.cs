using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

using YamStudio.Belfast.WebApi.Auth;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>Sign-in as the app does it: against a stand-in for Entra, with the development switch off.</summary>
public sealed class SignInTests(ApiFixture api) : ApiTestBase(api), IDisposable
{
    private readonly StubIdentityProvider _idp = new();
    private readonly List<IDisposable> _toDispose = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        foreach (var disposable in _toDispose) disposable.Dispose();
        _idp.Dispose();
    }

    private WebApplicationFactory<Program> Factory(params (string Key, string Value)[] settings)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            foreach (var (key, value) in settings) b.UseSetting(key, value);
            b.ConfigureTestServices(s => s.PostConfigure<OpenIdConnectOptions>(SignIn.OidcScheme, o =>
            {
                o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(_idp.Configuration());
                o.Backchannel = new HttpClient(_idp.TokenEndpoint, disposeHandler: false); // the library built its own client already
            }));
        });
        _toDispose.Add(factory);
        return factory;
    }

    private HttpClient SignedOut()
    {
        var client = Factory(StubIdentityProvider.Settings)
            .CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(StubIdentityProvider.PublicUrl), AllowAutoRedirect = false });
        _toDispose.Add(client);
        return client;
    }

    /// <summary>Starts signed out, then comes back from the stand-in with the scenario's code; returns the callback response.</summary>
    private async Task<(HttpResponseMessage Callback, HttpClient Client)> SignInAsync(string scenario, string start = "/")
    {
        var client = SignedOut();
        var challenge = await client.GetAsync(start, Ct);
        var query = QueryHelpers.ParseQuery(challenge.Headers.Location!.Query);
        var code = Uri.EscapeDataString($"{scenario}~{query["nonce"]}");
        var callback = await client.GetAsync($"/signin-oidc?code={code}&state={Uri.EscapeDataString(query["state"]!)}", Ct);
        return (callback, client);
    }

    private static bool SetsSession(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(c => c.StartsWith(SignIn.CookieName + "=", StringComparison.Ordinal));

    [Fact]
    public async Task A_signed_out_page_request_goes_to_Entra_with_PKCE_for_the_public_address()
    {
        var response = await SignedOut().GetAsync("/activity", Ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.Equal("login.example.test", location.Host);
        var query = QueryHelpers.ParseQuery(location.Query);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.False(string.IsNullOrEmpty(query["code_challenge"]));
        Assert.Equal(StubIdentityProvider.ClientId, query["client_id"]);
        Assert.Equal(StubIdentityProvider.PublicUrl + "/signin-oidc", query["redirect_uri"]);
        Assert.DoesNotContain("client_secret", location.Query);
    }

    [Theory]
    [InlineData("GET", "/api/vendors")]
    [InlineData("POST", "/api/vendors")]
    [InlineData("DELETE", "/api/expenses/1")]
    [InlineData("PUT", "/api/budgets")]
    [InlineData("GET", "/api/does-not-exist")]
    public async Task A_signed_out_api_call_is_a_401_and_never_a_redirect(string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = JsonContent.Create(new { }) };

        var response = await SignedOut().SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Theory]
    [InlineData("/health", HttpStatusCode.OK)]
    [InlineData("/manifest.webmanifest", HttpStatusCode.NotFound)] // no built UI in the test host: reachable, just absent
    [InlineData("/logo192.png", HttpStatusCode.NotFound)]
    public async Task The_health_path_and_the_icons_need_no_session(string path, HttpStatusCode expected) =>
        Assert.Equal(expected, (await SignedOut().GetAsync(path, Ct)).StatusCode);

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/index.html")]
    [InlineData("/assets/app.js")]
    [InlineData("/health/")]
    public async Task Everything_else_is_closed_to_a_signed_out_visitor(string path)
    {
        var response = await SignedOut().GetAsync(path, Ct);

        Assert.True(response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Unauthorized, $"{path} answered {(int)response.StatusCode}");
    }

    [Fact]
    public async Task A_script_or_image_asked_for_while_signed_out_is_not_sent_to_Entra()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/assets/app.js");
        request.Headers.Add("Sec-Fetch-Mode", "no-cors");

        var response = await SignedOut().SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task The_owner_signs_in_and_gets_a_secure_session_cookie()
    {
        var (callback, client) = await SignInAsync("ok");

        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        var cookie = callback.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(SignIn.CookieName + "=", StringComparison.Ordinal));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/vendors", Ct)).StatusCode);
    }

    [Fact]
    public async Task The_code_is_redeemed_with_the_PKCE_verifier_and_no_client_secret()
    {
        await SignInAsync("ok");

        var form = _idp.LastTokenRequest!;
        Assert.False(string.IsNullOrEmpty(form["code_verifier"]));
        Assert.Null(form["client_secret"]);
        Assert.Null(form["client_assertion"]);
        Assert.Equal(StubIdentityProvider.PublicUrl + "/signin-oidc", form["redirect_uri"]);
    }

    [Theory]
    [InlineData("other-tenant-claim")]
    [InlineData("other-tenant-issuer")]
    [InlineData("other-user")]
    [InlineData("other-audience")]
    [InlineData("expired")]
    public async Task Anyone_but_the_owner_of_this_tenant_gets_no_session(string scenario)
    {
        var (callback, client) = await SignInAsync(scenario);

        Assert.Equal(HttpStatusCode.Forbidden, callback.StatusCode);
        Assert.False(SetsSession(callback));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/vendors", Ct)).StatusCode);
    }

    [Fact]
    public async Task Signing_in_returns_to_the_page_that_asked_for_it()
    {
        var (callback, _) = await SignInAsync("ok", "/signin?returnUrl=" + Uri.EscapeDataString("/budgets?year=2030"));

        Assert.Equal("/budgets?year=2030", callback.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("/activity?type=income", "/activity?type=income")]
    [InlineData("https://evil.example.com/", "/")]
    [InlineData("//evil.example.com/", "/")]
    [InlineData("/\\evil.example.com/", "/")]
    [InlineData("/\t/evil.example.com/", "/")]
    [InlineData("activity", "/")]
    public void The_return_address_stays_on_this_site(string? asked, string expected) => Assert.Equal(expected, SignIn.LocalPath(asked));

    [Theory]
    [InlineData("TENANT")]
    [InlineData("CLIENT")]
    [InlineData("OWNER")]
    [InlineData("URL")]
    public void Sign_in_that_is_not_fully_configured_stops_the_app_at_start(string missing)
    {
        var key = missing switch { "TENANT" => SignIn.TenantKey, "CLIENT" => SignIn.ClientKey, "OWNER" => SignIn.OwnerKey, _ => "APP_PUBLIC_URL" };
        var factory = Factory([.. StubIdentityProvider.Settings.Select(s => s.Key == key ? (s.Key, "") : s)]);

        Assert.Contains(key, Message(Assert.ThrowsAny<Exception>(() => factory.CreateClient())));
    }

    [Fact]
    public void The_development_switch_is_refused_when_the_platform_socket_is_present()
    {
        var factory = Factory((SignIn.DevFlagKey, "1"), ("APP_SOCKET", Path.Combine(Path.GetTempPath(), $"never-created-{Guid.NewGuid():N}.sock")));

        Assert.Contains("APP_SOCKET", Message(Assert.ThrowsAny<Exception>(() => factory.CreateClient())));
    }

    [Theory]
    [InlineData("cross-site", HttpStatusCode.Forbidden)]
    [InlineData("same-site", HttpStatusCode.Forbidden)] // another app on the same domain
    [InlineData("none", HttpStatusCode.Forbidden)]
    [InlineData("same-origin", HttpStatusCode.OK)]
    [InlineData(null, HttpStatusCode.OK)]
    public async Task A_write_the_browser_says_is_from_elsewhere_is_refused(string? site, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/vendors")
        {
            Content = JsonContent.Create(new { displayName = $"origin-{Guid.NewGuid():N}", description = "test" }),
        };
        if (site is not null) request.Headers.Add("Sec-Fetch-Site", site);

        var response = await Client.SendAsync(request, Ct);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public void A_sign_in_failure_is_logged_by_its_codes_alone()
    {
        var message = "IDX10205: Issuer validation failed. Issuer: 'https://login.example.test/some-tenant'. AADSTS50020: user x@example.com";

        Assert.Equal("IDX10205 AADSTS50020", SignIn.ErrorCodes(message));
    }

    [Fact]
    public void The_image_label_lists_exactly_the_files_the_app_serves_without_a_session()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Containerfile"))) directory = directory.Parent;

        var line = File.ReadAllLines(Path.Combine(directory!.FullName, "Containerfile")).Single(l => l.Contains("union.public-paths=", StringComparison.Ordinal));
        var value = line.Split("union.public-paths=\"", 2)[1].Split('"')[0];

        Assert.Equal(SignIn.PublicAssetPaths.Order(StringComparer.Ordinal), value.Split(',').Order(StringComparer.Ordinal));
    }

    private static string Message(Exception e) => e.InnerException is null ? e.Message : $"{e.Message} | {Message(e.InnerException)}";
}
