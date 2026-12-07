using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;

using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>A controller that exists only in the test assembly, to produce an unhandled exception.</summary>
[ApiController]
[Route("__test/throw")]
public class ThrowingController : ControllerBase
{
    [HttpGet]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822", Justification = "A controller action is an instance method.")]
    public IActionResult Get() => throw new InvalidOperationException("secret-detail-that-must-not-leak");
}

/// <summary>
/// Test-only endpoints that write without the checks the real controllers make, to reach the database's own refusals.
/// </summary>
[ApiController]
[Route("__test/raw")]
public class RawWriteController(BudgetDbContext db) : ControllerBase
{
    [HttpDelete("vendors/{id:int}")]
    public async Task<IActionResult> DeleteVendor(int id)
    {
        db.Remove(new Vendor { VendorID = id, DisplayName = "x", Description = "x" });
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("expenses")]
    public async Task<IActionResult> CreateExpenseWithoutChecks(ExpenseInput input)
    {
        var expense = new Expense();
        input.ApplyTo(expense);
        db.Add(expense);
        await db.SaveChangesAsync();
        return NoContent();
    }
}

/// <summary>Errors leave as problem details without internals, and every response carries the security headers.</summary>
public class ErrorPipelineTests(ApiFixture api) : ApiTestBase(api), IDisposable
{
    // Added only to this factory, so the shared API (and its OpenAPI document) never contains the throwing route.
    // The ApiFixture has set the database variable by now, and this route never reaches the database.
    private readonly WebApplicationFactory<Program> _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        b.UseEnvironment("Testing").ConfigureServices(s => s.AddControllers().AddApplicationPart(typeof(ThrowingController).Assembly))
    );

    public void Dispose()
    {
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task An_unhandled_exception_is_a_500_problem_without_the_exception_text()
    {
        using var client = _factory.CreateClient();
        var response = await client.GetAsync("/__test/throw");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("secret-detail", body);
        Assert.Equal(500, JsonElement.Parse(body).GetProperty("status").GetInt32());
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task A_status_code_without_a_body_gets_a_problem_body()
    {
        var response = await Client.PutAsync("/api/expenses/1", new StringContent("{}", System.Text.Encoding.UTF8, "text/plain"));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(415, problem.GetProperty("status").GetInt32());
    }

    [Theory]
    [InlineData("/api/vendors")]
    [InlineData("/api/does-not-exist")]
    [InlineData("/")]
    public async Task Every_response_carries_the_security_headers(string path)
    {
        var response = await Client.GetAsync(path);

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        // Pinned on purpose: "no-referrer" and "same-origin" make OpenStreetMap block the map tiles and the address lookup (it
        // requires a Referer).
        Assert.Equal("strict-origin-when-cross-origin", response.Headers.GetValues("Referrer-Policy").Single());
        var csp = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("default-src 'self'", csp);
        Assert.Contains("object-src 'none'", csp);
        Assert.DoesNotContain("script-src 'self' 'unsafe", csp); // scripts are never allowed inline or eval'd
    }

    [Fact]
    public async Task A_foreign_key_violation_on_delete_is_a_409_problem_not_a_500()
    {
        var (category, vendor, method) = await CreateLookupsAsync();
        await CreateExpenseAsync(category, vendor, method, 5m, "2008-02-02");
        using var client = _factory.CreateClient();

        var response = await client.DeleteAsync($"/__test/raw/vendors/{vendor}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("still used", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task A_foreign_key_violation_on_write_is_a_400_problem_not_a_500()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/__test/raw/expenses", new
        {
            expenseCategoryID = 2_000_000_000,
            vendorID = 2_000_000_000,
            paymentMethodID = 2_000_000_000,
            amount = 1m,
            date = "2008-02-02",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("does not exist", problem.GetProperty("detail").GetString());
    }
}

