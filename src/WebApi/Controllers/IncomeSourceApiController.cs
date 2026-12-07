using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

[Route("api/income-sources", Name = "Income Source API")]
[ApiController]
public class IncomeSourceApiController(BudgetDbContext context) : LookupControllerBase<IncomeSource, NamedInput>(context)
{
    protected override DbSet<IncomeSource> Rows => Context.IncomeSources;

    protected override string InUseMessage => "Cannot delete an income source that is still used by incomes.";

    protected override IncomeSource Blank() => new() { DisplayName = "", Description = "" };

    protected override void Apply(NamedInput input, IncomeSource row) => input.ApplyTo(row);

    protected override Task<bool> IsInUseAsync(int id) =>
        Context.Incomes.AnyAsync(i => i.IncomeSourceID == id);

    [HttpGet(Name = "Get Income Sources")]
    public Task<ICollection<IncomeSource>> GetIncomeSources() => ListAsync();

    [HttpPost(Name = "Create Income Source")]
    public Task<IncomeSource> CreateIncomeSource(NamedInput input) => CreateAsync(input);

    [HttpPut("{incomeSourceId}", Name = "Update Income Source")]
    public Task<ActionResult<IncomeSource>> UpdateIncomeSource(int incomeSourceId, NamedInput input) => UpdateAsync(incomeSourceId, input);

    [HttpDelete("{incomeSourceId}", Name = "Delete Income Source")]
    public Task<ActionResult<IncomeSource>> DeleteIncomeSource(int incomeSourceId) => DeleteAsync(incomeSourceId);
}
