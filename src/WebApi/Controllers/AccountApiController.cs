using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

[Route("api/accounts", Name = "Account API")]
[ApiController]
public class AccountApiController(BudgetDbContext context) : ControllerBase
{
    [HttpGet(Name = "Get Accounts")]
    public async Task<ICollection<Account>> GetAccounts() => await context.Accounts.OrderBy(a => a.DisplayName).ThenBy(a => a.AccountID).ToListAsync();

    [HttpPost(Name = "Create Account")]
    public async Task<ActionResult<Account>> CreateAccount(AccountInput input)
    {
        var account = new Account { Institution = "", Last4 = "", DisplayName = "" };
        input.ApplyTo(account);
        if (await IsTakenAsync(account))
        {
            return Conflict(TakenMessage);
        }
        context.Add(account);
        await context.SaveChangesAsync();
        return account;
    }

    [HttpPut("{accountId}", Name = "Update Account")]
    public async Task<ActionResult<Account>> UpdateAccount(int accountId, AccountInput input)
    {
        var account = await context.Accounts.FindAsync(accountId);
        if (account is null)
        {
            return NotFound();
        }
        input.ApplyTo(account);
        if (await IsTakenAsync(account))
        {
            return Conflict(TakenMessage);
        }
        await context.SaveChangesAsync();
        return account;
    }

    [HttpDelete("{accountId}", Name = "Delete Account")]
    public async Task<ActionResult<Account>> DeleteAccount(int accountId)
    {
        var account = await context.Accounts.FindAsync(accountId);
        if (account is null)
        {
            return NotFound();
        }
        // Reverted imports count too: their rows are kept, so the account stays.
        if (await context.LedgerEntries.AnyAsync(e => e.AccountID == accountId) || await context.Snapshots.AnyAsync(s => s.AccountID == accountId))
        {
            return Conflict("Imported files name this account, so it cannot be deleted.");
        }
        context.Remove(account);
        await context.SaveChangesAsync();
        return account;
    }

    private const string TakenMessage = "Another account has this institution and last digits.";

    private Task<bool> IsTakenAsync(Account account) =>
        context.Accounts.AnyAsync(a => a.AccountID != account.AccountID && a.Institution == account.Institution && a.Last4 == account.Last4);
}
