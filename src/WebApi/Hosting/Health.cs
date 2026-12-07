using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;

namespace YamStudio.Belfast.WebApi.Hosting;

/// <summary>
/// <c>GET /health</c>: 200 only when the database answers. The platform asks over the socket without signing in, so the answer
/// carries no detail; the reason goes to the log.
/// </summary>
public static partial class Health
{
    public const string Path = "/health";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(4);

    public static void MapHealth(this WebApplication app) =>
        app.MapGet(
                Path,
                async (BudgetDbContext db, ILoggerFactory loggers, CancellationToken cancellationToken) =>
                {
                    using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    limit.CancelAfter(Timeout);
                    try
                    {
                        // A real round trip: opening a pooled connection alone would not notice a database that stopped.
                        await db.Database.ExecuteSqlRawAsync("SELECT 1", limit.Token);
                        return Results.Ok();
                    }
                    catch (Exception e) when (e is not OutOfMemoryException)
                    {
                        Failed(loggers.CreateLogger("Health"), e.GetType().Name, e.Message);
                        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
                    }
                }
            )
            .ExcludeFromDescription();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Health check failed: {Type}: {Reason}")]
    private static partial void Failed(ILogger logger, string type, string reason);
}
