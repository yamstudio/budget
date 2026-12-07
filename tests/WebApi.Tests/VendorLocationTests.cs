using System.Net;
using System.Net.Http.Json;

using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>Vendors can carry a kind and an optional place (text plus coordinates); everything is optional.</summary>
public class VendorLocationTests(ApiFixture api) : ApiTestBase(api)
{
    private static string Name() => $"loc-{Guid.NewGuid().ToString("N")[..8]}";

    [Fact]
    public async Task A_vendor_without_location_fields_is_unclassified_with_no_place()
    {
        var vendor = await PostAsync<Vendor>("/api/vendors", new { displayName = Name(), description = "test" });

        Assert.Equal(VendorKind.Unclassified, vendor.Kind);
        Assert.Null(vendor.Address);
        Assert.Null(vendor.Latitude);
        Assert.Null(vendor.Longitude);
    }

    [Fact]
    public async Task Location_round_trips_through_create_update_and_list_and_can_be_cleared()
    {
        var vendor = await PostAsync<Vendor>("/api/vendors", new
        {
            displayName = Name(),
            description = "test",
            kind = "Physical",
            address = "1 Example Street",
            city = "Springfield",
            region = "IL",
            country = "Nowhere",
            latitude = 12.345678m,
            longitude = -98.765432m,
        });
        Assert.Equal(VendorKind.Physical, vendor.Kind);
        Assert.Equal(12.345678m, vendor.Latitude);
        Assert.Equal(-98.765432m, vendor.Longitude);

        var moved = await Client.PutAsJsonAsync($"/api/vendors/{vendor.VendorID}", new
        {
            displayName = vendor.DisplayName,
            description = "test",
            kind = "Physical",
            city = "Shelbyville",
            latitude = 1.5m,
            longitude = -2.5m,
        });
        moved.EnsureSuccessStatusCode();
        var stored = (await moved.Content.ReadFromJsonAsync<Vendor>())!;
        Assert.Equal("Shelbyville", stored.City);
        Assert.Null(stored.Address); // PUT replaces the row: omitted fields are cleared.

        var listed = (await Client.GetFromJsonAsync<List<Vendor>>("/api/vendors"))!.Single(v => v.VendorID == vendor.VendorID);
        Assert.Equal(1.5m, listed.Latitude);

        var cleared = await Client.PutAsJsonAsync($"/api/vendors/{vendor.VendorID}", new { displayName = vendor.DisplayName, description = "test", kind = "Remote" });
        var after = (await cleared.Content.ReadFromJsonAsync<Vendor>())!;
        Assert.Equal(VendorKind.Remote, after.Kind);
        Assert.Null(after.Latitude);
        Assert.Null(after.City);
    }

    [Theory]
    [InlineData(91, 0)]
    [InlineData(-91, 0)]
    [InlineData(0, 181)]
    [InlineData(0, -181)]
    public async Task Coordinates_outside_the_globe_are_rejected(decimal latitude, decimal longitude)
    {
        var response = await Client.PostAsJsonAsync("/api/vendors", new { displayName = Name(), description = "test", latitude, longitude });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Latitude_and_longitude_must_be_set_together()
    {
        var create = await Client.PostAsJsonAsync("/api/vendors", new { displayName = Name(), description = "test", latitude = 10m });
        Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);

        var vendor = await PostAsync<Vendor>("/api/vendors", new { displayName = Name(), description = "test" });
        var update = await Client.PutAsJsonAsync($"/api/vendors/{vendor.VendorID}", new { displayName = vendor.DisplayName, description = "test", longitude = 10m });
        Assert.Equal(HttpStatusCode.BadRequest, update.StatusCode);
    }

    [Fact]
    public async Task An_unknown_kind_is_rejected()
    {
        var response = await Client.PostAsJsonAsync("/api/vendors", new { displayName = Name(), description = "test", kind = "Spaceship" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
