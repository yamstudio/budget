using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Import;

/// <summary>
/// "As known on T" (docs/portfolio-design.md, D3): the rows of batches recorded by T and not reverted by T. Without a time, the
/// rows of batches that are not reverted now.
/// </summary>
public static class FactQueries
{
    public static IQueryable<LedgerEntry> Current(this IQueryable<LedgerEntry> entries) => entries.Where(e => e.ImportBatch!.RevertedAt == null);

    public static IQueryable<LedgerEntry> KnownOn(this IQueryable<LedgerEntry> entries, DateTimeOffset time) =>
        entries.Where(e => e.ImportBatch!.RecordedAt <= time && (e.ImportBatch.RevertedAt == null || e.ImportBatch.RevertedAt > time));

    public static IQueryable<Snapshot> Current(this IQueryable<Snapshot> snapshots) => snapshots.Where(s => s.ImportBatch!.RevertedAt == null);

    public static IQueryable<Snapshot> KnownOn(this IQueryable<Snapshot> snapshots, DateTimeOffset time) =>
        snapshots.Where(s => s.ImportBatch!.RecordedAt <= time && (s.ImportBatch.RevertedAt == null || s.ImportBatch.RevertedAt > time));
}
