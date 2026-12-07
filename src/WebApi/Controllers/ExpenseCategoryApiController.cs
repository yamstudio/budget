using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

[Route("api/expense-categories", Name = "Expense Category API")]
[ApiController]
public class ExpenseCategoryApiController(BudgetDbContext context) : LookupControllerBase<ExpenseCategory, ExpenseCategoryInput>(context)
{
    protected override DbSet<ExpenseCategory> Rows => Context.ExpenseCategories;

    protected override string InUseMessage => "Cannot delete an expense category that is still used by expenses or budgets.";

    protected override ExpenseCategory Blank() => new() { DisplayName = "", Description = "" };

    protected override void Apply(ExpenseCategoryInput input, ExpenseCategory row) => input.ApplyTo(row);

    protected override async Task<bool> IsInUseAsync(int id) =>
        await Context.Expenses.AnyAsync(e => e.ExpenseCategoryID == id) || await Context.Budgets.AnyAsync(b => b.ExpenseCategoryID == id);

    [HttpGet(Name = "Get Expense Categories")]
    public Task<ICollection<ExpenseCategory>> GetExpenseCategories() => ListAsync();

    [HttpPost(Name = "Create Expense Category")]
    public Task<ExpenseCategory> CreateExpenseCategory(ExpenseCategoryInput input) => CreateAsync(input);

    [HttpPut("{expenseCategoryId}", Name = "Update Expense Category")]
    public Task<ActionResult<ExpenseCategory>> UpdateExpenseCategory(int expenseCategoryId, ExpenseCategoryInput input) => UpdateAsync(expenseCategoryId, input);

    [HttpDelete("{expenseCategoryId}", Name = "Delete Expense Category")]
    public Task<ActionResult<ExpenseCategory>> DeleteExpenseCategory(int expenseCategoryId) => DeleteAsync(expenseCategoryId);
}
