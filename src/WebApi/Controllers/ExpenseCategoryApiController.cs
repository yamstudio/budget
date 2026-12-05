using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

[Route("api/expense-categories", Name = "Expense Category API")]
[ApiController]
public class ExpenseCategoryApiController : ControllerBase
{
    private readonly BudgetDbContext _context;

    public ExpenseCategoryApiController(BudgetDbContext context)
    {
        _context = context;
    }

    [HttpGet(Name = "Get Expense Categories")]
    public async Task<ICollection<ExpenseCategory>> GetExpenseCategories()
    {
        return await _context.ExpenseCategories.ToListAsync();
    }

    [HttpPost(Name = "Create Expense Category")]
    public async Task<ExpenseCategory> CreateExpenseCategory(ExpenseCategoryInput input)
    {
        var expenseCategory = new ExpenseCategory { DisplayName = input.DisplayName, Description = input.Description };
        input.ApplyTo(expenseCategory);
        _context.Add(expenseCategory);
        await _context.SaveChangesAsync();
        return expenseCategory;
    }

    [HttpPut("{expenseCategoryId}", Name = "Update Expense Category")]
    public async Task<ActionResult<ExpenseCategory>> UpdateExpenseCategory(int expenseCategoryId, ExpenseCategoryInput input)
    {
        var expenseCategoryToUpdate = await _context.ExpenseCategories.FirstOrDefaultAsync(e => e.ExpenseCategoryID == expenseCategoryId);
        if (expenseCategoryToUpdate == null)
        {
            return NotFound();
        }
        input.ApplyTo(expenseCategoryToUpdate);
        await _context.SaveChangesAsync();
        return expenseCategoryToUpdate;
    }

    [HttpDelete("{expenseCategoryId}", Name = "Delete Expense Category")]
    public async Task<ActionResult<ExpenseCategory>> DeleteExpenseCategory(int expenseCategoryId)
    {
        var expenseCategoryToDelete = await _context.ExpenseCategories.FirstOrDefaultAsync(e => e.ExpenseCategoryID == expenseCategoryId);
        if (expenseCategoryToDelete == null)
        {
            return NotFound();
        }
        // The database refuses to delete a row that is still referenced (and would raise a constraint error); answer with a clear 409 first.
        if (await _context.Expenses.AnyAsync(e => e.ExpenseCategoryID == expenseCategoryId) || await _context.Budgets.AnyAsync(b => b.ExpenseCategoryID == expenseCategoryId))
        {
            return Conflict("Cannot delete an expense category that is still used by expenses or budgets.");
        }
        _context.Remove(expenseCategoryToDelete);
        await _context.SaveChangesAsync();
        return expenseCategoryToDelete;
    }
}
