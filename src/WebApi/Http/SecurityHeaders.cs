namespace YamStudio.Belfast.WebApi.Http;

/// <summary>
/// Response headers that tell the browser what the app may load and do. The app is one same-origin page plus two
/// OpenStreetMap services (map tiles and address search, both named in src/UI/src/mapConfig.ts); anything else is refused.
/// </summary>
public static class SecurityHeaders
{
    // Ant Design injects its styles at runtime, hence 'unsafe-inline' for styles only. Scripts are never inline.
    public const string ContentSecurityPolicy =
        "default-src 'self'; "
        + "script-src 'self'; "
        + "style-src 'self' 'unsafe-inline'; "
        + "img-src 'self' data: https://tile.openstreetmap.org; "
        + "connect-src 'self' https://nominatim.openstreetmap.org; "
        + "font-src 'self' data:; "
        + "manifest-src 'self'; "
        + "object-src 'none'; "
        + "base-uri 'self'; "
        + "form-action 'self'; "
        + "frame-ancestors 'none'";

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(
            (context, next) =>
            {
                // OnStarting runs just before the headers are sent, so the headers are also on error responses.
                context.Response.OnStarting(() =>
                {
                    var headers = context.Response.Headers;
                    // Financial data: neither the CDN in front of the app nor the browser keeps an API answer.
                    if (context.Request.Path.StartsWithSegments("/api")) headers.TryAdd("Cache-Control", "no-store");
                    headers.TryAdd("Content-Security-Policy", ContentSecurityPolicy);
                    headers.TryAdd("X-Content-Type-Options", "nosniff");
                    // Two hosts need a Referer. App Service sign-in (Easy Auth) refuses a POST without one on same-origin requests (so
                    // not "no-referrer"). OpenStreetMap's tile and geocoding servers block requests without one (so not "same-origin"
                    // either). This is the browsers' default: full URL to the same site, only the origin to other sites.
                    headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
                    return Task.CompletedTask;
                });
                return next(context);
            }
        );
}
