using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace YamStudio.Belfast.WebApi.Models;

public class Vendor : INamedLookup
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int VendorID { get; set; }
    [StringLength(64)]
    public required string DisplayName { get; set; }
    [StringLength(256)]
    public required string Description { get; set; }
    public VendorKind Kind { get; set; }
    /// <summary>The street address (or other text) the coordinates were found from; kept so they can be redone.</summary>
    [StringLength(256)]
    public string? Address { get; set; }
    [StringLength(64)]
    public string? City { get; set; }
    [StringLength(64)]
    public string? Region { get; set; }
    [StringLength(64)]
    public string? Country { get; set; }
    [Range(-90, 90)]
    public decimal? Latitude { get; set; }
    [Range(-180, 180)]
    public decimal? Longitude { get; set; }
}
