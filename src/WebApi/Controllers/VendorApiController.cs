using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

[Route("api/vendors", Name = "Vendor API")]
[ApiController]
public class VendorApiController(BudgetDbContext context) : LookupControllerBase<Vendor, VendorInput>(context)
{
    protected override DbSet<Vendor> Rows => Context.Vendors;

    protected override string InUseMessage => "Cannot delete a vendor that is still used by expenses.";

    protected override Vendor Blank() => new() { DisplayName = "", Description = "" };

    protected override void Apply(VendorInput input, Vendor row) => input.ApplyTo(row);

    protected override Task<bool> IsInUseAsync(int id) =>
        Context.Expenses.AnyAsync(e => e.VendorID == id);

    [HttpGet(Name = "Get Vendors")]
    public Task<ICollection<Vendor>> GetVendors() => ListAsync();

    [HttpPost(Name = "Create Vendor")]
    public Task<Vendor> CreateVendor(VendorInput input) => CreateAsync(input);

    [HttpPut("{vendorId}", Name = "Update Vendor")]
    public Task<ActionResult<Vendor>> UpdateVendor(int vendorId, VendorInput input) => UpdateAsync(vendorId, input);

    [HttpDelete("{vendorId}", Name = "Delete Vendor")]
    public Task<ActionResult<Vendor>> DeleteVendor(int vendorId) => DeleteAsync(vendorId);
}
