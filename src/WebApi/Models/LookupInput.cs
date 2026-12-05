using System.ComponentModel.DataAnnotations;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>What the five lookup tables (vendor, payment method, categories, income source) have in common.</summary>
public interface INamedLookup
{
    string DisplayName { get; set; }
    string Description { get; set; }
}

/// <summary>
/// The writable fields of a lookup row. Like <see cref="ExpenseInput"/>, a request record instead of the entity: no id and
/// no extra properties can be set, and a missing field is a 400 rather than a stored default.
/// </summary>
public record NamedInput : IValidatableObject
{
    [StringLength(64)]
    public required string DisplayName { get; init; }

    [StringLength(256)]
    public required string Description { get; init; }

    public virtual IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(DisplayName))
        {
            yield return new ValidationResult("name must not be blank.", [nameof(DisplayName)]);
        }
    }

    public void ApplyTo(INamedLookup row)
    {
        row.DisplayName = DisplayName.Trim();
        row.Description = Description;
    }
}

/// <summary>An expense category also carries how essential its spending is.</summary>
public sealed record ExpenseCategoryInput : NamedInput
{
    public ExpenseNecessity Necessity { get; init; }

    public void ApplyTo(ExpenseCategory row)
    {
        base.ApplyTo(row);
        row.Necessity = Necessity;
    }
}

/// <summary>A vendor also carries a kind and an optional place. A PUT replaces the whole row, so omitted fields are cleared.</summary>
public sealed record VendorInput : NamedInput
{
    public VendorKind Kind { get; init; }

    [StringLength(256)]
    public string? Address { get; init; }

    [StringLength(64)]
    public string? City { get; init; }

    [StringLength(64)]
    public string? Region { get; init; }

    [StringLength(64)]
    public string? Country { get; init; }

    [Range(-90, 90)]
    public decimal? Latitude { get; init; }

    [Range(-180, 180)]
    public decimal? Longitude { get; init; }

    public override IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var error in base.Validate(validationContext))
        {
            yield return error;
        }
        if (Latitude.HasValue != Longitude.HasValue)
        {
            yield return new ValidationResult("Latitude and longitude must be set together.", [nameof(Latitude), nameof(Longitude)]);
        }
    }

    public void ApplyTo(Vendor row)
    {
        base.ApplyTo(row);
        row.Kind = Kind;
        row.Address = Address;
        row.City = City;
        row.Region = Region;
        row.Country = Country;
        row.Latitude = Latitude;
        row.Longitude = Longitude;
    }
}
