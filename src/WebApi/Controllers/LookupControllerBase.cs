using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

/// <summary>
/// The list / create / update / delete logic the five lookup tables share. It holds protected helpers, not actions: each
/// controller keeps its own thin actions, so route templates, parameter names and operation names (all part of the OpenAPI
/// contract) stay explicit and unchanged.
/// </summary>
/// <typeparam name="TRow">The lookup entity.</typeparam>
/// <typeparam name="TInput">The request record that writes it.</typeparam>
public abstract class LookupControllerBase<TRow, TInput>(BudgetDbContext context) : ControllerBase
    where TRow : class, INamedLookup
    where TInput : NamedInput
{
    protected BudgetDbContext Context { get; } = context;

    /// <summary>The table this controller serves.</summary>
    protected abstract DbSet<TRow> Rows { get; }

    /// <summary>A new row with placeholder values, before <see cref="Apply"/> fills it in.</summary>
    protected abstract TRow Blank();

    /// <summary>Copies the request's fields onto the row.</summary>
    protected abstract void Apply(TInput input, TRow row);

    /// <summary>Whether any expense, income or budget still points at this row.</summary>
    protected abstract Task<bool> IsInUseAsync(int id);

    /// <summary>The 409 text when <see cref="IsInUseAsync"/> is true.</summary>
    protected abstract string InUseMessage { get; }

    protected async Task<ICollection<TRow>> ListAsync() => await Rows.ToListAsync();

    protected async Task<TRow> CreateAsync(TInput input)
    {
        var row = Blank();
        Apply(input, row);
        Context.Add(row);
        await Context.SaveChangesAsync();
        return row;
    }

    protected async Task<ActionResult<TRow>> UpdateAsync(int id, TInput input)
    {
        var row = await Rows.FindAsync(id);
        if (row is null)
        {
            return NotFound();
        }
        Apply(input, row);
        await Context.SaveChangesAsync();
        return row;
    }

    protected async Task<ActionResult<TRow>> DeleteAsync(int id)
    {
        var row = await Rows.FindAsync(id);
        if (row is null)
        {
            return NotFound();
        }
        // The database refuses to delete a row that is still referenced (and would raise a constraint error); answer with a clear 409 first.
        if (await IsInUseAsync(id))
        {
            return Conflict(InUseMessage);
        }
        Context.Remove(row);
        await Context.SaveChangesAsync();
        return row;
    }
}
