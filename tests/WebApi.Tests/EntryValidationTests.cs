using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using YamStudio.Belfast.WebApi.Models;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>What the expense and income endpoints refuse to store, and that income gets the same CRUD coverage as expenses.</summary>
public class EntryValidationTests(ApiFixture api) : ApiTestBase(api)
{
    private async Task<(int categoryId, int sourceId)> CreateIncomeLookupsAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var category = await PostAsync<IncomeCategory>("/api/income-categories", new { displayName = $"icat-{suffix}", description = "test" });
        var source = await PostAsync<IncomeSource>("/api/income-sources", new { displayName = $"isrc-{suffix}", description = "test" });
        return (category.IncomeCategoryID, source.IncomeSourceID);
    }

    private static object ExpenseBody(int category, int vendor, int method, decimal amount = 5m, string date = "2007-02-03") =>
        new { expenseCategoryID = category, vendorID = vendor, paymentMethodID = method, amount, date };

    [Fact]
    public async Task A_nested_object_in_an_expense_is_ignored_and_creates_nothing()
    {
        var (category, vendor, method) = await CreateLookupsAsync();
        var marker = $"nested-{Guid.NewGuid():N}";
        var vendorsBefore = (await Client.GetFromJsonAsync<List<Vendor>>("/api/vendors"))!.Count;

        var response = await Client.PostAsJsonAsync("/api/expenses", new
        {
            expenseCategoryID = category,
            vendorID = vendor,
            paymentMethodID = method,
            amount = 5m,
            date = "2007-02-03",
            vendor = new { displayName = marker, description = "x" },
        });

        response.EnsureSuccessStatusCode();
        var vendors = await Client.GetFromJsonAsync<List<Vendor>>("/api/vendors");
        Assert.Equal(vendorsBefore, vendors!.Count);
        Assert.DoesNotContain(vendors, v => v.DisplayName == marker);
    }

    [Fact]
    public async Task An_id_in_the_body_cannot_choose_the_new_rows_id()
    {
        var (category, vendor, method) = await CreateLookupsAsync();
        var response = await Client.PostAsJsonAsync("/api/expenses", new
        {
            expenseID = 2_000_000_001,
            expenseCategoryID = category,
            vendorID = vendor,
            paymentMethodID = method,
            amount = 5m,
            date = "2007-02-03",
        });
        var created = await response.Content.ReadFromJsonAsync<Expense>();
        Assert.NotEqual(2_000_000_001, created!.ExpenseID);
    }

    [Fact]
    public async Task Expense_with_unknown_lookup_ids_is_a_400_naming_each_one_on_create_and_update()
    {
        var (category, vendor, method) = await CreateLookupsAsync();
        var created = await CreateExpenseAsync(category, vendor, method, 5m, "2007-02-03");

        var create = await Client.PostAsJsonAsync("/api/expenses", ExpenseBody(2_000_000_000, 2_000_000_000, 2_000_000_000));
        Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);
        var errors = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("ExpenseCategoryID", out _));
        Assert.True(errors.TryGetProperty("VendorID", out _));
        Assert.True(errors.TryGetProperty("PaymentMethodID", out _));

        var update = await Client.PutAsJsonAsync($"/api/expenses/{created.ExpenseID}", ExpenseBody(category, 2_000_000_000, method));
        Assert.Equal(HttpStatusCode.BadRequest, update.StatusCode);
    }

    [Theory]
    [InlineData("missing date", """{"expenseCategoryID":1,"vendorID":1,"paymentMethodID":1,"amount":5}""")]
    [InlineData("missing amount", """{"expenseCategoryID":1,"vendorID":1,"paymentMethodID":1,"date":"2007-02-03"}""")]
    [InlineData("missing category", """{"vendorID":1,"paymentMethodID":1,"amount":5,"date":"2007-02-03"}""")]
    [InlineData("null amount", """{"expenseCategoryID":1,"vendorID":1,"paymentMethodID":1,"amount":null,"date":"2007-02-03"}""")]
    [InlineData("amount as text", """{"expenseCategoryID":1,"vendorID":1,"paymentMethodID":1,"amount":"5","date":"2007-02-03"}""")]
    [InlineData("zero amount", """{"expenseCategoryID":1,"vendorID":1,"paymentMethodID":1,"amount":0,"date":"2007-02-03"}""")]
    [InlineData("negative amount", """{"expenseCategoryID":1,"vendorID":1,"paymentMethodID":1,"amount":-1,"date":"2007-02-03"}""")]
    [InlineData("three decimals", """{"expenseCategoryID":1,"vendorID":1,"paymentMethodID":1,"amount":1.234,"date":"2007-02-03"}""")]
    [InlineData("amount too large", """{"expenseCategoryID":1,"vendorID":1,"paymentMethodID":1,"amount":1e18,"date":"2007-02-03"}""")]
    [InlineData("implausible date", """{"expenseCategoryID":1,"vendorID":1,"paymentMethodID":1,"amount":5,"date":"0001-01-01"}""")]
    [InlineData("long note", "LONG_NOTE")]
    public async Task Expense_bodies_that_cannot_be_stored_are_rejected_with_400(string why, string body)
    {
        if (body == "LONG_NOTE")
        {
            body = $$"""{"expenseCategoryID":1,"vendorID":1,"paymentMethodID":1,"amount":5,"date":"2007-02-03","note":"{{new string('x', 513)}}"}""";
        }
        var response = await Client.PostAsync("/api/expenses", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{why}: expected 400, got {(int)response.StatusCode}");
    }

    [Fact]
    public async Task Income_crud_roundtrip_with_a_negative_deduction_allowed_and_zero_refused()
    {
        var (category, sourceId) = await CreateIncomeLookupsAsync();
        object Body(decimal amount, string date = "2007-03-04") =>
            new { incomeCategoryID = category, incomeSourceID = sourceId, amount, date, note = "n" };

        var created = await PostAsync<Income>("/api/incomes", Body(100.25m));
        var deduction = await PostAsync<Income>("/api/incomes", Body(-30m));
        Assert.Equal(-30m, deduction.Amount);

        var listed = await Client.GetFromJsonAsync<List<Income>>("/api/incomes?fromDate=2007-03-01&toDate=2007-03-31");
        Assert.Contains(listed!, i => i.IncomeID == created.IncomeID && i.Amount == 100.25m);

        Assert.Equal(HttpStatusCode.BadRequest, (await Client.PostAsJsonAsync("/api/incomes", Body(0m))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.PostAsJsonAsync("/api/incomes", Body(1.005m))).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await Client.PostAsJsonAsync("/api/incomes", new { incomeCategoryID = 2_000_000_000, incomeSourceID = sourceId, amount = 1m, date = "2007-03-04" })).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await Client.PostAsJsonAsync("/api/incomes", new { incomeCategoryID = category, incomeSourceID = sourceId, amount = 1m })).StatusCode);

        var update = await Client.PutAsJsonAsync($"/api/incomes/{created.IncomeID}", Body(1m, "2007-03-09"));
        update.EnsureSuccessStatusCode();
        Assert.Equal(1m, (await update.Content.ReadFromJsonAsync<Income>())!.Amount);

        var delete = await Client.DeleteAsync($"/api/incomes/{created.IncomeID}");
        delete.EnsureSuccessStatusCode();
        listed = await Client.GetFromJsonAsync<List<Income>>("/api/incomes?fromDate=2007-03-01&toDate=2007-03-31");
        Assert.DoesNotContain(listed!, i => i.IncomeID == created.IncomeID);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync($"/api/incomes/{created.IncomeID}")).StatusCode);
    }

    [Fact]
    public async Task Update_of_a_missing_income_is_404_and_a_bad_body_is_400()
    {
        var (category, sourceId) = await CreateIncomeLookupsAsync();
        var missing = await Client.PutAsJsonAsync("/api/incomes/2000000000", new { incomeCategoryID = category, incomeSourceID = sourceId, amount = 1m, date = "2007-03-04" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.GetAsync("/api/incomes?fromDate=2007-03-01")).StatusCode);
    }
}
