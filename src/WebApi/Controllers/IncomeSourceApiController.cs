using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

[Route("api/income-sources", Name = "Income Source API")]
[ApiController]
public class IncomeSourceApiController : ControllerBase
{
    private readonly BudgetDbContext _context;

    public IncomeSourceApiController(BudgetDbContext context)
    {
        _context = context;
    }

    [HttpGet(Name = "Get Income Sources")]
    public async Task<ICollection<IncomeSource>> GetIncomeSources()
    {
        return await _context.IncomeSources.ToListAsync();
    }

    [HttpPost(Name = "Create Income Source")]
    public async Task<IncomeSource> CreateIncomeSource(NamedInput input)
    {
        var incomeSource = new IncomeSource() { DisplayName = input.DisplayName, Description = input.Description };
        input.ApplyTo(incomeSource);
        _context.Add(incomeSource);
        await _context.SaveChangesAsync();
        return incomeSource;
    }

    [HttpPut("{incomeSourceId}", Name = "Update Income Source")]
    public async Task<ActionResult<IncomeSource>> UpdateIncomeSource(int incomeSourceId, NamedInput input)
    {
        var incomeSourceToUpdate = await _context.IncomeSources.FirstOrDefaultAsync(e => e.IncomeSourceID == incomeSourceId);
        if (incomeSourceToUpdate == null)
        {
            return NotFound();
        }
        input.ApplyTo(incomeSourceToUpdate);
        await _context.SaveChangesAsync();
        return incomeSourceToUpdate;
    }

    [HttpDelete("{incomeSourceId}", Name = "Delete Income Source")]
    public async Task<ActionResult<IncomeSource>> DeleteIncomeSource(int incomeSourceId)
    {
        var incomeSourceToDelete = await _context.IncomeSources.FirstOrDefaultAsync(e => e.IncomeSourceID == incomeSourceId);
        if (incomeSourceToDelete == null)
        {
            return NotFound();
        }
        // The database refuses to delete a row that is still referenced (and would raise a constraint error); answer with a clear 409 first.
        if (await _context.Incomes.AnyAsync(i => i.IncomeSourceID == incomeSourceId))
        {
            return Conflict("Cannot delete an income source that is still used by incomes.");
        }
        _context.Remove(incomeSourceToDelete);
        await _context.SaveChangesAsync();
        return incomeSourceToDelete;
    }
}
