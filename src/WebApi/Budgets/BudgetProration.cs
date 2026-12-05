namespace YamStudio.Belfast.WebApi.Budgets;

/// <summary>How much of a monthly budget falls inside a date range (docs/budgets.md, "Insights semantics").</summary>
public static class BudgetProration
{
    /// <summary>The first day of the month containing <paramref name="date"/>.</summary>
    public static DateOnly MonthStart(DateOnly date) => new(date.Year, date.Month, 1);

    /// <summary>
    /// The part of <paramref name="amount"/> (the budget for the month starting at <paramref name="month"/>) that lies in
    /// <paramref name="from"/>..<paramref name="to"/>: all of it when the month is entirely inside the range, otherwise
    /// the share of the month's days that are inside. Not rounded.
    /// </summary>
    public static decimal Portion(DateOnly month, decimal amount, DateOnly from, DateOnly to)
    {
        var last = month.AddMonths(1).AddDays(-1);
        var start = month > from ? month : from;
        var end = last < to ? last : to;
        var days = end.DayNumber - start.DayNumber + 1;
        if (days <= 0) return 0m;
        var monthDays = last.DayNumber - month.DayNumber + 1;
        return days >= monthDays ? amount : amount * days / monthDays;
    }
}
