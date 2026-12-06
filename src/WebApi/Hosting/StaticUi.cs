using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Net.Http.Headers;

namespace YamStudio.Belfast.WebApi.Hosting;

/// <summary>Serves the built UI from the API (one process for both). In development the folder is absent and Vite serves the UI.</summary>
public static class StaticUi
{
    /// <summary>The <c>static</c> folder next to the app; <c>BUDGET_UI_ROOT</c> points elsewhere (tests).</summary>
    public static string Root(IConfiguration configuration) => configuration["BUDGET_UI_ROOT"] ?? System.IO.Path.Combine(AppContext.BaseDirectory, "static");

    public static void UseStaticUi(this WebApplication app)
    {
        var root = Root(app.Configuration);
        if (!Directory.Exists(root)) return;

        var files = new PhysicalFileProvider(root);
        var types = new FileExtensionContentTypeProvider();
        types.Mappings[".webmanifest"] = "application/manifest+json";
        app.UseStaticFiles(
            new StaticFileOptions
            {
                FileProvider = files,
                ContentTypeProvider = types,
                OnPrepareResponse = context => SetCacheHeaders(context.Context.Request.Path, context.Context.Response),
            }
        );
        // Any other page address opens the app (the router is client-side). An unknown API address stays a 404.
        app.MapFallback(context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return Task.CompletedTask;
            }
            SetCacheHeaders("/index.html", context.Response);
            context.Response.ContentType = "text/html; charset=utf-8";
            return context.Response.SendFileAsync(files.GetFileInfo("index.html"));
        });
    }

    // A CDN sits in front of the app and caches by file extension: "private" keeps it from storing anything. Only the bundler's
    // output under /assets has a content hash in its name and may be kept by the browser for good.
    private static void SetCacheHeaders(PathString path, HttpResponse response) =>
        response.Headers[HeaderNames.CacheControl] = path.StartsWithSegments("/assets") ? "private, max-age=31536000, immutable" : "private, no-cache";
}
