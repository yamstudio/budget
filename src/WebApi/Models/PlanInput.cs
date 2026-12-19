using System.ComponentModel.DataAnnotations;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>Request records of categories, instrument settings and targets (docs/portfolio-design.md, section 5).</summary>
internal static class PlanRules
{
    /// <summary>A percentage that fits its column exactly.</summary>
    public static bool IsPercent(decimal value) => value is >= 0 and <= 100 && decimal.Round(value, 4) == value;

    public static bool IsDay(DateOnly day) => day.Year is >= 1990 and <= 2100;

    public const string DayMessage = "the day is not plausible.";
}

public sealed record AssetCategoryInput : IValidatableObject
{
    public int? ParentID { get; init; }

    [StringLength(64)]
    public required string Name { get; init; }

    public required int SortOrder { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            yield return new ValidationResult("name must not be blank.", [nameof(Name)]);
        }
    }
}

public sealed record InstrumentSettingsInput
{
    public required bool IsCashEquivalent { get; init; }

    public int? SameAsInstrumentID { get; init; }
}

public sealed record CategoryWeight(int AssetCategoryID, decimal Percent);

public sealed record InstrumentWeightsInput : IValidatableObject
{
    public required DateOnly EffectiveFrom { get; init; }

    /// <summary>Empty: unclassified from that day.</summary>
    [MaxLength(100)]
    public required IReadOnlyList<CategoryWeight> Weights { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!PlanRules.IsDay(EffectiveFrom))
        {
            yield return new ValidationResult(PlanRules.DayMessage, [nameof(EffectiveFrom)]);
        }
        if (Weights.Any(w => w is null || w.Percent == 0 || !PlanRules.IsPercent(w.Percent)))
        {
            yield return new ValidationResult("each weight must be above 0 and at most 100, with four decimals at most.", [nameof(Weights)]);
        }
        else if (Weights.Count > 0 && Weights.Sum(w => w.Percent) != 100)
        {
            yield return new ValidationResult("weights must add up to 100.", [nameof(Weights)]);
        }
        else if (Weights.Select(w => w.AssetCategoryID).Distinct().Count() != Weights.Count)
        {
            yield return new ValidationResult("a category appears twice.", [nameof(Weights)]);
        }
    }
}

public sealed record TargetLineRow(int AssetCategoryID, decimal Percent, int? PreferredInstrumentID = null);

public sealed record TargetSetInput : IValidatableObject
{
    public required DateOnly EffectiveFrom { get; init; }

    public required decimal CashReserve { get; init; }

    [MaxLength(500)]
    public required IReadOnlyList<TargetLineRow> Lines { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!PlanRules.IsDay(EffectiveFrom))
        {
            yield return new ValidationResult(PlanRules.DayMessage, [nameof(EffectiveFrom)]);
        }
        if (CashReserve is < 0 or >= 1_000_000_000_000m || decimal.Round(CashReserve, 2) != CashReserve)
        {
            yield return new ValidationResult("the reserve must be an amount of 0 or more, with two decimals at most.", [nameof(CashReserve)]);
        }
        if (Lines.Any(l => l is null || !PlanRules.IsPercent(l.Percent)))
        {
            yield return new ValidationResult("each proportion must be 0 to 100, with four decimals at most.", [nameof(Lines)]);
        }
        else if (Lines.Select(l => l.AssetCategoryID).Distinct().Count() != Lines.Count)
        {
            yield return new ValidationResult("a category appears twice.", [nameof(Lines)]);
        }
    }
}
