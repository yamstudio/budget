using System.Text.Json;
using System.Text.Json.Nodes;

namespace YamStudio.Belfast.WebApi.Tests;

/// <summary>
/// The OpenAPI document the API serves must equal the committed src/WebApi/openapi.json, which the UI client is
/// generated from. After an intentional API change run with UPDATE_OPENAPI=1 to rewrite the file, and commit it.
/// </summary>
public class OpenApiSpecTests(ApiFixture api) : ApiTestBase(api)
{
    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    [Fact]
    public async Task ServedSpecMatchesCommittedFile()
    {
        var served = JsonNode.Parse(await Client.GetStringAsync("/openapi/v1.json"))!;
        var path = Path.Combine(RepoRoot(), "src", "WebApi", "openapi.json");

        if (Environment.GetEnvironmentVariable("UPDATE_OPENAPI") == "1")
        {
            await File.WriteAllTextAsync(path, served.ToJsonString(Pretty) + "\n");
            return;
        }

        Assert.True(File.Exists(path), $"{path} is missing. Run the API tests with UPDATE_OPENAPI=1 to create it.");
        var committed = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        Assert.True(
            JsonNode.DeepEquals(served, committed),
            "The API's OpenAPI document differs from src/WebApi/openapi.json. If the API change is intended, "
                + "run the API tests with UPDATE_OPENAPI=1 and commit the updated file."
        );
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Belfast.slnx")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("Belfast.slnx not found above the test output folder.");
    }
}
