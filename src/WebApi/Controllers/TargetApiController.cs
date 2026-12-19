using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

public sealed record TargetSetRow(DateOnly EffectiveFrom, DateTimeOffset RecordedAt, decimal CashReserve, IReadOnlyList<TargetLineRow> Lines);

/// <summary>
/// Target sets by effective day. Saving and removing only add versions. The days listed are those whose latest version is not
/// a removal.
/// </summary>
[Route("api/targets", Name = "Target API")]
[ApiController]
public class TargetApiController(BudgetDbContext context, TimeProvider clock) : ControllerBase
{
    [HttpGet(Name = "Get Targets")]
    public async Task<ICollection<TargetSetRow>> GetTargets() =>
    [
        .. (await context.TargetSets.AsNoTracking().Include(s => s.Lines).ToListAsync())
            .GroupBy(s => s.EffectiveFrom)
            .Select(day => day.MaxBy(s => s.TargetSetID)!)
            .Where(s => !s.IsRemoved)
            .OrderByDescending(s => s.EffectiveFrom)
            .Select(Row),
    ];

    [HttpPost(Name = "Save Targets")]
    public async Task<ActionResult<TargetSetRow>> SaveTargets(TargetSetInput input)
    {
        if (await RefusalAsync(input.Lines) is { } refusal)
        {
            return Problem(refusal, statusCode: StatusCodes.Status400BadRequest);
        }
        var set = new TargetSet
        {
            EffectiveFrom = input.EffectiveFrom,
            RecordedAt = clock.GetUtcNow(),
            CashReserve = input.CashReserve,
            Lines = [.. input.Lines.Select(l => new TargetLine { AssetCategoryID = l.AssetCategoryID, Percent = l.Percent, PreferredInstrumentID = l.PreferredInstrumentID })],
        };
        context.Add(set);
        await context.SaveChangesAsync();
        return Row(set);
    }

    [HttpDelete("{effectiveFrom}", Name = "Remove Targets")]
    public async Task<ActionResult> RemoveTargets(DateOnly effectiveFrom)
    {
        var latest = await context.TargetSets.Where(s => s.EffectiveFrom == effectiveFrom).OrderByDescending(s => s.TargetSetID).FirstOrDefaultAsync();
        if (latest is null || latest.IsRemoved)
        {
            return NotFound();
        }
        context.Add(new TargetSet { EffectiveFrom = effectiveFrom, RecordedAt = clock.GetUtcNow(), IsRemoved = true, CashReserve = 0 });
        await context.SaveChangesAsync();
        return NoContent();
    }

    private static TargetSetRow Row(TargetSet set) =>
        new(set.EffectiveFrom, set.RecordedAt, set.CashReserve,
            [.. set.Lines.OrderBy(l => l.AssetCategoryID).Select(l => new TargetLineRow(l.AssetCategoryID, l.Percent, l.PreferredInstrumentID))]);

    /// <summary>
    /// The top categories add to 100, and so do those under every category that has a proportion and children; a category left
    /// out counts as 0.
    /// </summary>
    private async Task<string?> RefusalAsync(IReadOnlyList<TargetLineRow> lines)
    {
        var categories = await context.AssetCategories.AsNoTracking().ToDictionaryAsync(c => c.AssetCategoryID);
        if (lines.Any(l => !categories.ContainsKey(l.AssetCategoryID)))
        {
            return "No such category.";
        }
        var percents = lines.ToDictionary(l => l.AssetCategoryID, l => l.Percent);
        var children = categories.Values.ToLookup(c => c.ParentID, c => c.AssetCategoryID);
        var groups = percents.Where(p => p.Value > 0 && children[p.Key].Any()).Select(p => (int?)p.Key)
            .Concat(lines.Select(l => categories[l.AssetCategoryID].ParentID))
            .Append(null)
            .Distinct();
        foreach (var parent in groups)
        {
            var sum = children[parent].Sum(id => percents.GetValueOrDefault(id));
            var parentPercent = parent is { } p ? percents.GetValueOrDefault(p) : 100;
            if (sum != 100 && (parentPercent > 0 || sum != 0))
            {
                return parent is { } id ? $"The categories under {categories[id].Name} must add up to 100." : "The top categories must add up to 100.";
            }
            if (parentPercent == 0 && sum != 0)
            {
                return "A category at 0 cannot divide anything under it.";
            }
        }

        var preferred = lines.Where(l => l.PreferredInstrumentID is not null).ToList();
        if (preferred.Any(l => children[l.AssetCategoryID].Any()))
        {
            return "A preferred instrument goes on a category that has nothing under it.";
        }
        var ids = preferred.Select(l => l.PreferredInstrumentID!.Value).Distinct().ToList();
        return await context.Instruments.CountAsync(i => ids.Contains(i.InstrumentID) && !i.IsCashEquivalent && i.SameAsInstrumentID == null) == ids.Count
            ? null
            : "A preferred instrument must be one that takes weights.";
    }
}
