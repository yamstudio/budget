using System.Globalization;

using YamStudio.Belfast.WebApi.Budgets;

namespace YamStudio.Belfast.WebApi.Tests;

public class BudgetMonthsTests
{
    [Theory]
    [InlineData("2020-02-29", "2020-02-01")]
    [InlineData("2020-03-01", "2020-03-01")]
    [InlineData("2020-12-31", "2020-12-01")]
    public void MonthStart_is_the_first_day_of_the_month(string date, string expected)
    {
        Assert.Equal(DateOnly.Parse(expected, CultureInfo.InvariantCulture), BudgetMonths.MonthStart(DateOnly.Parse(date, CultureInfo.InvariantCulture)));
    }
}
