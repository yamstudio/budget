using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>
/// One security the owner curates (docs/portfolio-design.md, 4.5): the security master. An import never adds one.
/// </summary>
public class Instrument
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int InstrumentID { get; set; }
    /// <summary>A ticker or contract code; unique where there is one.</summary>
    [StringLength(32)]
    public string? Symbol { get; set; }
    [StringLength(9)]
    public string? Cusip { get; set; }
    [StringLength(12)]
    public string? Isin { get; set; }
    [StringLength(256)]
    public required string Name { get; set; }
    /// <summary>Counts as cash, and takes no weights.</summary>
    public bool IsCashEquivalent { get; set; }
}
