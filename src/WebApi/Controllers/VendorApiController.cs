using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

[Route("api/vendors", Name = "Vendor API")]
[ApiController]
public class VendorApiController : ControllerBase
{
    private readonly BudgetDbContext _context;

    public VendorApiController(BudgetDbContext context)
    {
        _context = context;
    }

    [HttpGet(Name = "Get Vendors")]
    public async Task<ICollection<Vendor>> GetVendors()
    {
        return await _context.Vendors.ToListAsync();
    }

    [HttpPost(Name = "Create Vendor")]
    public async Task<Vendor> CreateVendor(VendorInput input)
    {
        var vendor = new Vendor { DisplayName = input.DisplayName, Description = input.Description };
        input.ApplyTo(vendor);
        _context.Add(vendor);
        await _context.SaveChangesAsync();
        return vendor;
    }

    [HttpPut("{vendorId}", Name = "Update Vendor")]
    public async Task<ActionResult<Vendor>> UpdateVendor(int vendorId, VendorInput input)
    {
        var vendorToUpdate = await _context.Vendors.FirstOrDefaultAsync(e => e.VendorID == vendorId);
        if (vendorToUpdate == null)
        {
            return NotFound();
        }
        input.ApplyTo(vendorToUpdate);
        await _context.SaveChangesAsync();
        return vendorToUpdate;
    }

    [HttpDelete("{vendorId}", Name = "Delete Vendor")]
    public async Task<ActionResult<Vendor>> DeleteVendor(int vendorId)
    {
        var vendorToDelete = await _context.Vendors.FirstOrDefaultAsync(e => e.VendorID == vendorId);
        if (vendorToDelete == null)
        {
            return NotFound();
        }
        // The database refuses to delete a row that is still referenced (and would raise a constraint error); answer with a clear 409 first.
        if (await _context.Expenses.AnyAsync(e => e.VendorID == vendorId))
        {
            return Conflict("Cannot delete a vendor that is still used by expenses.");
        }
        _context.Remove(vendorToDelete);
        await _context.SaveChangesAsync();
        return vendorToDelete;
    }
}
