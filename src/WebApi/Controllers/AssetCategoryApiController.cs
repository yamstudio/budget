using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

/// <summary>The category tree. A category that weights or targets name keeps its parent, so that what was saved still adds up.</summary>
[Route("api/asset-categories", Name = "Asset Category API")]
[ApiController]
public class AssetCategoryApiController(BudgetDbContext context) : ControllerBase
{
    [HttpGet(Name = "Get Asset Categories")]
    public async Task<ICollection<AssetCategory>> GetAssetCategories() =>
        await context.AssetCategories.OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ThenBy(c => c.AssetCategoryID).ToListAsync();

    [HttpPost(Name = "Create Asset Category")]
    public async Task<ActionResult<AssetCategory>> CreateAssetCategory(AssetCategoryInput input)
    {
        var category = new AssetCategory { Name = "" };
        if (await ApplyAsync(category, input) is { } refusal)
        {
            return refusal;
        }
        context.Add(category);
        await context.SaveChangesAsync();
        return category;
    }

    [HttpPut("{assetCategoryId}", Name = "Update Asset Category")]
    public async Task<ActionResult<AssetCategory>> UpdateAssetCategory(int assetCategoryId, AssetCategoryInput input)
    {
        var category = await context.AssetCategories.FindAsync(assetCategoryId);
        if (category is null)
        {
            return NotFound();
        }
        if (category.ParentID != input.ParentID && await IsUsedAsync(assetCategoryId))
        {
            return Conflict("Weights or targets name this category, so it cannot move. Add a new category instead.");
        }
        if (await ApplyAsync(category, input) is { } refusal)
        {
            return refusal;
        }
        await context.SaveChangesAsync();
        return category;
    }

    [HttpDelete("{assetCategoryId}", Name = "Delete Asset Category")]
    public async Task<ActionResult<AssetCategory>> DeleteAssetCategory(int assetCategoryId)
    {
        var category = await context.AssetCategories.FindAsync(assetCategoryId);
        if (category is null)
        {
            return NotFound();
        }
        if (await context.AssetCategories.AnyAsync(c => c.ParentID == assetCategoryId))
        {
            return Conflict("Delete the categories under it first.");
        }
        // Superseded versions count too: they are kept.
        if (await IsUsedAsync(assetCategoryId))
        {
            return Conflict("Weights or targets name this category, so it cannot be deleted.");
        }
        context.Remove(category);
        await context.SaveChangesAsync();
        return category;
    }

    private async Task<bool> IsUsedAsync(int id) =>
        await context.InstrumentWeights.AnyAsync(w => w.AssetCategoryID == id) || await context.TargetLines.AnyAsync(l => l.AssetCategoryID == id);

    private async Task<ActionResult?> ApplyAsync(AssetCategory category, AssetCategoryInput input)
    {
        var all = await context.AssetCategories.AsNoTracking().ToDictionaryAsync(c => c.AssetCategoryID);
        var name = input.Name.Trim();
        var depth = 1;
        for (var parent = input.ParentID; parent is { } id; parent = all[id].ParentID)
        {
            if (!all.ContainsKey(id))
            {
                return Problem("No such parent category.", statusCode: StatusCodes.Status400BadRequest);
            }
            if (id == category.AssetCategoryID)
            {
                return Problem("A category cannot go under itself.", statusCode: StatusCodes.Status400BadRequest);
            }
            depth++;
        }
        if (depth + Height(category.AssetCategoryID, [.. all.Values]) > AssetCategory.MaxDepth)
        {
            return Problem($"Categories go {AssetCategory.MaxDepth} levels deep.", statusCode: StatusCodes.Status400BadRequest);
        }
        if (all.Values.Any(c => c.AssetCategoryID != category.AssetCategoryID && c.ParentID == input.ParentID && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            return Conflict("A category beside it has this name.");
        }
        category.ParentID = input.ParentID;
        category.Name = name;
        category.SortOrder = input.SortOrder;
        return null;
    }

    /// <summary>Levels below a category (0 for a leaf, and for one not saved yet).</summary>
    private static int Height(int id, IReadOnlyCollection<AssetCategory> all) =>
        id == 0 ? 0 : all.Where(c => c.ParentID == id).Select(c => 1 + Height(c.AssetCategoryID, all)).DefaultIfEmpty(0).Max();
}
