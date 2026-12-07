using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

[Route("api/incomes", Name = "Income API")]
[ApiController]
public class IncomeApiController : ControllerBase
{
    private readonly BudgetDbContext _context;

    public IncomeApiController(BudgetDbContext context)
    {
        _context = context;
    }

    [HttpGet(Name = "Get Incomes")]
    public async Task<ICollection<Income>> GetIncomes(
        [BindRequired, FromQuery(Name = "fromDate")] DateOnly fromDate,
        [BindRequired, FromQuery(Name = "toDate")] DateOnly toDate
    )
    {
        return await _context.Incomes
            .Where(income => income.Date >= fromDate)
            .Where(income => income.Date <= toDate)
            .ToListAsync();
    }

    [HttpPost(Name = "Create Income")]
    public async Task<ActionResult<Income>> CreateIncome(IncomeInput input)
    {
        if (await CheckReferencesAsync(input) is { } problem)
        {
            return problem;
        }
        var income = new Income();
        input.ApplyTo(income);
        _context.Add(income);
        await _context.SaveChangesAsync();
        return income;
    }

    [HttpPut("{incomeId}", Name = "Update Income")]
    public async Task<ActionResult<Income>> UpdateIncome(int incomeId, IncomeInput input)
    {
        var incomeToUpdate = await _context.Incomes.FirstOrDefaultAsync(e => e.IncomeID == incomeId);
        if (incomeToUpdate == null)
        {
            return NotFound();
        }
        if (await CheckReferencesAsync(input) is { } problem)
        {
            return problem;
        }
        input.ApplyTo(incomeToUpdate);
        await _context.SaveChangesAsync();
        return incomeToUpdate;
    }

    /// <summary>A 400 naming each lookup id that does not exist (the foreign keys would otherwise fail as a 500), or null.</summary>
    private async Task<ActionResult?> CheckReferencesAsync(IncomeInput input)
    {
        if (!await _context.IncomeCategories.AnyAsync(c => c.IncomeCategoryID == input.IncomeCategoryID))
        {
            ModelState.AddModelError(nameof(input.IncomeCategoryID), "Unknown income category.");
        }
        if (!await _context.IncomeSources.AnyAsync(s => s.IncomeSourceID == input.IncomeSourceID))
        {
            ModelState.AddModelError(nameof(input.IncomeSourceID), "Unknown income source.");
        }
        return ModelState.IsValid ? null : ValidationProblem(ModelState);
    }

    [HttpDelete("{incomeId}", Name = "Delete Income")]
    public async Task<ActionResult<Income>> DeleteIncome(int incomeId)
    {
        var incomeToDelete = await _context.Incomes.FirstOrDefaultAsync(e => e.IncomeID == incomeId);
        if (incomeToDelete == null)
        {
            return NotFound();
        }
        _context.Remove(incomeToDelete);
        await _context.SaveChangesAsync();
        return incomeToDelete;
    }
}
