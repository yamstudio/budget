using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;

namespace YamStudio.Belfast.WebApi.Hosting;

/// <summary>
/// What running on union asks of the app (docs/hosting.md). The platform sets <c>APP_SOCKET</c>, <c>APP_DATA</c> and
/// <c>APP_PUBLIC_URL</c>; without them (development, tests) nothing here changes how the app runs.
/// </summary>
public static class UnionHosting
{
    /// <summary>True when the platform's socket is present, which is only the case on the host.</summary>
    public static bool IsBehindUnion(this IConfiguration configuration) => !string.IsNullOrEmpty(configuration["APP_SOCKET"]);

    public static void AddUnionHosting(this WebApplicationBuilder builder)
    {
        if (builder.Configuration.IsBehindUnion())
        {
            var socketPath = builder.Configuration["APP_SOCKET"]!;
            // Kestrel does not clear a socket file left by a container that was killed; a restart must not fail on it.
            if (File.Exists(socketPath)) File.Delete(socketPath);
            builder.WebHost.ConfigureKestrel(options => options.ListenUnixSocket(socketPath));

            // The edge sends X-Forwarded-Proto and passes Host through. A unix socket has no remote address, so the default
            // "known proxies" check would drop the header: it is cleared, which is safe only because nothing but the edge can
            // reach the socket.
            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
                options.KnownProxies.Clear();
                options.KnownIPNetworks.Clear();
            });
        }

        // The app answers only to its own public host name; the edge and the health probe both send it.
        if (Uri.TryCreate(builder.Configuration["APP_PUBLIC_URL"], UriKind.Absolute, out var publicUrl) && publicUrl.Scheme == Uri.UriSchemeHttps)
        {
            builder.Configuration["AllowedHosts"] = publicUrl.Host;
        }

        // The root filesystem is read-only and a restart must not lose the keys that protect cookies.
        if (builder.Configuration["APP_DATA"] is { Length: > 0 } dataDirectory)
        {
            builder.Services.AddDataProtection().SetApplicationName("budget").PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDirectory, "keys")));
        }
    }
}
