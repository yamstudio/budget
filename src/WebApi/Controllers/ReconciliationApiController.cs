using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Import;

namespace YamStudio.Belfast.WebApi.Controllers;

[Route("api/reconciliation", Name = "Reconciliation API")]
[ApiController]
public class ReconciliationApiController(BudgetDbContext context) : ControllerBase
{
    private const string Export = "export";

    /// <summary>Where the ledger and the reports disagree, over everything currently imported.</summary>
    [HttpGet(Name = "Get Reconciliation")]
    public async Task<ReconciliationReport> GetReconciliation()
    {
        var lines = await context.LedgerEntries.Current()
            .Select(e => new LedgerLine(
                e.AccountID, e.Account!.Institution, e.Date, e.ImportBatch!.DocumentKind == Export, e.Action, e.Symbol, e.Name, e.Quantity, e.Amount))
            .ToListAsync();
        var snapshots = await context.Snapshots.Current()
            .Include(s => s.Lines)
            .Include(s => s.Account)
            .Include(s => s.ImportBatch)
            .AsNoTracking()
            .AsSplitQuery()
            .ToListAsync();
        var reports = snapshots.Select(s => new Report(
                s.AccountID,
                s.Account!.Institution,
                s.AsOf,
                s.ImportBatchID,
                s.ImportBatch!.DocumentKind == Export,
                s.ImportBatch.PeriodEnd ?? s.AsOf,
                s.CashClosing,
                s.ReportsHoldings ? [.. s.Lines.Select(l => new ReportedHolding(l.Symbol, l.Name, l.Quantity, l.Value))] : null))
            .ToList();
        return Reconciliation.Check(lines, reports, await SecurityResolver.LoadAsync(context));
    }
}
