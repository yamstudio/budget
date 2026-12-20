using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using Microsoft.EntityFrameworkCore;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>Where an entry was read: a statement's cash lines, or its securities activity.</summary>
public enum LedgerEntrySource
{
    Cash = 1,
    Activity = 2,
}

/// <summary>
/// One line of the ledger, as read: the owner's holdings and cash on any day are the sum of these. Money and quantities are
/// exact decimals with room for every digit a source prints, so nothing is rounded on the way in.
/// </summary>
[Index(nameof(AccountID), nameof(Date))]
[Index(nameof(ImportBatchID))]
public class LedgerEntry
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long LedgerEntryID { get; set; }
    public int ImportBatchID { get; set; }
    public int AccountID { get; set; }
    /// <summary>The identifier the file printed, if any. Which security it means is worked out when read (4.5).</summary>
    [StringLength(32)]
    public string? Symbol { get; set; }
    /// <summary>What the file calls the security, if anything.</summary>
    [StringLength(256)]
    public string? Name { get; set; }
    public LedgerEntrySource Source { get; set; }
    public DateOnly Date { get; set; }
    /// <summary>The institution's own word for the entry (buy, dividend, ...); the app does not interpret it.</summary>
    [StringLength(256)]
    public string? Action { get; set; }
    /// <summary>The line as printed (activity) or its description (cash).</summary>
    [StringLength(1024)]
    public required string Text { get; set; }
    [Precision(28, 10)]
    public decimal? Quantity { get; set; }
    [Precision(28, 12)]
    public decimal? Price { get; set; }
    [Precision(28, 10)]
    public decimal? Amount { get; set; }
    /// <summary>The balance the statement printed after this line (cash only).</summary>
    [Precision(28, 10)]
    public decimal? BalanceAfter { get; set; }
    public int? Page { get; set; }
    public int? Line { get; set; }
    /// <summary>Institution-specific values, a flat JSON object.</summary>
    [Column(TypeName = "jsonb")]
    public string? Detail { get; set; }

    public ImportBatch? ImportBatch { get; set; }
    public Account? Account { get; set; }
}
