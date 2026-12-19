using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using Microsoft.EntityFrameworkCore;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>
/// An account the import can name: an institution tag and the last four digits, nothing more (docs/bundle). The owner creates
/// it and gives it a display name; a bundle block that matches no account cannot be committed.
/// </summary>
[Index(nameof(Institution), nameof(Last4), IsUnique = true)]
public class Account
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int AccountID { get; set; }
    [StringLength(32)]
    public required string Institution { get; set; }
    [StringLength(16)]
    public required string Last4 { get; set; }
    [StringLength(64)]
    public required string DisplayName { get; set; }
    public AccountTaxTreatment TaxTreatment { get; set; }
    /// <summary>Whether suggestions may trade here; normally one account is.</summary>
    public bool IsTraded { get; set; }
    public DateOnly? Opened { get; set; }
    public DateOnly? Closed { get; set; }
}
