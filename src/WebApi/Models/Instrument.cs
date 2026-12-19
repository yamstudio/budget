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
    [StringLength(128)]
    public string? Name { get; set; }
}
