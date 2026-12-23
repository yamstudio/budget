using System.Net.Http.Json;

using YamStudio.Belfast.WebApi.Import;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>Reconciliation of an invented ledger with invented reports (docs/portfolio-design.md, 4.2 and 4.6).</summary>
public class ReconciliationTests
{
    private static readonly SecurityResolver Securities = new(
        [
            new Instrument { InstrumentID = 1, Symbol = "EXF", Name = "Example Fund" },
            new Instrument { InstrumentID = 2, Symbol = "EXCASH", Name = "Example Money Fund", IsCashEquivalent = true },
        ],
        []);

    private static DateOnly Day(int month, int day) => new(2030, month, day);

    private static LedgerLine Line(DateOnly day, string? symbol = null, decimal? quantity = null, decimal? amount = null, bool export = false, string action = "Bought") =>
        new(1, "inst1", day, export, action, symbol, null, quantity, amount);

    private static Report Statement(DateOnly day, decimal? cash, params ReportedHolding[] holdings) =>
        new(1, "inst1", day, 1, false, day, cash, holdings);

    private static ReportedHolding Held(string symbol, decimal quantity) => new(symbol, null, quantity, quantity);

    [Fact]
    public void A_ledger_that_explains_the_reports_has_no_breaks()
    {
        var report = Reconciliation.Check(
            [
                Line(Day(1, 5), "EXF", 2, -20),
                // The cash fund: buying it moves cash within cash, its dividend is income, moving it in is money.
                Line(Day(2, 5), "EXCASH", 50, -50),
                Line(Day(2, 6), "EXCASH", null, 3, action: "Dividend"),
                Line(Day(2, 7), "EXCASH", 40, null, action: "Transferred From"),
            ],
            [Statement(Day(1, 31), 100, Held("EXF", 2)), Statement(Day(2, 28), 53, Held("EXF", 2), Held("EXCASH", 90))],
            Securities);

        Assert.Empty(report.Securities);
        Assert.Empty(report.Cash);
        Assert.Equal((1, 1), (report.SecuritiesChecked, report.CashPeriodsChecked));
    }

    [Fact]
    public void A_missing_trade_and_an_unmatched_holding_are_listed()
    {
        var report = Reconciliation.Check(
            [Line(Day(1, 5), "EXF", 2, -20)],
            [Statement(Day(1, 31), 100, Held("EXF", 3), Held("NEW", 1)), Statement(Day(2, 28), 90, Held("EXF", 3))],
            Securities);

        Assert.Equal(new SecurityBreak(1, 1, "EXF", 2, Day(1, 31), Day(2, 28), 2, 3), report.Securities.Single(b => b.InstrumentID == 1));
        Assert.Equal(1, report.Securities.Single(b => b.Label == "NEW").Reported);
        Assert.Equal(new CashBreak(1, Day(1, 31), Day(2, 28), 0, -10), Assert.Single(report.Cash));
    }

    [Fact]
    public void Of_two_statements_of_one_day_the_fuller_one_is_read()
    {
        var emptied = Statement(Day(1, 31), 0) with { Batch = 2 };

        var report = Reconciliation.Check([Line(Day(1, 5), "EXF", 2, -20)], [Statement(Day(1, 31), 100, Held("EXF", 2)), emptied], Securities);

        Assert.Empty(report.Securities);
    }

    [Fact]
    public void An_export_counts_only_after_the_statements()
    {
        List<LedgerLine> lines =
        [
            Line(Day(1, 5), "EXF", 2, -20),
            Line(Day(1, 6), "EXF", 2, -20, export: true),
            Line(Day(2, 3), "EXF", 1, -10, export: true),
        ];

        var covered = Reconciliation.Effective(lines, [Statement(Day(1, 31), 0)]);
        // A statement that only lists holdings covers nothing.
        var holdingsOnly = Reconciliation.Effective([.. lines.Where(l => l.Export)], [Statement(Day(1, 31), null)]);

        Assert.Equal(new[] { Day(1, 5), Day(2, 3) }, covered[1].Select(l => l.Day));
        Assert.Equal(2, holdingsOnly[1].Count());
    }
}

public class ReconciliationApiTests(ApiFixture api) : ApiTestBase(api)
{
    [Fact]
    public async Task The_report_reads_what_is_imported()
    {
        var report = await Client.GetFromJsonAsync<ReconciliationReport>("/api/reconciliation");

        Assert.NotNull(report);
    }
}
