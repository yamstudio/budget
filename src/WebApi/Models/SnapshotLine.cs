using System.ComponentModel.DataAnnotations.Schema;

using Microsoft.EntityFrameworkCore;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>One holding in a snapshot, as printed.</summary>
[Index(nameof(SnapshotID))]
public class SnapshotLine
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long SnapshotLineID { get; set; }
    public int SnapshotID { get; set; }
    public int InstrumentID { get; set; }
    [Precision(28, 10)]
    public decimal Quantity { get; set; }
    [Precision(28, 10)]
    public decimal? Price { get; set; }
    [Precision(28, 10)]
    public decimal Value { get; set; }
    [Precision(28, 10)]
    public decimal? Cost { get; set; }
    /// <summary>Whether the loader checked quantity times price against the value.</summary>
    public bool Verified { get; set; }
    public int? Page { get; set; }
    public int? Line { get; set; }

    public Snapshot? Snapshot { get; set; }
    public Instrument? Instrument { get; set; }
}
