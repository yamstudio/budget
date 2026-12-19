using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Import;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

/// <summary>
/// A security with what the owner set for it on a day. <paramref name="Held"/>: some account was last reported to hold it.
/// <paramref name="NeedsWeights"/>: it counts toward categories and cannot yet.
/// </summary>
public sealed record InstrumentRow(
    int InstrumentID,
    string? Symbol,
    string? Cusip,
    string? Isin,
    string Name,
    bool IsCashEquivalent,
    bool Held,
    bool NeedsWeights,
    DateOnly? WeightsFrom,
    IReadOnlyList<CategoryWeight> Weights
);

/// <summary>The security master (docs/portfolio-design.md, 4.5): only the owner adds to it.</summary>
[Route("api/instruments", Name = "Instrument API")]
[ApiController]
public class InstrumentApiController(BudgetDbContext context, TimeProvider clock) : ControllerBase
{
    /// <summary>Every security, with the weights in effect on <paramref name="asOf"/> (the caller's today).</summary>
    [HttpGet(Name = "Get Instruments")]
    public async Task<ICollection<InstrumentRow>> GetInstruments([FromQuery] DateOnly asOf)
    {
        var instruments = await context.Instruments.AsNoTracking().OrderBy(i => i.Symbol ?? i.Name).ThenBy(i => i.InstrumentID).ToListAsync();
        var weights = (await context.InstrumentWeightSets.AsNoTracking().Include(s => s.Weights).Where(s => s.EffectiveFrom <= asOf).ToListAsync())
            .GroupBy(s => s.InstrumentID)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.EffectiveFrom).ThenByDescending(s => s.InstrumentWeightSetID).First());
        var parents = (await context.AssetCategories.Where(c => c.ParentID != null).Select(c => c.ParentID!.Value).ToListAsync()).ToHashSet();
        var held = await HeldAsync();

        return
        [
            .. instruments.Select(i =>
            {
                var set = weights.GetValueOrDefault(i.InstrumentID);
                List<CategoryWeight> lines = set is null ? [] : [.. set.Weights.OrderBy(w => w.AssetCategoryID).Select(w => new CategoryWeight(w.AssetCategoryID, w.Percent))];
                // A category that has gained children since no longer says where the money counts.
                var needs = !i.IsCashEquivalent && (lines.Count == 0 || lines.Any(l => parents.Contains(l.AssetCategoryID)));
                return new InstrumentRow(i.InstrumentID, i.Symbol, i.Cusip, i.Isin, i.Name, i.IsCashEquivalent, held.Contains(i.InstrumentID), needs, set?.EffectiveFrom, lines);
            }),
        ];
    }

    [HttpPost(Name = "Create Instrument")]
    public async Task<ActionResult<Instrument>> CreateInstrument(InstrumentInput input)
    {
        var instrument = new Instrument { Name = "" };
        input.ApplyTo(instrument);
        if (await TakenAsync(instrument))
        {
            return Conflict(TakenMessage);
        }
        context.Add(instrument);
        await context.SaveChangesAsync();
        return instrument;
    }

    /// <summary>Weights saved earlier are kept, and ignored while the security is a cash equivalent.</summary>
    [HttpPut("{instrumentId}", Name = "Update Instrument")]
    public async Task<ActionResult<Instrument>> UpdateInstrument(int instrumentId, InstrumentInput input)
    {
        var instrument = await context.Instruments.FindAsync(instrumentId);
        if (instrument is null)
        {
            return NotFound();
        }
        input.ApplyTo(instrument);
        if (await TakenAsync(instrument))
        {
            return Conflict(TakenMessage);
        }
        await context.SaveChangesAsync();
        return instrument;
    }

    [HttpDelete("{instrumentId}", Name = "Delete Instrument")]
    public async Task<ActionResult> DeleteInstrument(int instrumentId)
    {
        var instrument = await context.Instruments.FindAsync(instrumentId);
        if (instrument is null)
        {
            return NotFound();
        }
        if (await context.InstrumentWeightSets.AnyAsync(s => s.InstrumentID == instrumentId)
            || await context.TargetLines.AnyAsync(l => l.PreferredInstrumentID == instrumentId)
            || await context.InstrumentAliases.AnyAsync(a => a.InstrumentID == instrumentId))
        {
            return Conflict("Weights, targets or aliases name this security, so it cannot be deleted.");
        }
        context.Remove(instrument);
        await context.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Fills an empty master from a reviewed list, all or nothing. After that it is edited one by one.</summary>
    [HttpPost("seed", Name = "Seed Instruments")]
    public async Task<ActionResult<int>> SeedInstruments(List<SeedSecurity> securities)
    {
        if (await context.Instruments.AnyAsync())
        {
            return Conflict("The list is not empty; edit it instead.");
        }
        var identifiers = new HashSet<string>(StringComparer.Ordinal);
        var aliases = new HashSet<(string?, AliasKind, string)>();
        var now = clock.GetUtcNow();
        for (var i = 0; i < securities.Count; i++)
        {
            var instrument = new Instrument { Name = "" };
            securities[i].Instrument.ApplyTo(instrument);
            if (new[] { instrument.Symbol, instrument.Cusip, instrument.Isin }.OfType<string>().Distinct().Any(id => !identifiers.Add(id)))
            {
                return Problem($"Entry {i}: an identifier is used by an earlier entry.", statusCode: StatusCodes.Status400BadRequest);
            }
            context.Add(instrument);
            foreach (var alias in securities[i].Aliases)
            {
                var value = alias.Value?.Trim();
                if (string.IsNullOrEmpty(value) || value.Length > 256 || alias.Institution?.Length > 32 || !Enum.IsDefined(alias.Kind)
                    || !aliases.Add((alias.Institution, alias.Kind, value)))
                {
                    return Problem($"Entry {i}: an alias is blank, too long or given twice.", statusCode: StatusCodes.Status400BadRequest);
                }
                context.Add(new InstrumentAlias { Institution = alias.Institution, Kind = alias.Kind, Value = value, Instrument = instrument, RecordedAt = now });
            }
        }
        await context.SaveChangesAsync();
        return securities.Count;
    }

    /// <summary>Saves a new version of the weights from a day; what was saved before is kept.</summary>
    [HttpPost("{instrumentId}/weights", Name = "Save Instrument Weights")]
    public async Task<ActionResult> SaveInstrumentWeights(int instrumentId, InstrumentWeightsInput input)
    {
        var instrument = await context.Instruments.AsNoTracking().SingleOrDefaultAsync(i => i.InstrumentID == instrumentId);
        if (instrument is null)
        {
            return NotFound();
        }
        if (input.Weights.Count > 0 && instrument.IsCashEquivalent)
        {
            return Conflict("A cash equivalent takes no weights.");
        }
        var ids = input.Weights.Select(w => w.AssetCategoryID).ToList();
        if (await context.AssetCategories.CountAsync(c => ids.Contains(c.AssetCategoryID)) != ids.Count
            || await context.AssetCategories.AnyAsync(c => c.ParentID != null && ids.Contains(c.ParentID.Value)))
        {
            return Problem("Weights go on categories that have nothing under them.", statusCode: StatusCodes.Status400BadRequest);
        }
        context.Add(new InstrumentWeightSet
        {
            InstrumentID = instrumentId,
            EffectiveFrom = input.EffectiveFrom,
            RecordedAt = clock.GetUtcNow(),
            Weights = [.. input.Weights.Select(w => new InstrumentWeight { AssetCategoryID = w.AssetCategoryID, Percent = w.Percent })],
        });
        await context.SaveChangesAsync();
        return NoContent();
    }

    private const string TakenMessage = "Another security already has one of these identifiers.";

    private async Task<bool> TakenAsync(Instrument instrument)
    {
        var ids = new[] { instrument.Symbol, instrument.Cusip, instrument.Isin }.OfType<string>().ToList();
        return await context.Instruments.AnyAsync(i => i.InstrumentID != instrument.InstrumentID
            && (ids.Contains(i.Symbol!) || ids.Contains(i.Cusip!) || ids.Contains(i.Isin!)));
    }

    /// <summary>What the newest holdings report of each account lists.</summary>
    private async Task<HashSet<int>> HeldAsync()
    {
        var latest = (await context.Snapshots.Current().Where(s => s.ReportsHoldings).Select(s => new { s.SnapshotID, s.AccountID, s.AsOf, s.ImportBatchID }).ToListAsync())
            .GroupBy(s => s.AccountID)
            .Select(g => g.OrderByDescending(s => s.AsOf).ThenByDescending(s => s.ImportBatchID).First().SnapshotID)
            .ToList();
        var lines = await context.SnapshotLines.Where(l => latest.Contains(l.SnapshotID))
            .Select(l => new { l.Snapshot!.Account!.Institution, l.Symbol, l.Name })
            .Distinct().ToListAsync();
        var securities = await SecurityResolver.LoadAsync(context);
        return [.. lines.Select(l => securities.Resolve(l.Institution, l.Symbol, l.Name).Instrument?.InstrumentID).OfType<int>()];
    }
}
