using System.ComponentModel.DataAnnotations;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>
/// The writable fields of an expense. Binding this instead of <see cref="Expense"/> means a request can never set the
/// id or attach nested objects (a posted <c>vendor</c> object would otherwise insert a new vendor), and <c>required</c>
/// makes the deserializer answer 400 when a field is missing instead of storing a default (0, 0001-01-01).
/// </summary>
public sealed record ExpenseInput : IValidatableObject
{
    public required int ExpenseCategoryID { get; init; }
    public required int VendorID { get; init; }
    public required int PaymentMethodID { get; init; }
    public required decimal Amount { get; init; }
    public required DateOnly Date { get; init; }
    [StringLength(512)]
    public string? Note { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Amount <= 0)
        {
            yield return new ValidationResult("amount must be greater than zero.", [nameof(Amount)]);
        }
        foreach (var error in EntryRules.Check(Amount, Date))
        {
            yield return error;
        }
    }

    public void ApplyTo(Expense expense)
    {
        expense.ExpenseCategoryID = ExpenseCategoryID;
        expense.VendorID = VendorID;
        expense.PaymentMethodID = PaymentMethodID;
        expense.Amount = Amount;
        expense.Date = Date;
        expense.Note = Note;
    }
}

/// <summary>The writable fields of an income. See <see cref="ExpenseInput"/>.</summary>
public sealed record IncomeInput : IValidatableObject
{
    public required int IncomeCategoryID { get; init; }
    public required int IncomeSourceID { get; init; }
    public required decimal Amount { get; init; }
    public required DateOnly Date { get; init; }
    [StringLength(512)]
    public string? Note { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // Negative incomes are allowed: deductions are recorded that way until they have a model of their own.
        if (Amount == 0)
        {
            yield return new ValidationResult("amount must not be zero.", [nameof(Amount)]);
        }
        foreach (var error in EntryRules.Check(Amount, Date))
        {
            yield return error;
        }
    }

    public void ApplyTo(Income income)
    {
        income.IncomeCategoryID = IncomeCategoryID;
        income.IncomeSourceID = IncomeSourceID;
        income.Amount = Amount;
        income.Date = Date;
        income.Note = Note;
    }
}

/// <summary>Rules shared by expenses and incomes.</summary>
internal static class EntryRules
{
    /// <summary>The column is decimal(18,2): more decimals would be rounded silently and a larger value would be a 500.</summary>
    private const decimal MaxAmount = 9_999_999_999_999_999m;

    public static IEnumerable<ValidationResult> Check(decimal amount, DateOnly date)
    {
        if (decimal.Round(amount, 2) != amount)
        {
            yield return new ValidationResult("amount must have at most two decimal places.", ["Amount"]);
        }
        if (Math.Abs(amount) > MaxAmount)
        {
            yield return new ValidationResult("amount is too large.", ["Amount"]);
        }
        if (date.Year < 1900)
        {
            yield return new ValidationResult("date is not a plausible calendar date.", ["Date"]);
        }
    }
}
