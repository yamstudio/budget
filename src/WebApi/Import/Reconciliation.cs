using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Import;

/// <summary>One ledger line as reconciliation reads it. <paramref name="Export"/>: from an export, not a statement.</summary>
public sealed record LedgerLine(int AccountID, string Institution, DateOnly Day, bool Export, string? Action, string? Symbol, string? Name, decimal? Quantity, decimal? Amount);

/// <summary>A printed holding of a report.</summary>
public sealed record ReportedHolding(string? Symbol, string? Name, decimal Quantity, decimal Value);

/// <summary>
/// One report of one account on one day. <paramref name="Holdings"/> is null when the report does not list them.
/// <paramref name="CoveredThrough"/> is the last day the file covers.
/// </summary>
public sealed record Report(
    int AccountID, string Institution, DateOnly AsOf, int Batch, bool Export, DateOnly CoveredThrough, decimal? Cash, IReadOnlyList<ReportedHolding>? Holdings);

/// <summary>A security whose ledger and reports disagree: how many reported days, and the figures of the last of them.</summary>
public sealed record SecurityBreak(int AccountID, int? InstrumentID, string Label, int DaysOff, DateOnly First, DateOnly Last, decimal Ledger, decimal Reported);

/// <summary>Two reported days between which cash moved by something else than the ledger says.</summary>
public sealed record CashBreak(int AccountID, DateOnly From, DateOnly To, decimal Ledger, decimal Reported);

public sealed record ReconciliationReport(
    int SecuritiesChecked, IReadOnlyList<SecurityBreak> Securities, int CashPeriodsChecked, IReadOnlyList<CashBreak> Cash);

/// <summary>
/// Compares the ledger with what institutions reported (docs/portfolio-design.md, 4.6). Cash equivalents are cash.
/// Shares are compared from the start of the ledger; cash by how it moved between two reported days, since an account may
/// be older than its first file.
/// </summary>
public static class Reconciliation
{
    private const decimal ShareTolerance = 0.001m;
    private const decimal CashTolerance = 0.02m;

    public static ReconciliationReport Check(IReadOnlyCollection<LedgerLine> lines, IReadOnlyCollection<Report> reports, SecurityResolver securities)
    {
        var ledger = Effective(lines, reports);
        var byAccount = reports.ToLookup(r => r.AccountID);
        var securityBreaks = new List<SecurityBreak>();
        var cashBreaks = new List<CashBreak>();
        var (checkedSecurities, checkedPeriods) = (0, 0);

        foreach (var account in byAccount)
        {
            // Of two reports of one day: a statement before an export, then the one that lists more (an account that changes clearing
            // gets an emptied statement beside the full one), then the later import.
            var days = account.GroupBy(r => r.AsOf).OrderBy(g => g.Key)
                .Select(g => (Day: g.Key, Reports: g.OrderBy(r => r.Export).ThenByDescending(r => r.Holdings?.Count ?? 0).ThenByDescending(r => r.Batch).ToList()))
                .ToList();
            var held = days.Select(d => (d.Day, Report: d.Reports.FirstOrDefault(r => r.Holdings is not null)))
                .Where(d => d.Report is not null)
                .Select(d => (d.Day, Holdings: Quantities(d.Report!, securities)))
                .ToList();
            var entries = ledger[account.Key].Select(l => (Line: l, Match: securities.Resolve(l.Institution, l.Symbol, l.Name))).ToList();

            var moves = entries.Where(e => e.Line.Quantity is not null and not 0 && !IsCash(e.Match))
                .Where(e => e.Match.Instrument is not null || !e.Match.Known)
                .ToLookup(e => Key(e.Match, e.Line.Symbol, e.Line.Name));
            if (held.Count > 0)
            {
                foreach (var key in moves.Select(g => g.Key).Union(held.SelectMany(d => d.Holdings.Keys)))
                {
                    checkedSecurities++;
                    var off = held
                        .Select(d => (d.Day, Ledger: moves[key].Where(e => e.Line.Day <= d.Day).Sum(e => e.Line.Quantity!.Value), Reported: d.Holdings.GetValueOrDefault(key)))
                        .Where(d => Math.Abs(d.Ledger - d.Reported) >= ShareTolerance)
                        .ToList();
                    if (off.Count > 0)
                    {
                        securityBreaks.Add(new SecurityBreak(account.Key, key.InstrumentID, key.Label, off.Count, off[0].Day, off[^1].Day, off[^1].Ledger, off[^1].Reported));
                    }
                }
            }

            // Only an account some statement gives a cash balance has cash to compare (a plan account buys funds directly).
            if (!account.Any(r => !r.Export && r.Cash is not null))
            {
                continue;
            }
            var balances = days
                .Select(d => (d.Day, Cash: d.Reports.FirstOrDefault(r => r.Cash is not null)?.Cash,
                    Funds: d.Reports.FirstOrDefault(r => r.Holdings is not null)?.Holdings!.Where(h => IsCash(securities.Resolve(account.First().Institution, h.Symbol, h.Name))).Sum(h => h.Value)))
                .Where(d => d.Cash is not null || d.Funds is not null)
                .Select(d => (d.Day, Total: (d.Cash ?? 0) + (d.Funds ?? 0)))
                .ToList();
            var flows = entries.Select(e => (e.Line.Day, Flow: CashFlow(e.Line, e.Match))).ToList();
            for (var i = 1; i < balances.Count; i++)
            {
                checkedPeriods++;
                var (from, to) = (balances[i - 1], balances[i]);
                var moved = flows.Where(f => f.Day > from.Day && f.Day <= to.Day).Sum(f => f.Flow);
                if (Math.Abs(to.Total - from.Total - moved) >= CashTolerance)
                {
                    cashBreaks.Add(new CashBreak(account.Key, from.Day, to.Day, moved, to.Total - from.Total));
                }
            }
        }
        return new ReconciliationReport(checkedSecurities, securityBreaks, checkedPeriods, cashBreaks);
    }

    /// <summary>
    /// The overlap rule (4.2, D10): for the days statements cover, statements are the ledger; an export adds the days after
    /// them. A statement covers an account's days only when it carries its ledger (lines or a cash balance), not holdings alone.
    /// </summary>
    public static ILookup<int, LedgerLine> Effective(IReadOnlyCollection<LedgerLine> lines, IReadOnlyCollection<Report> reports)
    {
        var covered = lines.Where(l => !l.Export).Select(l => (l.AccountID, Through: l.Day))
            .Concat(reports.Where(r => !r.Export && r.Cash is not null).Select(r => (r.AccountID, Through: r.CoveredThrough)))
            .GroupBy(c => c.AccountID)
            .ToDictionary(g => g.Key, g => g.Max(c => c.Through));
        return lines.Where(l => !l.Export || !covered.TryGetValue(l.AccountID, out var through) || l.Day > through).ToLookup(l => l.AccountID);
    }

    /// <summary>
    /// What a line did to cash. A trade or reinvestment of a cash equivalent moves cash within cash; a cash equivalent
    /// moved in or out (no money named, or worded as a transfer) moves it by the units, one unit being one.
    /// </summary>
    private static decimal CashFlow(LedgerLine line, SecurityMatch match)
    {
        if (IsCash(match) && line.Quantity is { } units && units != 0)
        {
            return line.Amount is null || line.Action?.Contains("transfer", StringComparison.OrdinalIgnoreCase) == true ? units : 0;
        }
        return line.Amount ?? 0;
    }

    private static bool IsCash(SecurityMatch match) => match.Instrument?.IsCashEquivalent == true;

    /// <summary>The security a line is about, or what it printed while nobody has said.</summary>
    private static (int? InstrumentID, string Label) Key(SecurityMatch match, string? symbol, string? name) =>
        match.Instrument is { } i ? (i.InstrumentID, i.Symbol ?? i.Name) : (null, symbol ?? name ?? "");

    private static Dictionary<(int? InstrumentID, string Label), decimal> Quantities(Report report, SecurityResolver securities) =>
        report.Holdings!
            .Select(h => (Holding: h, Match: securities.Resolve(report.Institution, h.Symbol, h.Name)))
            .Where(x => !IsCash(x.Match) && (x.Match.Instrument is not null || !x.Match.Known))
            .GroupBy(x => Key(x.Match, x.Holding.Symbol, x.Holding.Name))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Holding.Quantity));
}
