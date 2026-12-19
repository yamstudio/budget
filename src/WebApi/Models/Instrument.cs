using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>Something an account can hold. A symbol, a name or both; a symbol is unique where there is one.</summary>
public class Instrument
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int InstrumentID { get; set; }
    [StringLength(32)]
    public string? Symbol { get; set; }
    [StringLength(256)]
    public string? Name { get; set; }
    /// <summary>Counts as cash, and takes no weights.</summary>
    public bool IsCashEquivalent { get; set; }
    /// <summary>The instrument this one really is, when two files named one holding differently. Never chains.</summary>
    public int? SameAsInstrumentID { get; set; }

    public Instrument? SameAsInstrument { get; set; }
}
