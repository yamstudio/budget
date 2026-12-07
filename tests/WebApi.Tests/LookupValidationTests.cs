using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>What the five lookup endpoints (vendors, payment methods, categories, income source) accept, and the CRUD basics for each.</summary>
public class LookupValidationTests(ApiFixture api) : ApiTestBase(api)
{
    public static TheoryData<string, string> Lookups => new()
    {
        { "/api/vendors", "vendorID" },
        { "/api/payment-methods", "paymentMethodID" },
        { "/api/expense-categories", "expenseCategoryID" },
        { "/api/income-categories", "incomeCategoryID" },
        { "/api/income-sources", "incomeSourceID" },
    };

    private static string Name() => $"lv-{Guid.NewGuid().ToString("N")[..8]}";

    private async Task<HttpResponseMessage> PostRawAsync(string url, string json) =>
        await Client.PostAsync(url, new StringContent(json, Encoding.UTF8, "application/json"));

    [Theory]
    [MemberData(nameof(Lookups))]
    public async Task Create_list_update_and_delete_roundtrip(string url, string idProperty)
    {
        var name = Name();
        var created = await PostAsync<JsonElement>(url, new { displayName = name, description = "d" });
        var id = created.GetProperty(idProperty).GetInt32();
        Assert.True(id > 0);

        var listed = await Client.GetFromJsonAsync<List<JsonElement>>(url);
        Assert.Contains(listed!, row => row.GetProperty(idProperty).GetInt32() == id && row.GetProperty("displayName").GetString() == name);

        var renamed = Name();
        var update = await Client.PutAsJsonAsync($"{url}/{id}", new { displayName = renamed, description = "d2" });
        update.EnsureSuccessStatusCode();
        Assert.Equal(renamed, (await update.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("displayName").GetString());

        Assert.Equal(HttpStatusCode.OK, (await Client.DeleteAsync($"{url}/{id}")).StatusCode);
        listed = await Client.GetFromJsonAsync<List<JsonElement>>(url);
        Assert.DoesNotContain(listed!, row => row.GetProperty(idProperty).GetInt32() == id);
    }

    [Theory]
    [MemberData(nameof(Lookups))]
    public async Task The_name_is_trimmed_when_stored(string url, string idProperty)
    {
        var name = Name();
        var created = await PostAsync<JsonElement>(url, new { displayName = $"  {name}  ", description = "d" });
        Assert.Equal(name, created.GetProperty("displayName").GetString());
        Assert.True(created.GetProperty(idProperty).GetInt32() > 0);
    }

    private static readonly (string Why, string Body)[] BadBodies =
    [
        ("no body", ""),
        ("empty object", "{}"),
        ("missing name", """{"description":"d"}"""),
        ("missing description", """{"displayName":"n"}"""),
        ("null name", """{"displayName":null,"description":"d"}"""),
        ("blank name", """{"displayName":"","description":"d"}"""),
        ("whitespace name", """{"displayName":"   ","description":"d"}"""),
        ("name too long", $$"""{"displayName":"{{new string('x', 65)}}","description":"d"}"""),
        ("description too long", $$"""{"displayName":"n","description":"{{new string('x', 257)}}"}"""),
        ("name is a number", """{"displayName":5,"description":"d"}"""),
        ("not json", "not json"),
    ];

    /// <summary>Every lookup endpoint crossed with every bad body, so each pair is its own test.</summary>
    public static TheoryData<string, string, string, string> LookupsWithBadBodies()
    {
        var data = new TheoryData<string, string, string, string>();
        foreach (var (url, idProperty) in new[]
        {
            ("/api/vendors", "vendorID"),
            ("/api/payment-methods", "paymentMethodID"),
            ("/api/expense-categories", "expenseCategoryID"),
            ("/api/income-categories", "incomeCategoryID"),
            ("/api/income-sources", "incomeSourceID"),
        })
        {
            foreach (var (why, body) in BadBodies)
            {
                data.Add(url, idProperty, why, body);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(LookupsWithBadBodies))]
    public async Task A_body_that_cannot_be_stored_is_refused_on_create_and_on_update(string url, string idProperty, string why, string body)
    {
        var existing = (await PostAsync<JsonElement>(url, new { displayName = Name(), description = "d" })).GetProperty(idProperty).GetInt32();

        var create = await PostRawAsync(url, body);
        Assert.True(create.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnsupportedMediaType, $"create, {why}: got {(int)create.StatusCode}");
        var update = await Client.PutAsync($"{url}/{existing}", new StringContent(body, Encoding.UTF8, "application/json"));
        Assert.True(update.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnsupportedMediaType, $"update, {why}: got {(int)update.StatusCode}");

        // It did not change the stored row.
        var listed = await Client.GetFromJsonAsync<List<JsonElement>>(url);
        Assert.Contains(listed!, row => row.GetProperty(idProperty).GetInt32() == existing && row.GetProperty("description").GetString() == "d");
    }

    [Theory]
    [MemberData(nameof(Lookups))]
    public async Task An_id_or_extra_properties_in_the_body_are_ignored(string url, string idProperty)
    {
        var response = await Client.PostAsJsonAsync(url, new Dictionary<string, object>
        {
            [idProperty] = 2_000_000_002,
            ["displayName"] = Name(),
            ["description"] = "d",
            ["notAField"] = "x",
        });
        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(2_000_000_002, created.GetProperty(idProperty).GetInt32());
    }

    [Theory]
    [MemberData(nameof(Lookups))]
    public async Task Update_and_delete_of_a_missing_row_are_404(string url, string idProperty)
    {
        _ = idProperty;
        Assert.Equal(HttpStatusCode.NotFound, (await Client.PutAsJsonAsync($"{url}/2000000000", new { displayName = "n", description = "d" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync($"{url}/2000000000")).StatusCode);
    }

    [Fact]
    public async Task An_expense_category_keeps_its_necessity_and_refuses_an_unknown_one()
    {
        var created = await PostAsync<JsonElement>("/api/expense-categories", new { displayName = Name(), description = "d", necessity = "Essential" });
        Assert.Equal("Essential", created.GetProperty("necessity").GetString());
        var id = created.GetProperty("expenseCategoryID").GetInt32();

        var changed = await Client.PutAsJsonAsync($"/api/expense-categories/{id}", new { displayName = Name(), description = "d", necessity = "Discretionary" });
        Assert.Equal("Discretionary", (await changed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("necessity").GetString());

        var bad = await Client.PutAsJsonAsync($"/api/expense-categories/{id}", new { displayName = Name(), description = "d", necessity = "Maybe" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task A_vendor_refuses_a_lone_or_out_of_range_coordinate_and_an_unknown_kind()
    {
        static string Body(string extra) => $$"""{"displayName":"{{Name()}}","description":"d",{{extra}}}""";

        Assert.Equal(HttpStatusCode.BadRequest, (await PostRawAsync("/api/vendors", Body("\"latitude\":1.5"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostRawAsync("/api/vendors", Body("\"longitude\":1.5"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostRawAsync("/api/vendors", Body("\"latitude\":91,\"longitude\":0"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostRawAsync("/api/vendors", Body("\"latitude\":0,\"longitude\":-181"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostRawAsync("/api/vendors", Body("\"kind\":\"Imaginary\""))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostRawAsync("/api/vendors", Body($"\"city\":\"{new string('x', 65)}\""))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostRawAsync("/api/vendors", Body("\"latitude\":90,\"longitude\":-180"))).StatusCode);
    }
}
