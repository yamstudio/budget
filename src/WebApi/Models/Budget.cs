using System.ComponentModel.DataAnnotations.Schema;

using Microsoft.EntityFrameworkCore;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>
/// The budget of one expense category for one month. A category has at most one row per month (unique index), so budgets
/// cannot overlap; a missing row means the category is not budgeted that month. See docs/budgets.md.
/// </summary>
[Index(nameof(ExpenseCategoryID), nameof(Month), IsUnique = true)]
public class Budget
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int BudgetID { get; set; }
    public int ExpenseCategoryID { get; set; }

    /// <summary>The first day of the month this budget is for.</summary>
    public required DateOnly Month { get; set; }

    [Precision(18, 2)]
    public decimal Amount { get; set; }

    public ExpenseCategory? ExpenseCategory { get; set; }
}
