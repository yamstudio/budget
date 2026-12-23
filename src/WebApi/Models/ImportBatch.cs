using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace YamStudio.Belfast.WebApi.Models;

public enum ImportBatchKind
{
    /// <summary>One committed bundle document.</summary>
    Import = 0,
    /// <summary>Entries typed by hand (an adjustment, a corporate action): no source file.</summary>
    Manual = 1,
}

/// <summary>
/// The unit of record time (docs/portfolio-design.md, D3). Every fact row belongs to one batch and is never updated or
/// deleted; "as known on T" is the rows of batches recorded by T and not reverted by T. The id orders batches, so equal clock
/// times cannot confuse it. A current import batch is unique per file hash (a partial unique index), so the same file cannot
/// be current twice.
/// A document a loader computes from several files (checks only, no ledger rows or holdings) has no source file and carries a
/// placeholder hash. It does not become a batch: the import shows its checks and stores nothing.
/// </summary>
public class ImportBatch
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int ImportBatchID { get; set; }
    public ImportBatchKind Kind { get; set; }
    /// <summary>The source file's hash, as the bundle says (an import batch only).</summary>
    [StringLength(64)]
    public string? Sha256 { get; set; }
    [StringLength(32)]
    public string? ReaderVersion { get; set; }
    /// <summary>A hash of the document as received: the same file and version with another content means a reader that is not deterministic.</summary>
    [StringLength(64)]
    public string? ContentHash { get; set; }
    /// <summary>What sort of file it was, as the bundle says (<c>statement</c>, <c>export</c>), for the overlap rule (4.2).</summary>
    [StringLength(16)]
    public string? DocumentKind { get; set; }
    public DateOnly? PeriodStart { get; set; }
    public DateOnly? PeriodEnd { get; set; }
    /// <summary>The server's time at commit, never taken from the bundle.</summary>
    public DateTimeOffset RecordedAt { get; set; }
    public DateTimeOffset? RevertedAt { get; set; }
}
