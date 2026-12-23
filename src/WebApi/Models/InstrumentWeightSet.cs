using System.ComponentModel.DataAnnotations.Schema;

using Microsoft.EntityFrameworkCore;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>
/// How an instrument counts toward categories from a day on, as saved at one moment. Never updated or deleted: a later save of
/// the same day supersedes it. No weights means unclassified from that day.
/// </summary>
[Index(nameof(InstrumentID), nameof(EffectiveFrom))]
public class InstrumentWeightSet
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int InstrumentWeightSetID { get; set; }
    public int InstrumentID { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateTimeOffset RecordedAt { get; set; }

    public Instrument? Instrument { get; set; }
    public List<InstrumentWeight> Weights { get; set; } = [];
}

public class InstrumentWeight
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int InstrumentWeightID { get; set; }
    public int InstrumentWeightSetID { get; set; }
    public int AssetCategoryID { get; set; }
    [Precision(7, 4)]
    public decimal Percent { get; set; }

    public AssetCategory? AssetCategory { get; set; }
}
