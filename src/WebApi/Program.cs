using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.OpenApi;

using YamStudio.Belfast.WebApi.Auth;
using YamStudio.Belfast.WebApi.Data;
using YamStudio.Belfast.WebApi.Hosting;
using YamStudio.Belfast.WebApi.Http;

var builder = WebApplication.CreateBuilder(args);
builder.AddUnionHosting();
builder.AddSignIn();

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
var connectionString = DatabaseConnection.Resolve(builder.Configuration);
LocalDatabaseGuard.EnsureLocal(connectionString);
// Retry transient database errors (a restart of the server, a dropped connection). Safe here because no code opens its own
// transaction: every write is a single SaveChanges, which EF runs as one atomic unit and can repeat. If a manual transaction is ever added,
// wrap it in db.Database.CreateExecutionStrategy().ExecuteAsync(...).
builder.Services.AddDbContext<BudgetDbContext>(options => options.UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure()));
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddScoped<YamStudio.Belfast.WebApi.Import.ImportService>();
builder.Services.AddDatabaseDeveloperPageExceptionFilter();
// One shape for every error: RFC 9457 problem details, with no exception text outside Development.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ForeignKeyViolationHandler>();
builder.Services.AddControllers().AddJsonOptions(options => options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict);

var app = builder.Build();

// Building the EF model takes seconds on a small CPU; do it at start so the first health probe does not pay for it.
app.Lifetime.ApplicationStarted.Register(() =>
{
    using var scope = app.Services.CreateScope();
    _ = scope.ServiceProvider.GetRequiredService<BudgetDbContext>().Model;
});

if (DevSeeder.ShouldRun(app.Environment.IsDevelopment(), app.Configuration.IsBehindUnion()))
{
    using var scope = app.Services.CreateScope();
    DevSeeder.MigrateAndSeed(scope.ServiceProvider.GetRequiredService<BudgetDbContext>());
}

// Configure the HTTP request pipeline.
if (app.Configuration.IsBehindUnion())
{
    // First, so that everything after it sees the request as the browser sent it. TLS ends at the edge: no HTTPS redirect here.
    app.UseForwardedHeaders();
}
// These come before everything else so that errors from any later step are caught and still carry the headers.
app.UseSecurityHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRequestLimits();
if (app.Environment.IsProduction())
{
    app.UseHsts();
}
// Everything mapped or added below needs the owner's session, except what SignIn names.
app.UseSignIn();
if (!app.Environment.IsProduction())
{
    // The spec is for the generated client and tests; the production site has no reason to publish it.
    app.MapOpenApi();
}

app.MapHealth();
app.MapControllers();
app.UseStaticUi();

app.Run();

// Exposes the entry point to the integration test project (WebApplicationFactory<Program>).
public partial class Program;
