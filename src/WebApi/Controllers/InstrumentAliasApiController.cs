using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Import;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

/// <summary>A printed value no security is known for. <paramref name="SampleName"/>: a name printed beside an identifier.</summary>
public sealed record PendingValue(string Institution, AliasKind Kind, string Value, string? SampleName, int Lines);

/// <summary>What printed values mean, and the ones nobody has said yet (docs/portfolio-design.md, 4.5).</summary>
[Route("api/instrument-aliases", Name = "Instrument Alias API")]
[ApiController]
public class InstrumentAliasApiController(BudgetDbContext context, TimeProvider clock) : ControllerBase
{
    /// <summary>The aliases in effect.</summary>
    [HttpGet(Name = "Get Instrument Aliases")]
    public async Task<ICollection<InstrumentAlias>> GetAliases() =>
    [
        .. (await context.InstrumentAliases.AsNoTracking().ToListAsync())
            .GroupBy(a => (a.Institution, a.Kind, a.Value))
            .Select(g => g.OrderByDescending(a => a.InstrumentAliasID).First())
            .Where(a => !a.Removed)
            .OrderBy(a => a.Value, StringComparer.Ordinal),
    ];

    [HttpPost(Name = "Save Instrument Alias")]
    public async Task<ActionResult> SaveAlias(InstrumentAliasInput input)
    {
        if (input.InstrumentID is { } id && !await context.Instruments.AnyAsync(i => i.InstrumentID == id))
        {
            return Problem("No such security.", statusCode: StatusCodes.Status400BadRequest);
        }
        context.Add(new InstrumentAlias
        {
            Institution = string.IsNullOrWhiteSpace(input.Institution) ? null : input.Institution.Trim(),
            Kind = input.Kind,
            Value = input.Value.Trim(),
            InstrumentID = input.InstrumentID,
            Removed = input.Removed,
            RecordedAt = clock.GetUtcNow(),
        });
        await context.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>
    /// Unknown values that carry shares: those of holdings, and of current ledger lines with a quantity. A line with only
    /// money in it changes nothing a security would.
    /// </summary>
    [HttpGet("pending", Name = "Get Pending Values")]
    public async Task<ICollection<PendingValue>> GetPending()
    {
        var held = await context.SnapshotLines.Where(l => l.Snapshot!.ImportBatch!.RevertedAt == null)
            .Select(l => new { l.Snapshot!.Account!.Institution, l.Symbol, l.Name })
            .ToListAsync();
        var traded = await context.LedgerEntries.Current().Where(e => e.Quantity != null && e.Quantity != 0 && (e.Symbol != null || e.Name != null))
            .Select(e => new { e.Account!.Institution, e.Symbol, e.Name })
            .ToListAsync();
        var securities = await SecurityResolver.LoadAsync(context);

        return
        [
            .. held.Concat(traded)
                .Where(l => !securities.Resolve(l.Institution, l.Symbol, l.Name).Known)
                .GroupBy(l => (l.Institution, Kind: l.Symbol is null ? AliasKind.Name : AliasKind.Symbol, Value: l.Symbol ?? l.Name!))
                .Select(g => new PendingValue(g.Key.Institution, g.Key.Kind, g.Key.Value, g.Key.Kind == AliasKind.Symbol ? g.Select(l => l.Name).FirstOrDefault(n => n is not null) : null, g.Count()))
                .OrderByDescending(p => p.Lines)
                .ThenBy(p => p.Value, StringComparer.Ordinal),
        ];
    }
}
