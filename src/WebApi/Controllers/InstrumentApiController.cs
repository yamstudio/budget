using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Import;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

/// <summary>
/// An instrument with what the owner set for it on a day. <paramref name="Held"/>: some account was last reported to hold it,
/// under this name or one marked the same. <paramref name="NeedsWeights"/>: it counts toward categories and cannot yet.
/// </summary>
public sealed record InstrumentRow(
    int InstrumentID,
    string? Symbol,
    string? Name,
    bool IsCashEquivalent,
    int? SameAsInstrumentID,
    bool Held,
    bool NeedsWeights,
    DateOnly? WeightsFrom,
    IReadOnlyList<CategoryWeight> Weights
);

[Route("api/instruments", Name = "Instrument API")]
[ApiController]
public class InstrumentApiController(BudgetDbContext context, TimeProvider clock) : ControllerBase
{
    /// <summary>Every instrument, with the weights in effect on <paramref name="asOf"/> (the caller's today).</summary>
    [HttpGet(Name = "Get Instruments")]
    public async Task<ICollection<InstrumentRow>> GetInstruments([FromQuery] DateOnly asOf)
    {
        var instruments = await context.Instruments.AsNoTracking().OrderBy(i => i.Symbol ?? i.Name).ThenBy(i => i.InstrumentID).ToListAsync();
        var weights = (await context.InstrumentWeightSets.AsNoTracking().Include(s => s.Weights).Where(s => s.EffectiveFrom <= asOf).ToListAsync())
            .GroupBy(s => s.InstrumentID)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.EffectiveFrom).ThenByDescending(s => s.InstrumentWeightSetID).First());
        var parents = (await context.AssetCategories.Where(c => c.ParentID != null).Select(c => c.ParentID!.Value).ToListAsync()).ToHashSet();
        var held = await HeldAsync();
        held.UnionWith(instruments.Where(i => held.Contains(i.InstrumentID)).Select(i => i.SameAsInstrumentID ?? i.InstrumentID).ToList());

        return
        [
            .. instruments.Select(i =>
            {
                var set = weights.GetValueOrDefault(i.InstrumentID);
                List<CategoryWeight> lines = set is null ? [] : [.. set.Weights.OrderBy(w => w.AssetCategoryID).Select(w => new CategoryWeight(w.AssetCategoryID, w.Percent))];
                // A category that has gained children since no longer says where the money counts.
                var needs = !i.IsCashEquivalent && i.SameAsInstrumentID is null && (lines.Count == 0 || lines.Any(l => parents.Contains(l.AssetCategoryID)));
                return new InstrumentRow(i.InstrumentID, i.Symbol, i.Name, i.IsCashEquivalent, i.SameAsInstrumentID, held.Contains(i.InstrumentID), needs, set?.EffectiveFrom, lines);
            }),
        ];
    }

    [HttpPut("{instrumentId}/settings", Name = "Update Instrument Settings")]
    public async Task<ActionResult> UpdateInstrumentSettings(int instrumentId, InstrumentSettingsInput input)
    {
        var instrument = await context.Instruments.FindAsync(instrumentId);
        if (instrument is null)
        {
            return NotFound();
        }
        if (input.SameAsInstrumentID is { } same)
        {
            var target = await context.Instruments.AsNoTracking().SingleOrDefaultAsync(i => i.InstrumentID == same);
            if (target is null || same == instrumentId)
            {
                return Problem("Choose another instrument.", statusCode: StatusCodes.Status400BadRequest);
            }
            if (target.SameAsInstrumentID is not null || await context.Instruments.AnyAsync(i => i.SameAsInstrumentID == instrumentId))
            {
                return Conflict("Point to the instrument the others already point to; marks do not chain.");
            }
            if (input.IsCashEquivalent)
            {
                return Conflict("Mark the instrument it is the same as.");
            }
        }
        if (input.IsCashEquivalent && !instrument.IsCashEquivalent && await HasWeightsAsync(instrumentId))
        {
            return Conflict("A cash equivalent takes no weights. Clear its weights first.");
        }
        instrument.IsCashEquivalent = input.IsCashEquivalent;
        instrument.SameAsInstrumentID = input.SameAsInstrumentID;
        await context.SaveChangesAsync();
        return NoContent();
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
        if (input.Weights.Count > 0 && (instrument.IsCashEquivalent || instrument.SameAsInstrumentID is not null))
        {
            return Conflict("A cash equivalent, or an instrument marked the same as another, takes no weights.");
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

    /// <summary>Whether the latest version of any day gives it weights.</summary>
    private async Task<bool> HasWeightsAsync(int instrumentId) =>
        (await context.InstrumentWeightSets.Where(s => s.InstrumentID == instrumentId).Select(s => new { s.EffectiveFrom, s.InstrumentWeightSetID, s.Weights.Count }).ToListAsync())
            .GroupBy(s => s.EffectiveFrom)
            .Any(day => day.MaxBy(s => s.InstrumentWeightSetID)!.Count > 0);

    /// <summary>What the newest holdings report of each account lists.</summary>
    private async Task<HashSet<int>> HeldAsync()
    {
        var latest = (await context.Snapshots.Current().Where(s => s.ReportsHoldings).Select(s => new { s.SnapshotID, s.AccountID, s.AsOf, s.ImportBatchID }).ToListAsync())
            .GroupBy(s => s.AccountID)
            .Select(g => g.OrderByDescending(s => s.AsOf).ThenByDescending(s => s.ImportBatchID).First().SnapshotID)
            .ToList();
        return [.. await context.SnapshotLines.Where(l => latest.Contains(l.SnapshotID)).Select(l => l.InstrumentID).Distinct().ToListAsync()];
    }
}
