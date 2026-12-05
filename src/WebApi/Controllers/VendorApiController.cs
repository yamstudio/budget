using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Controllers;

[Route("api/vendors", Name = "Vendor API")]
[ApiController]
public class VendorApiController : ControllerBase
{
    private const string VendorFields =
        $"{nameof(Vendor.DisplayName)},{nameof(Vendor.Description)},{nameof(Vendor.Kind)},{nameof(Vendor.Address)},{nameof(Vendor.City)},"
        + $"{nameof(Vendor.Region)},{nameof(Vendor.Country)},{nameof(Vendor.Latitude)},{nameof(Vendor.Longitude)}";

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
    public async Task<ActionResult<Vendor>> CreateVendor(
        [Bind(VendorFields)] Vendor vendor
    )
    {
        if (vendor.Latitude.HasValue != vendor.Longitude.HasValue)
        {
            return BadRequest("Latitude and longitude must be set together.");
        }
        _context.Add(vendor);
        await _context.SaveChangesAsync();
        return vendor;
    }

    [HttpPut("{vendorId}", Name = "Update Vendor")]
    public async Task<ActionResult<Vendor>> UpdateVendor(
        int vendorId,
        [Bind(VendorFields)] Vendor vendor
    )
    {
        if (vendor.Latitude.HasValue != vendor.Longitude.HasValue)
        {
            return BadRequest("Latitude and longitude must be set together.");
        }
        var vendorToUpdate = await _context.Vendors.FirstOrDefaultAsync(e => e.VendorID == vendorId);
        if (vendorToUpdate == null)
        {
            return NotFound();
        }
        vendorToUpdate.DisplayName = vendor.DisplayName;
        vendorToUpdate.Description = vendor.Description;
        vendorToUpdate.Kind = vendor.Kind;
        vendorToUpdate.Address = vendor.Address;
        vendorToUpdate.City = vendor.City;
        vendorToUpdate.Region = vendor.Region;
        vendorToUpdate.Country = vendor.Country;
        vendorToUpdate.Latitude = vendor.Latitude;
        vendorToUpdate.Longitude = vendor.Longitude;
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
