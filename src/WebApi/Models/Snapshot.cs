using System.ComponentModel.DataAnnotations.Schema;

using Microsoft.EntityFrameworkCore;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>
/// What an institution said an account held on a day: an assertion to compare with the ledger, never the source of it.
/// A statement's cash opening and closing balances are here too.
/// </summary>
[Index(nameof(ImportBatchID), nameof(AccountID), nameof(AsOf), IsUnique = true)]
[Index(nameof(AccountID), nameof(AsOf))]
public class Snapshot
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int SnapshotID { get; set; }
    public int ImportBatchID { get; set; }
    public int AccountID { get; set; }
    public DateOnly AsOf { get; set; }
    [Precision(28, 10)]
    public decimal? CashOpening { get; set; }
    [Precision(28, 10)]
    public decimal? CashClosing { get; set; }

    /// <summary>Whether the lines are everything held that day (none: nothing held), not just absent from the document.</summary>
    public bool ReportsHoldings { get; set; }

    public ImportBatch? ImportBatch { get; set; }
    public Account? Account { get; set; }
    public List<SnapshotLine> Lines { get; set; } = [];
}
