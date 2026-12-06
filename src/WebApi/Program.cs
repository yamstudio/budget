using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.OpenApi;
using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Http;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Numbers are always JSON numbers (the default also accepts strings, which would widen every number type in the spec).
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
// No servers entry: the host differs per environment and the generated client uses relative URLs.
// Pinned to 3.1: .NET 11 defaults to 3.2, which the client generator (oazapfts) cannot parse yet.
builder.Services.AddOpenApi(options =>
{
    options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Servers = [];
        // Named after the product, not after the assembly.
        document.Info.Title = "Budget | v1";
        return Task.CompletedTask;
    });
});
var connectionString = builder.Configuration.GetConnectionString("BudgetDbConnection");
var isLocalDatabase = LocalDatabaseGuard.EnsureSafe(connectionString);
// Retry transient database errors (a restart of the server, a dropped connection). Safe here because no code opens its own
// transaction: every write is a single SaveChanges, which EF runs as one atomic unit and can repeat. If a manual transaction is ever added,
// wrap it in db.Database.CreateExecutionStrategy().ExecuteAsync(...).
builder.Services.AddDbContext<BudgetDbContext>(options => options.UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure()));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();
// One shape for every error: RFC 9457 problem details, with no exception text outside Development.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ForeignKeyViolationHandler>();
builder.Services.AddControllers().AddJsonOptions(options => options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict);

var app = builder.Build();

if (app.Environment.IsDevelopment() && isLocalDatabase)
{
    using var scope = app.Services.CreateScope();
    DevSeeder.MigrateAndSeed(scope.ServiceProvider.GetRequiredService<BudgetDbContext>());
}

// Configure the HTTP request pipeline.
// The first two come before everything else so that errors from any later step are caught and still carry the headers.
app.UseSecurityHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsProduction())
{
    app.UseHsts();
}
else
{
    // The spec is for the generated client and tests; the production site has no reason to publish it.
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapControllers();

if (!app.Environment.IsProduction())
{
    app.MapFallbackToFile("/index.html");
    app.UseDefaultFiles();
    app.UseStaticFiles();
}
else
{
    var fileProvider = new PhysicalFileProvider(Path.Combine(Directory.GetCurrentDirectory(), "static"));
    app.MapFallbackToFile("/index.html", new StaticFileOptions { FileProvider = fileProvider });
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = fileProvider });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = fileProvider });
}

app.Run();

// Exposes the entry point to the integration test project (WebApplicationFactory<Program>).
public partial class Program;
