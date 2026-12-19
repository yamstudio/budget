using System.Text.Json;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Import;

namespace YamStudio.Belfast.WebApi.Controllers;

/// <summary>One committed document, as the history lists it. It names accounts by id and holds no figures.</summary>
public sealed record ImportSummary(
    int ImportBatchID,
    DateOnly? PeriodStart,
    DateOnly? PeriodEnd,
    DateTimeOffset RecordedAt,
    DateTimeOffset? RevertedAt,
    IReadOnlyList<int> AccountIds
);

/// <summary>
/// Imports of bundle documents (docs/portfolio-design.md, 3.1). The body is the bundle's JSON itself: it is bound as raw JSON
/// and read by <see cref="BundleReader"/>, which refuses unknown properties and never repeats a value in a problem.
/// </summary>
[Route("api/imports", Name = "Import API")]
[ApiController]
public class ImportApiController(ImportService imports, BudgetDbContext context) : ControllerBase
{
    [HttpGet(Name = "Get Imports")]
    public async Task<ICollection<ImportSummary>> GetImports()
    {
        var batches = await context.ImportBatches.AsNoTracking().OrderByDescending(b => b.ImportBatchID).ToListAsync();
        var entries = await context.LedgerEntries.Select(e => new { e.ImportBatchID, e.AccountID }).Distinct().ToListAsync();
        var snapshots = await context.Snapshots.Select(s => new { s.ImportBatchID, s.AccountID }).Distinct().ToListAsync();
        var accounts = entries.Concat(snapshots).ToLookup(x => x.ImportBatchID, x => x.AccountID);
        return
        [
            .. batches.Select(b => new ImportSummary(b.ImportBatchID, b.PeriodStart, b.PeriodEnd, b.RecordedAt, b.RevertedAt, [.. accounts[b.ImportBatchID].Distinct().Order()])),
        ];
    }

    /// <summary>What a commit of this document would do. Stores nothing.</summary>
    [HttpPost("preview", Name = "Preview Import")]
    public async Task<ImportPreview> PreviewImport([FromBody] JsonElement bundle, CancellationToken ct)
    {
        var (document, problems) = BundleReader.Read(bundle.GetRawText());
        return document is null ? Refused(problems) : await imports.PreviewAsync(document, ct);
    }

    [HttpPost(Name = "Commit Import")]
    public async Task<ImportCommit> CommitImport([FromBody] JsonElement bundle, CancellationToken ct)
    {
        var (document, problems) = BundleReader.Read(bundle.GetRawText());
        return document is null ? new ImportCommit(Refused(problems), null) : await imports.CommitAsync(document, ct);
    }

    [HttpPost("{importBatchId}/revert", Name = "Revert Import")]
    public async Task<ActionResult> RevertImport(int importBatchId, CancellationToken ct)
    {
        if (!await context.ImportBatches.AnyAsync(b => b.ImportBatchID == importBatchId, ct))
        {
            return NotFound();
        }
        return await imports.RevertAsync(importBatchId, ct) ? NoContent() : Conflict("This import is already reverted.");
    }

    private static ImportPreview Refused(IReadOnlyList<string> problems) => new(ImportOutcome.Refused, problems, [], 0, 0, 0, 0, 0, null);
}
