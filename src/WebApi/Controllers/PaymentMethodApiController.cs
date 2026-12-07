using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

[Route("api/payment-methods", Name = "Payment Method API")]
[ApiController]
public class PaymentMethodApiController(BudgetDbContext context) : LookupControllerBase<PaymentMethod, NamedInput>(context)
{
    protected override DbSet<PaymentMethod> Rows => Context.PaymentMethods;

    protected override string InUseMessage => "Cannot delete a payment method that is still used by expenses.";

    protected override PaymentMethod Blank() => new() { DisplayName = "", Description = "" };

    protected override void Apply(NamedInput input, PaymentMethod row) => input.ApplyTo(row);

    protected override Task<bool> IsInUseAsync(int id) =>
        Context.Expenses.AnyAsync(e => e.PaymentMethodID == id);

    [HttpGet(Name = "Get Payment Methods")]
    public Task<ICollection<PaymentMethod>> GetPaymentMethods() => ListAsync();

    [HttpPost(Name = "Create Payment Method")]
    public Task<PaymentMethod> CreatePaymentMethod(NamedInput input) => CreateAsync(input);

    [HttpPut("{paymentMethodId}", Name = "Update Payment Method")]
    public Task<ActionResult<PaymentMethod>> UpdatePaymentMethod(int paymentMethodId, NamedInput input) => UpdateAsync(paymentMethodId, input);

    [HttpDelete("{paymentMethodId}", Name = "Delete Payment Method")]
    public Task<ActionResult<PaymentMethod>> DeletePaymentMethod(int paymentMethodId) => DeleteAsync(paymentMethodId);
}
