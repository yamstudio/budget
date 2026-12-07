using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

using YamStudio.Belfast.WebApi.Hosting;

namespace YamStudio.Belfast.WebApi.Auth;

/// <summary>
/// Who may use the app (docs/hosting.md). The platform signs nobody in, so the app does: OpenID Connect, authorization code with
/// PKCE, as a public client (no secret exists), for one tenant and one owner. Everything except <see cref="AnonymousPaths"/> needs
/// a session whose tenant and object id are the configured ones; an API call without one is a 401, never a redirect.
/// </summary>
public static partial class SignIn
{
    /// <summary>Set to <c>1</c> to skip Entra for local development and tests. Refused when the platform's socket is present.</summary>
    public const string DevFlagKey = "BUDGET_DEV_NO_AUTH";

    public const string TenantKey = "APP_ENTRA_TENANT_ID";
    public const string ClientKey = "APP_ENTRA_CLIENT_ID";
    public const string OwnerKey = "APP_ENTRA_OWNER_OBJECT_ID";

    /// <summary>The signed-in principal of a development run. Not real ids.</summary>
    public static readonly string DevTenantId = Guid.Empty.ToString();
    public static readonly string DevOwnerObjectId = new Guid(1, 0, 0, new byte[8]).ToString();

    public const string CookieName = "__Host-budget";
    public const string CookieScheme = "Cookies";
    public const string OidcScheme = "oidc";
    public const string DevScheme = "Dev";
    public const string CallbackPath = "/signin-oidc";
    public const string SigninPath = "/signin";

    /// <summary>The icons and the manifest: a phone fetches them before anyone signs in. The image's <c>union.public-paths</c> label lists the same files.</summary>
    public static readonly string[] PublicAssetPaths =
        ["/manifest.webmanifest", "/favicon.svg", "/favicon.ico", "/apple-touch-icon.png", "/logo192.png", "/logo512.png", "/logo-maskable512.png"];

    /// <summary>Served without a session: the health path (the platform probes it), the sign-in start and the public files.</summary>
    public static readonly string[] AnonymousPaths = [Health.Path, SigninPath, .. PublicAssetPaths];

    private static bool IsAnonymous(PathString path) => AnonymousPaths.Any(p => path.Equals(p, StringComparison.OrdinalIgnoreCase));

    private static bool IsApi(PathString path) => path.StartsWithSegments("/api");

    /// <summary>The identity every request must carry: tenant and owner object id.</summary>
    private sealed record Expected(string TenantId, string OwnerObjectId);

    /// <summary>A configuration mistake found while registering; <see cref="UseSignIn"/> throws it once the host is built.</summary>
    private sealed record StartupError(string Message);

    /// <summary>
    /// Registers authentication. When sign-in is not fully configured, or the development switch is on while the platform's socket
    /// is present, the app refuses to start. The refusal comes from <see cref="UseSignIn"/>, after the host is built, so the EF
    /// tools (which build the host to find the DbContext, with no sign-in settings) still work.
    /// </summary>
    public static void AddSignIn(this WebApplicationBuilder builder)
    {
        try
        {
            Register(builder);
        }
        catch (InvalidOperationException e)
        {
            builder.Services.AddSingleton(new StartupError(e.Message));
        }
    }

    private static void Register(WebApplicationBuilder builder)
    {
        var config = builder.Configuration;

        if (config[DevFlagKey] == "1")
        {
            if (config.IsBehindUnion())
            {
                throw new InvalidOperationException($"{DevFlagKey}=1 skips sign-in and is never allowed on the platform (APP_SOCKET is set).");
            }

            builder.Services.AddSingleton(new Expected(DevTenantId, DevOwnerObjectId));
            builder.Services.AddAuthentication(DevScheme).AddScheme<AuthenticationSchemeOptions, DevAuthenticationHandler>(DevScheme, null);
            return;
        }

        var expected = new Expected(RequireGuid(config, TenantKey), RequireGuid(config, OwnerKey));
        var client = RequireGuid(config, ClientKey);
        if (!Uri.TryCreate(config["APP_PUBLIC_URL"], UriKind.Absolute, out var publicUrl) || publicUrl.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("APP_PUBLIC_URL (https) is required for sign-in.");
        }

        var authority = $"https://login.microsoftonline.com/{expected.TenantId}/v2.0";
        builder.Services.AddSingleton(expected);
        builder
            .Services.AddAuthentication(o =>
            {
                o.DefaultScheme = CookieScheme;
                o.DefaultChallengeScheme = OidcScheme;
            })
            .AddCookie(
                CookieScheme,
                o =>
                {
                    o.Cookie.Name = CookieName;
                    o.Cookie.HttpOnly = true;
                    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                    o.Cookie.SameSite = SameSiteMode.Lax;
                    // Eight hours from sign-in, not extended by use.
                    o.ExpireTimeSpan = TimeSpan.FromHours(8);
                    o.SlidingExpiration = false;
                    o.Events.OnRedirectToLogin = c => Refuse(c.Response, StatusCodes.Status401Unauthorized);
                    o.Events.OnRedirectToAccessDenied = c => Refuse(c.Response, StatusCodes.Status403Forbidden);
                }
            )
            .AddOpenIdConnect(
                OidcScheme,
                o =>
                {
                    o.SignInScheme = CookieScheme;
                    o.Authority = authority;
                    o.ClientId = client; // no ClientSecret: a public client redeems the code with the PKCE verifier alone
                    o.ResponseType = OpenIdConnectResponseType.Code;
                    o.ResponseMode = OpenIdConnectResponseMode.Query;
                    o.UsePkce = true;
                    o.CallbackPath = CallbackPath;
                    o.SaveTokens = false;
                    o.GetClaimsFromUserInfoEndpoint = false;
                    o.MapInboundClaims = false; // keep the claims' own names: "oid", "tid"
                    o.Scope.Clear();
                    o.Scope.Add("openid");
                    o.Scope.Add("profile");
                    o.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = authority,
                        ValidateAudience = true,
                        ValidAudience = client,
                        ValidateLifetime = true,
                        NameClaimType = "name",
                    };
                    o.Events.OnRedirectToIdentityProvider = c =>
                    {
                        // The address the browser and Entra know, not whatever host the proxy forwarded.
                        c.ProtocolMessage.RedirectUri = new Uri(publicUrl, CallbackPath).AbsoluteUri;
                        return Task.CompletedTask;
                    };
                    o.Events.OnTokenValidated = c =>
                    {
                        if (c.Principal is null || !IsOwner(c.Principal, expected)) c.Fail("not the owner");
                        return Task.CompletedTask;
                    };
                    o.Events.OnRemoteFailure = c =>
                    {
                        var log = c.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("SignIn");
                        Refused(log, c.Failure?.GetType().Name ?? "none", ErrorCodes(c.Failure?.Message));
                        c.HandleResponse();
                        return Refuse(c.Response, StatusCodes.Status403Forbidden);
                    };
                }
            );
    }

    /// <summary>Authentication, the sign-in gate for everything but <see cref="AnonymousPaths"/>, the owner check and the cross-origin check.</summary>
    public static void UseSignIn(this WebApplication app)
    {
        if (app.Services.GetService<StartupError>() is { } error) throw new InvalidOperationException(error.Message);

        var expected = app.Services.GetRequiredService<Expected>();

        app.UseAuthentication();
        app.Use(
            async (context, next) =>
            {
                var request = context.Request;
                if (IsAnonymous(request.Path))
                {
                    await next(context);
                    return;
                }

                if (context.User.Identity?.IsAuthenticated != true)
                {
                    if (!IsApi(request.Path) && IsPageLoad(request)) await context.ChallengeAsync();
                    else context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }

                if (!IsOwner(context.User, expected))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }

                // Other apps share the parent domain, so a request from one of them is "same-site" and still carries a Lax cookie.
                // A write is accepted only from this origin. (A client that sends no such header is not a browser page.)
                if (IsApi(request.Path) && !HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method)
                    && request.Headers.TryGetValue("Sec-Fetch-Site", out var site) && site != "same-origin")
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }

                await next(context);
            }
        );

        app.MapGet(SigninPath, (string? returnUrl) => Results.Challenge(new AuthenticationProperties { RedirectUri = LocalPath(returnUrl) }))
            .ExcludeFromDescription();
    }

    /// <summary>A navigation, as far as the browser says. Scripts and images asked for while signed out are not sent to Entra.</summary>
    private static bool IsPageLoad(HttpRequest request) =>
        HttpMethods.IsGet(request.Method) && (!request.Headers.TryGetValue("Sec-Fetch-Mode", out var mode) || mode == "navigate");

    /// <summary>Where to go after signing in: a path on this site, or the home page for anything else.</summary>
    public static string LocalPath(string? returnUrl) =>
        returnUrl is ['/', ..] && returnUrl is not ['/', '/' or '\\', ..] && !returnUrl.Any(char.IsControl) ? returnUrl : "/";

    /// <summary>
    /// The error codes in a sign-in failure. The full message can name the tenant or a claim value, and a failed deploy shows the
    /// app's output in a public log.
    /// </summary>
    public static string ErrorCodes(string? message) =>
        string.Join(' ', ErrorCode().Matches(message ?? "").Select(m => m.Value).Distinct());

    [GeneratedRegex(@"\b(AADSTS|IDX)\d+")]
    private static partial Regex ErrorCode();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sign-in refused: {Type} {Codes}")]
    private static partial void Refused(ILogger logger, string type, string codes);

    private static bool IsOwner(ClaimsPrincipal principal, Expected expected) =>
        string.Equals(principal.FindFirstValue("tid"), expected.TenantId, StringComparison.OrdinalIgnoreCase)
        && string.Equals(principal.FindFirstValue("oid"), expected.OwnerObjectId, StringComparison.OrdinalIgnoreCase);

    private static string RequireGuid(ConfigurationManager config, string key) =>
        Guid.TryParse(config[key], out var value) && value != Guid.Empty
            ? value.ToString()
            : throw new InvalidOperationException($"{key} must be set to a GUID (or set {DevFlagKey}=1 for local development).");

    private static Task Refuse(HttpResponse response, int status)
    {
        response.StatusCode = status;
        return Task.CompletedTask;
    }

    /// <summary>Signs in the fixed development owner on every request.</summary>
    private sealed class DevAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var identity = new ClaimsIdentity(
                [new Claim("tid", DevTenantId), new Claim("oid", DevOwnerObjectId), new Claim("name", "Development owner")],
                DevScheme,
                "name",
                roleType: null
            );
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), DevScheme)));
        }
    }
}
