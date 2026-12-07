using System.Collections.Specialized;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;

using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

using YamStudio.Belfast.WebApi.Auth;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>
/// A stand-in for Entra's authorize, token and key endpoints. The "code" the test sends back carries a scenario and the nonce the app
/// put in its authorize request (<c>scenario~nonce</c>), so the token endpoint can mint the id token that scenario needs.
/// </summary>
internal sealed class StubIdentityProvider : IDisposable
{
    // Invented ids, computed so that no real-looking id is ever written in a file.
    public static readonly string TenantId = Fake(1);
    public static readonly string ClientId = Fake(2);
    public static readonly string OwnerObjectId = Fake(3);
    public static readonly string SomeoneElse = Fake(4);
    public const string PublicUrl = "https://app-a.example.com";

    /// <summary>A fully configured sign-in, with the development switch off.</summary>
    public static (string Key, string Value)[] Settings =>
        [
            (SignIn.DevFlagKey, "0"),
            (SignIn.TenantKey, TenantId),
            (SignIn.ClientKey, ClientId),
            (SignIn.OwnerKey, OwnerObjectId),
            ("APP_PUBLIC_URL", PublicUrl),
        ];

    private readonly RSA rsa = RSA.Create(2048);
    private readonly RsaSecurityKey key;

    public StubIdentityProvider()
    {
        key = new RsaSecurityKey(rsa) { KeyId = "stub-key" };
        TokenEndpoint = new TokenHandler(this);
    }

    public HttpMessageHandler TokenEndpoint { get; }

    private static string Fake(int n) => new Guid(n, 0, 0, new byte[8]).ToString();

    /// <summary>The form of the last request the app made to the token endpoint.</summary>
    public NameValueCollection? LastTokenRequest { get; private set; }

    public OpenIdConnectConfiguration Configuration()
    {
        var configuration = new OpenIdConnectConfiguration
        {
            Issuer = Issuer(TenantId),
            AuthorizationEndpoint = "https://login.example.test/authorize",
            TokenEndpoint = "https://login.example.test/token",
        };
        configuration.SigningKeys.Add(key);
        return configuration;
    }

    public void Dispose() => rsa.Dispose();

    private static string Issuer(string tenant) => $"https://login.microsoftonline.com/{tenant}/v2.0";

    private string Mint(string scenario, string nonce)
    {
        var now = DateTime.UtcNow;
        var claims = new Dictionary<string, object>
        {
            ["tid"] = TenantId,
            ["oid"] = OwnerObjectId,
            ["sub"] = "stub-subject", // Entra always sends one (a per-app pairwise id)
            ["name"] = "Test owner",
            ["nonce"] = nonce,
        };
        var issuer = Issuer(TenantId);
        var audience = ClientId;
        var notBefore = now.AddMinutes(-1);
        var expires = now.AddHours(1);
        switch (scenario)
        {
            case "ok":
                break;
            case "other-tenant-claim":
                claims["tid"] = SomeoneElse; // the issuer still says our tenant: only the claim check can catch this
                break;
            case "other-tenant-issuer":
                claims["tid"] = SomeoneElse;
                issuer = Issuer(SomeoneElse);
                break;
            case "other-user":
                claims["oid"] = SomeoneElse;
                break;
            case "other-audience":
                audience = SomeoneElse;
                break;
            case "expired":
                notBefore = now.AddHours(-2);
                expires = now.AddHours(-1);
                break;
            default:
                throw new InvalidOperationException("unknown scenario");
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Claims = claims,
            NotBefore = notBefore,
            IssuedAt = notBefore,
            Expires = expires,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256),
        });
    }

    private sealed class TokenHandler(StubIdentityProvider owner) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsoluteUri != "https://login.example.test/token" || request.Method != HttpMethod.Post)
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            var form = HttpUtility.ParseQueryString(await request.Content!.ReadAsStringAsync(cancellationToken));
            owner.LastTokenRequest = form;
            var code = form["code"] ?? "";
            var split = code.IndexOf('~', StringComparison.Ordinal);
            var json = JsonSerializer.Serialize(new
            {
                token_type = "Bearer",
                expires_in = 3600,
                access_token = "not-used",
                id_token = owner.Mint(code[..split], code[(split + 1)..]),
            });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }
}
