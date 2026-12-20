using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using Microsoft.EntityFrameworkCore;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>Which of the two printed values an alias is about.</summary>
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum AliasKind
{
    Symbol = 1,
    Name = 2,
}

/// <summary>
/// What a printed value means (docs/portfolio-design.md, 4.5). Rows are versions: added, never changed; of one institution,
/// kind and value the newest counts.
/// </summary>
[Index(nameof(Value))]
public class InstrumentAlias
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int InstrumentAliasID { get; set; }
    /// <summary>The institution tag it holds for, or null for every institution.</summary>
    [StringLength(32)]
    public string? Institution { get; set; }
    public AliasKind Kind { get; set; }
    [StringLength(256)]
    public required string Value { get; set; }
    /// <summary>The security meant. Null with <see cref="Removed"/> false: the value is not a security.</summary>
    public int? InstrumentID { get; set; }
    /// <summary>Takes the alias back: the value matches as if it had none.</summary>
    public bool Removed { get; set; }
    public DateTimeOffset RecordedAt { get; set; }

    public Instrument? Instrument { get; set; }
}
