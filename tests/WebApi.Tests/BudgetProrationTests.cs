using YamStudio.Belfast.WebApi.Budgets;

namespace YamStudio.Belfast.WebApi.Tests;

public class BudgetProrationTests
{
    private static DateOnly D(string s) => DateOnly.Parse(s);

    [Theory]
    [InlineData("2020-03-01", 310, "2020-03-01", "2020-03-31", 310)] // exactly the month
    [InlineData("2020-03-01", 310, "2020-01-01", "2020-12-31", 310)] // a month well inside the range
    [InlineData("2020-03-01", 310, "2020-03-16", "2020-03-31", 160)] // 16 of 31 days
    [InlineData("2020-03-01", 310, "2020-03-01", "2020-03-10", 100)] // 10 of 31 days
    [InlineData("2020-03-01", 310, "2020-02-20", "2020-03-05", 50)] // 5 of 31 days; the range starts in the previous month
    [InlineData("2020-02-01", 290, "2020-02-01", "2020-02-14", 140)] // leap February has 29 days: 14 of 29
    [InlineData("2020-03-01", 310, "2020-04-01", "2020-04-30", 0)] // the month is entirely before the range
    [InlineData("2020-03-01", 310, "2020-01-01", "2020-02-29", 0)] // the month is entirely after the range
    public void Portion_is_the_share_of_the_month_inside_the_range(string month, int amount, string from, string to, int expected)
    {
        Assert.Equal(expected, BudgetProration.Portion(D(month), amount, D(from), D(to)));
    }

    [Fact]
    public void A_whole_month_counts_in_full_without_rounding()
    {
        Assert.Equal(33.33m, BudgetProration.Portion(D("2020-04-01"), 33.33m, D("2020-04-01"), D("2020-04-30")));
    }

    [Fact]
    public void MonthStart_is_the_first_day_of_the_month()
    {
        Assert.Equal(D("2020-02-01"), BudgetProration.MonthStart(D("2020-02-29")));
    }
}
