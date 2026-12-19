using System.ComponentModel.DataAnnotations.Schema;

using Microsoft.EntityFrameworkCore;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>
/// The targets from a day on, as saved at one moment. Never updated or deleted: a later save of the same day supersedes it,
/// and a removal is a later version marked as such.
/// </summary>
[Index(nameof(EffectiveFrom))]
public class TargetSet
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int TargetSetID { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public bool IsRemoved { get; set; }
    [Precision(18, 2)]
    public decimal CashReserve { get; set; }

    public List<TargetLine> Lines { get; set; } = [];
}

public class TargetLine
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int TargetLineID { get; set; }
    public int TargetSetID { get; set; }
    public int AssetCategoryID { get; set; }
    [Precision(7, 4)]
    public decimal Percent { get; set; }
    public int? PreferredInstrumentID { get; set; }

    public AssetCategory? AssetCategory { get; set; }
    public Instrument? PreferredInstrument { get; set; }
}
