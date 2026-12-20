using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Import;

namespace YamStudio.Belfast.WebApi.Controllers;

/// <summary>The security's own symbol and name where the line is matched, else what the file printed.</summary>
public sealed record HoldingLine(int? InstrumentID, string? Symbol, string? Name, decimal Quantity, decimal? Price, decimal Value, decimal? Cost);

/// <summary>
/// What an account was last reported to hold. Holdings and the cash balance each carry their own day, since different files
/// can report them. A null day means no file has reported that part: unknown, not zero.
/// </summary>
public sealed record AccountHoldings(int AccountID, DateOnly? HoldingsAsOf, IReadOnlyList<HoldingLine> Holdings, DateOnly? CashAsOf, decimal? Cash);

[Route("api/holdings", Name = "Holding API")]
[ApiController]
public class HoldingApiController(BudgetDbContext context) : ControllerBase
{
    /// <summary>Every account, from the latest day each part was reported; of two reports of one day, the later import.</summary>
    [HttpGet(Name = "Get Holdings")]
    public async Task<ICollection<AccountHoldings>> GetHoldings()
    {
        var accounts = await context.Accounts.AsNoTracking().OrderBy(a => a.DisplayName).ThenBy(a => a.AccountID).Select(a => a.AccountID).ToListAsync();
        var heads = await context.Snapshots.Current()
            .Select(s => new { s.SnapshotID, s.AccountID, s.AsOf, s.ImportBatchID, s.CashClosing, s.ReportsHoldings })
            .ToListAsync();
        var newestFirst = heads.OrderByDescending(s => s.AsOf).ThenByDescending(s => s.ImportBatchID).ToList();
        var holdings = newestFirst.Where(s => s.ReportsHoldings).GroupBy(s => s.AccountID).ToDictionary(g => g.Key, g => g.First());
        var cash = newestFirst.Where(s => s.CashClosing is not null).GroupBy(s => s.AccountID).ToDictionary(g => g.Key, g => g.First());

        var shown = holdings.Values.Select(s => s.SnapshotID).ToList();
        var securities = await SecurityResolver.LoadAsync(context);
        var lines = (await context.Snapshots.AsNoTracking()
                .Where(s => shown.Contains(s.SnapshotID))
                .SelectMany(s => s.Lines, (s, l) => new { s.SnapshotID, s.Account!.Institution, Line = l })
                .ToListAsync())
            .ToLookup(x => x.SnapshotID, x =>
            {
                var found = securities.Resolve(x.Institution, x.Line.Symbol, x.Line.Name).Instrument;
                return new HoldingLine(found?.InstrumentID, found is null ? x.Line.Symbol : found.Symbol, found?.Name ?? x.Line.Name, x.Line.Quantity, x.Line.Price, x.Line.Value, x.Line.Cost);
            });

        return
        [
            .. accounts.Select(id =>
            {
                var held = holdings.GetValueOrDefault(id);
                var balance = cash.GetValueOrDefault(id);
                return new AccountHoldings(
                    id,
                    held?.AsOf,
                    held is null ? [] : [.. lines[held.SnapshotID].OrderByDescending(l => l.Value)],
                    balance?.AsOf,
                    balance?.CashClosing
                );
            }),
        ];
    }
}
