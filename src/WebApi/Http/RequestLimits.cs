using Microsoft.AspNetCore.Http.Features;

namespace YamStudio.Belfast.WebApi.Http;

/// <summary>An API write is one small edit (the largest, a year of budgets, is a few kilobytes), so a large body is refused.</summary>
public static class RequestLimits
{
    public const long ApiBodyLimit = 1024 * 1024;

    public static IApplicationBuilder UseRequestLimits(this IApplicationBuilder app) =>
        app.Use(
            (context, next) =>
            {
                var method = context.Request.Method;
                if (context.Request.Path.StartsWithSegments("/api")
                    && (HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsPatch(method)))
                {
                    if (context.Request.ContentLength > ApiBodyLimit)
                    {
                        context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                        return Task.CompletedTask;
                    }

                    // A chunked body has no length up front; the server stops reading at the limit instead.
                    if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
                    {
                        limit.MaxRequestBodySize = ApiBodyLimit;
                    }
                }

                return next(context);
            }
        );
}
