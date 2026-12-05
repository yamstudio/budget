namespace YamStudio.Belfast.WebApi.Budgets;

/// <summary>Budgets are monthly: a date range touches every month it overlaps, and each of those counts in full.</summary>
public static class BudgetMonths
{
    /// <summary>The first day of the month containing <paramref name="date"/>.</summary>
    public static DateOnly MonthStart(DateOnly date) => new(date.Year, date.Month, 1);
}
