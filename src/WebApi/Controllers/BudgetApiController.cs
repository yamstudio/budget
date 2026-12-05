using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using YamStudio.Belfast.WebApi.Budgets;
using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

/// <summary>One cell of the budget grid: a category in a month. A null amount deletes the cell.</summary>
public record BudgetCell(int ExpenseCategoryID, DateOnly Month, decimal? Amount = null);

/// <summary>Monthly budgets, one row per category and month (docs/budgets.md).</summary>
[Route("api/budgets", Name = "Budget API")]
[ApiController]
public class BudgetApiController(BudgetDbContext context) : ControllerBase
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    /// <summary>Rows whose month falls in the range; the range is widened to whole months.</summary>
    [HttpGet(Name = "Get Budgets")]
    public async Task<ActionResult<ICollection<Budget>>> GetBudgets(
        [BindRequired, FromQuery(Name = "from")] DateOnly from,
        [BindRequired, FromQuery(Name = "to")] DateOnly to
    )
    {
        if (from > to)
        {
            return BadRequest("from must not be after to.");
        }
        var first = BudgetProration.MonthStart(from);
        var last = BudgetProration.MonthStart(to);
        return await context.Budgets
            .Where(b => b.Month >= first && b.Month <= last)
            .OrderBy(b => b.ExpenseCategoryID)
            .ThenBy(b => b.Month)
            .ToListAsync();
    }

    /// <summary>
    /// Bulk upsert, all or nothing. Each cell sets the budget of a category for a month; a null amount deletes the cell.
    /// Returns the stored rows for the cells that were set.
    /// </summary>
    [HttpPut(Name = "Save Budgets")]
    public async Task<ActionResult<ICollection<Budget>>> SaveBudgets([FromBody] BudgetCell[] cells)
    {
        foreach (var cell in cells)
        {
            if (cell.Month.Day != 1)
            {
                return BadRequest("month must be the first day of a month.");
            }
            if (cell.Amount < 0)
            {
                return BadRequest("amount must not be negative.");
            }
        }
        if (cells.GroupBy(c => (c.ExpenseCategoryID, c.Month)).Any(g => g.Count() > 1))
        {
            return BadRequest("Each category and month may appear only once.");
        }
        var categoryIds = cells.Select(c => c.ExpenseCategoryID).Distinct().ToArray();
        var known = await context.ExpenseCategories.CountAsync(c => categoryIds.Contains(c.ExpenseCategoryID));
        if (known != categoryIds.Length)
        {
            return BadRequest("Unknown expense category.");
        }

        var months = cells.Select(c => c.Month).Distinct().ToArray();
        var existing = (await context.Budgets.Where(b => categoryIds.Contains(b.ExpenseCategoryID) && months.Contains(b.Month)).ToListAsync())
            .ToDictionary(b => (b.ExpenseCategoryID, b.Month));
        var stored = new List<Budget>();
        foreach (var cell in cells)
        {
            existing.TryGetValue((cell.ExpenseCategoryID, cell.Month), out var row);
            if (cell.Amount is not { } amount)
            {
                if (row is not null) context.Remove(row);
                continue;
            }
            if (row is null)
            {
                row = new Budget { ExpenseCategoryID = cell.ExpenseCategoryID, Month = cell.Month, Amount = amount };
                context.Add(row);
            }
            else
            {
                row.Amount = amount;
            }
            stored.Add(row);
        }
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation })
        {
            return Conflict("Another change saved a budget for the same category and month. Reload and try again.");
        }
        return stored.OrderBy(b => b.ExpenseCategoryID).ThenBy(b => b.Month).ToList();
    }
}
