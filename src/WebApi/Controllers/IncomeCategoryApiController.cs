using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

[Route("api/income-categories", Name = "Income Category API")]
[ApiController]
public class IncomeCategoryApiController(BudgetDbContext context) : LookupControllerBase<IncomeCategory, NamedInput>(context)
{
    protected override DbSet<IncomeCategory> Rows => Context.IncomeCategories;

    protected override string InUseMessage => "Cannot delete an income category that is still used by incomes.";

    protected override IncomeCategory Blank() => new() { DisplayName = "", Description = "" };

    protected override void Apply(NamedInput input, IncomeCategory row) => input.ApplyTo(row);

    protected override Task<bool> IsInUseAsync(int id) =>
        Context.Incomes.AnyAsync(i => i.IncomeCategoryID == id);

    [HttpGet(Name = "Get Income Categories")]
    public Task<ICollection<IncomeCategory>> GetIncomeCategories() => ListAsync();

    [HttpPost(Name = "Create Income Category")]
    public Task<IncomeCategory> CreateIncomeCategory(NamedInput input) => CreateAsync(input);

    [HttpPut("{incomeCategoryId}", Name = "Update Income Category")]
    public Task<ActionResult<IncomeCategory>> UpdateIncomeCategory(int incomeCategoryId, NamedInput input) => UpdateAsync(incomeCategoryId, input);

    [HttpDelete("{incomeCategoryId}", Name = "Delete Income Category")]
    public Task<ActionResult<IncomeCategory>> DeleteIncomeCategory(int incomeCategoryId) => DeleteAsync(incomeCategoryId);
}
