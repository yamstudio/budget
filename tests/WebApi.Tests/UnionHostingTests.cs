using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using YamStudio.Belfast.WebApi.Data;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>How the app behaves on union (docs/hosting.md): the platform's variables, the edge's headers, health and the built UI.</summary>
public sealed class UnionHostingTests(ApiFixture api) : ApiTestBase(api), IDisposable
{
    private const string PublicUrl = "https://app-a.example.com";
    private readonly string _scratch = Directory.CreateTempSubdirectory("belfast-hosting-").FullName;

    public void Dispose() => Directory.Delete(_scratch, recursive: true);

    private static WebApplicationFactory<Program> Factory(string environment = "Testing", params (string Key, string Value)[] settings) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment(environment);
            // The platform socket refuses the development switch, so these hosts are configured with invented sign-in settings.
            if (settings.Any(s => s.Key == "APP_SOCKET"))
            {
                foreach (var (key, value) in StubIdentityProvider.Settings) b.UseSetting(key, value);
            }
            foreach (var (key, value) in settings) b.UseSetting(key, value);
        });

    private static HttpRequestMessage Get(string path, string host = "app-a.example.com", string? proto = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Host = host;
        if (proto is not null) request.Headers.Add("X-Forwarded-Proto", proto);
        return request;
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_is_200_when_the_database_answers() =>
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("/health", Ct)).StatusCode);

    [Fact]
    public async Task Health_is_503_without_detail_when_the_database_cannot_be_reached()
    {
        await using var factory = Factory(settings: ("ConnectionStrings:BudgetDbConnection", "Host=127.0.0.1;Port=1;Database=app;Timeout=1"));

        var response = await factory.CreateClient().GetAsync("/health", Ct);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("127.0.0.1", body);
        Assert.DoesNotContain("Npgsql", body);
    }

    [Fact]
    public async Task The_app_answers_only_to_the_host_in_its_public_url()
    {
        await using var factory = Factory(settings: ("APP_PUBLIC_URL", PublicUrl));
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Get("/health"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(Get("/health", "other.example.org"), Ct)).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_forwarded_proto_is_believed_only_behind_the_platform_socket(bool behindUnion)
    {
        (string Key, string Value)[] settings = behindUnion ? [("APP_SOCKET", Path.Combine(_scratch, "app.sock"))] : [];
        await using var factory = Factory("Production", [("APP_PUBLIC_URL", PublicUrl), .. settings]);
        var client = factory.CreateClient();

        var response = await client.SendAsync(Get("/health", proto: "https"), Ct);

        // HSTS is only sent on a request the app believes was HTTPS.
        Assert.Equal(behindUnion, response.Headers.Contains("Strict-Transport-Security"));
    }

    [Fact]
    public async Task A_socket_file_left_behind_is_removed_at_start()
    {
        var socket = Path.Combine(_scratch, "app.sock");
        await File.WriteAllTextAsync(socket, "", Ct);

        await using var factory = Factory(settings: ("APP_SOCKET", socket));
        _ = factory.CreateClient();

        Assert.False(File.Exists(socket));
    }

    [Fact]
    public async Task Cookie_keys_are_kept_in_the_data_directory()
    {
        await using var factory = Factory(settings: ("APP_DATA", _scratch));
        _ = factory.CreateClient();

        _ = factory.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("test").Protect("x");

        Assert.NotEmpty(Directory.GetFiles(Path.Combine(_scratch, "keys"), "*.xml"));
    }

    [Fact]
    public async Task The_built_ui_is_served_without_letting_a_shared_cache_keep_it()
    {
        Directory.CreateDirectory(Path.Combine(_scratch, "assets"));
        await File.WriteAllTextAsync(Path.Combine(_scratch, "index.html"), "<title>shell</title>", Ct);
        await File.WriteAllTextAsync(Path.Combine(_scratch, "assets", "app-1234.js"), "// built", Ct);
        await File.WriteAllTextAsync(Path.Combine(_scratch, "manifest.webmanifest"), "{}", Ct);
        await using var factory = Factory(settings: ("BUDGET_UI_ROOT", _scratch));
        var client = factory.CreateClient();

        foreach (var page in new[] { "/", "/activity", "/index.html" })
        {
            var response = await client.GetAsync(page, Ct);
            Assert.Contains("shell", await response.Content.ReadAsStringAsync(Ct));
            Assert.True(response.Headers.CacheControl is { Private: true, NoCache: true });
        }
        var manifest = await client.GetAsync("/manifest.webmanifest", Ct);
        Assert.Equal("application/manifest+json", manifest.Content.Headers.ContentType?.MediaType);
        var asset = await client.GetAsync("/assets/app-1234.js", Ct);
        Assert.True(asset.Headers.CacheControl is { Private: true, Public: false });
        Assert.Equal(TimeSpan.FromDays(365), asset.Headers.CacheControl!.MaxAge);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/does-not-exist", Ct)).StatusCode);
    }

    [Fact]
    public async Task Api_answers_are_never_stored()
    {
        var response = await Client.GetAsync("/api/vendors", Ct);

        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, false)] // the host's database is a local socket: never seed it
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    public void Invented_data_is_seeded_only_in_local_development(bool development, bool local, bool behindUnion, bool expected) =>
        Assert.Equal(expected, DevSeeder.ShouldRun(development, local, behindUnion));
}
