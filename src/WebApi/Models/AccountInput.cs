using System.ComponentModel.DataAnnotations;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>
/// The writable fields of an investment account. A request record, like the others: no id can be set and a missing field is
/// a 400. The institution tag and last four digits are what a bundle block names the account by.
/// </summary>
public sealed record AccountInput : IValidatableObject
{
    [StringLength(32)]
    public required string Institution { get; init; }

    [StringLength(16)]
    public required string Last4 { get; init; }

    [StringLength(64)]
    public required string DisplayName { get; init; }

    public required AccountTaxTreatment TaxTreatment { get; init; }

    public required bool IsTraded { get; init; }

    public DateOnly? Opened { get; init; }

    public DateOnly? Closed { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Institution))
        {
            yield return new ValidationResult("institution must not be blank.", [nameof(Institution)]);
        }
        if (string.IsNullOrWhiteSpace(Last4))
        {
            yield return new ValidationResult("last digits must not be blank.", [nameof(Last4)]);
        }
        if (string.IsNullOrWhiteSpace(DisplayName))
        {
            yield return new ValidationResult("name must not be blank.", [nameof(DisplayName)]);
        }
        if (Opened is { } opened && Closed is { } closed && closed < opened)
        {
            yield return new ValidationResult("an account cannot close before it opens.", [nameof(Closed)]);
        }
    }

    public void ApplyTo(Account row)
    {
        row.Institution = Institution.Trim();
        row.Last4 = Last4.Trim();
        row.DisplayName = DisplayName.Trim();
        row.TaxTreatment = TaxTreatment;
        row.IsTraded = IsTraded;
        row.Opened = Opened;
        row.Closed = Closed;
    }
}
