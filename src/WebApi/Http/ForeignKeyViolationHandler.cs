using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace YamStudio.Belfast.WebApi.Http;

/// <summary>
/// Turns a database foreign-key violation into a 4xx instead of a 500. The controllers check first and answer a friendly
/// message; this covers the window between their check and the write, and any path that forgot to check.
/// </summary>
/// <remarks>
/// <c>IExceptionHandler</c> (ASP.NET Core 8+) replaces what used to be a try/catch in every action or a hand-written
/// middleware: handlers are registered once, tried in order, and the first to return true ends the request.
/// </remarks>
public sealed class ForeignKeyViolationHandler(IProblemDetailsService problems) : IExceptionHandler
{
    /// <summary>SQLSTATE 23503: an INSERT, UPDATE or DELETE conflicted with a FOREIGN KEY constraint.</summary>
    private const string ForeignKeyViolation = PostgresErrorCodes.ForeignKeyViolation;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DbUpdateException { InnerException: PostgresException { SqlState: ForeignKeyViolation } })
        {
            return false;
        }

        var isDelete = HttpMethods.IsDelete(httpContext.Request.Method);
        httpContext.Response.StatusCode = isDelete ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest;
        return await problems.TryWriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = new ProblemDetails
                {
                    Status = httpContext.Response.StatusCode,
                    Detail = isDelete
                        ? "This row is still used by other rows, so it cannot be deleted."
                        : "A value refers to a row that does not exist.",
                },
            }
        );
    }
}
