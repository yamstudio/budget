using System.Collections.Immutable;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

[Route("api/expenses", Name = "Expense API")]
[ApiController]
public class ExpenseApiController : ControllerBase
{
    private readonly BudgetDbContext _context;

    public ExpenseApiController(BudgetDbContext context)
    {
        _context = context;
    }

    [HttpGet(Name = "Get Expenses")]
    public async Task<ActionResult<ICollection<Expense>>> GetExpenses(
        [BindRequired, FromQuery(Name = "fromDate")] DateOnly fromDate,
        [BindRequired, FromQuery(Name = "toDate")] DateOnly toDate
    )
    {
        return await _context.Expenses
            .Where(e => e.Date >= fromDate)
            .Where(e => e.Date <= toDate)
            .ToListAsync();
    }

    [HttpPost(Name = "Create Expense")]
    public async Task<ActionResult<Expense>> CreateExpense(ExpenseInput input)
    {
        if (await CheckReferencesAsync(input) is { } problem)
        {
            return problem;
        }
        var expense = new Expense();
        input.ApplyTo(expense);
        _context.Add(expense);
        await _context.SaveChangesAsync();
        return expense;
    }

    [HttpPut("{expenseId}", Name = "Update Expense")]
    public async Task<ActionResult<Expense>> UpdateExpense(int expenseId, ExpenseInput input)
    {
        var expenseToUpdate = await _context.Expenses.FirstOrDefaultAsync(e => e.ExpenseID == expenseId);
        if (expenseToUpdate == null)
        {
            return NotFound();
        }
        if (await CheckReferencesAsync(input) is { } problem)
        {
            return problem;
        }
        input.ApplyTo(expenseToUpdate);
        await _context.SaveChangesAsync();
        return expenseToUpdate;
    }

    /// <summary>A 400 naming each lookup id that does not exist (the foreign keys would otherwise fail as a 500), or null.</summary>
    private async Task<ActionResult?> CheckReferencesAsync(ExpenseInput input)
    {
        if (!await _context.ExpenseCategories.AnyAsync(c => c.ExpenseCategoryID == input.ExpenseCategoryID))
        {
            ModelState.AddModelError(nameof(input.ExpenseCategoryID), "Unknown expense category.");
        }
        if (!await _context.Vendors.AnyAsync(v => v.VendorID == input.VendorID))
        {
            ModelState.AddModelError(nameof(input.VendorID), "Unknown vendor.");
        }
        if (!await _context.PaymentMethods.AnyAsync(p => p.PaymentMethodID == input.PaymentMethodID))
        {
            ModelState.AddModelError(nameof(input.PaymentMethodID), "Unknown payment method.");
        }
        return ModelState.IsValid ? null : ValidationProblem(ModelState);
    }

    [HttpDelete("{expenseId}", Name = "Delete Expense")]
    public async Task<ActionResult<Expense>> DeleteExpense(int expenseId)
    {
        var expenseToDelete = await _context.Expenses.FirstOrDefaultAsync(e => e.ExpenseID == expenseId);
        if (expenseToDelete == null)
        {
            return NotFound();
        }
        _context.Remove(expenseToDelete);
        await _context.SaveChangesAsync();
        return expenseToDelete;
    }

    [HttpGet("templates", Name = "Get Expense Templates")]
    public ActionResult<ICollection<ExpenseTemplate>> GetExpenseTemplates(
        [BindRequired, FromQuery(Name = "fromDate")] DateOnly fromDate,
        [BindRequired, FromQuery(Name = "toDate")] DateOnly toDate,
        [BindRequired, FromQuery(Name = "groupThreshold")] int groupThreshold,
        [BindRequired, FromQuery(Name = "maxResults")] int maxResults,
        [FromQuery(Name = "aggregateByAmount")] bool aggregateByAmount,
        [FromQuery(Name = "aggregateByExpenseCategory")] bool aggregateByExpenseCategory,
        [FromQuery(Name = "aggregateByPaymentMethod")] bool aggregateByPaymentMethod,
        [FromQuery(Name = "aggregateByVendor")] bool aggregateByVendor
    )
    {
        if (!aggregateByAmount && !aggregateByExpenseCategory && !aggregateByPaymentMethod && !aggregateByVendor)
        {
            return BadRequest("At least one aggregation option must be specified.");
        }
        if (groupThreshold < 1)
        {
            return BadRequest("Group threshold must be greater than or equal to 1.");
        }
        if (maxResults > 20)
        {
            return BadRequest("Max results must be less than or equal to 20.");
        }
        return (
            from expense in _context.Expenses
            where expense.Date >= fromDate
            where expense.Date <= toDate
            group expense by new
            {
                Amount = aggregateByAmount ? expense.Amount : -1,
                ExpenseCategoryID = aggregateByExpenseCategory ? expense.ExpenseCategoryID : -1,
                PaymentMethodId = aggregateByPaymentMethod ? expense.PaymentMethodID : -1,
                VendorId = aggregateByVendor ? expense.VendorID : -1,
            } into g
            select new
            {
                g.Key.Amount,
                g.Key.ExpenseCategoryID,
                g.Key.PaymentMethodId,
                g.Key.VendorId,
                Total = g.Count()
            }
        )
            .Where(g => g.Total > groupThreshold)
            .OrderByDescending(g => g.Total)
            .Take(maxResults)
            .Select(g =>
                new ExpenseTemplate
                {
                    Amount = aggregateByAmount ? g.Amount : null,
                    ExpenseCategoryID = aggregateByExpenseCategory ? g.ExpenseCategoryID : null,
                    PaymentMethodID = aggregateByPaymentMethod ? g.PaymentMethodId : null,
                    VendorID = aggregateByVendor ? g.VendorId : null,
                }
            )
            .ToImmutableList();
    }
}
