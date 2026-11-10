using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using ProductOs.Api.Auth;
using ProductOs.Api.Configuration;
using ProductOs.Api.Infrastructure;
using ProductOs.Application;
using ProductOs.Application.Abstractions;
using ProductOs.Application.Import;
using ProductOs.Infrastructure;
using ProductOs.Infrastructure.Assistant;
using ProductOs.Infrastructure.Persistence;
using ProductOs.Domain.Entities;

var builder = WebApplication.CreateBuilder(args);

// Model connection settings are read per request from the local store. Other local .env values
// retain their startup behavior and cannot override explicit environment values.
if (AuthenticationSetup.IsLocalEnvironment(builder.Environment))
    DotEnv.Load(AssistantConfigStore.ResolvePath(builder.Environment, builder.Configuration));
builder.Configuration.AddEnvironmentVariables();

const string SpaCorsPolicy = "spa";

// ---- Application + Infrastructure layers ----
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// ---- Current-user + auth ----
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

// ---- Local assistant .env store (Settings -> Assistant connection, Admin-only) ----
builder.Services.AddSingleton<AssistantConfigStore>();
builder.Services.AddScoped<AssistantOptions>(sp => sp.GetRequiredService<AssistantConfigStore>().Resolve());

// ---- Authentication (config-driven; Dev header-auth is gated, Entra/Okta activate via config) ----
builder.Services.AddProductOsAuthentication(builder.Configuration, builder.Environment, out var authSchemes);

var schemeList = authSchemes.ToArray();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthConstants.Policies.Read, p => p
        .AddAuthenticationSchemes(schemeList).RequireAuthenticatedUser())
    .AddPolicy(AuthConstants.Policies.Write, p => p
        .AddAuthenticationSchemes(schemeList).RequireRole(
            AuthConstants.Roles.Contributor, AuthConstants.Roles.Editor, AuthConstants.Roles.Admin))
    .AddPolicy(AuthConstants.Policies.Delete, p => p
        .AddAuthenticationSchemes(schemeList).RequireRole(
            AuthConstants.Roles.Editor, AuthConstants.Roles.Admin))
    .AddPolicy(AuthConstants.Policies.Admin, p => p
        .AddAuthenticationSchemes(schemeList).RequireRole(AuthConstants.Roles.Admin));

// ---- MVC + JSON (camelCase, string enums to match the SPA contract) ----
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

// ---- Problem details + global exception mapping ----
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// ---- Swagger ----
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ---- CORS for the Angular dev server ----
var corsOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
    ?? ["http://localhost:4200"];
builder.Services.AddCors(o => o.AddPolicy(SpaCorsPolicy, p =>
    p.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod()));

// ---- Health checks ----
var healthChecks = builder.Services.AddHealthChecks();
if (!string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("ProductOs")))
    healthChecks.AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

// ---- OpenTelemetry (§10) ----
// Instrumentation is always on; the OTLP exporter is added only when an endpoint is
// configured (OTEL_EXPORTER_OTLP_ENDPOINT), so a bare `dotnet run` without a collector
// stays quiet while docker-compose wires telemetry to the collector.
var otlpEndpoint = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
var exportOtlp = !string.IsNullOrWhiteSpace(otlpEndpoint);
builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r.AddService("productos-api"))
    .WithTracing(t =>
    {
        t.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation();
        if (exportOtlp) t.AddOtlpExporter();
    })
    .WithMetrics(m =>
    {
        m.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation().AddRuntimeInstrumentation();
        if (exportOtlp) m.AddOtlpExporter();
    });

var app = builder.Build();

// ---- Optional auto-migrate (Development convenience) ----
if (app.Configuration.GetValue("Database:AutoMigrate", false)
    && !string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("ProductOs")))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<ProductOsDbContext>().Database.MigrateAsync();
}

// ---- Optional first-run seed from the bundled workbook (§4 ingestion). ----
// Idempotent: the importer upserts by natural key, so a re-run updates rather than duplicates.
// Guarded by an empty-DB check to keep normal restarts quiet.
if (app.Configuration.GetValue("Database:Seed", false)
    && !string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("ProductOs")))
{
    using var scope = app.Services.CreateScope();
    var sp = scope.ServiceProvider;
    var seedPath = app.Configuration.GetValue<string>("Database:SeedWorkbookPath");
    var resolved = string.IsNullOrWhiteSpace(seedPath) ? null
        : Path.IsPathRooted(seedPath) ? seedPath
        : Path.Combine(app.Environment.ContentRootPath, seedPath);

    if (resolved is null || !File.Exists(resolved))
    {
        app.Logger.LogWarning("Database:Seed=true but the seed workbook was not found at '{Path}'.", resolved ?? "(unset)");
    }
    else
    {
        var db = sp.GetRequiredService<ProductOsDbContext>();
        if (await db.Components.AnyAsync())
        {
            app.Logger.LogInformation("Seed skipped: database already contains components.");
        }
        else
        {
            // Everything seeded from the bundled workbook lands in a default workspace so the
            // existing product data is never orphaned once multi-workspace scoping is active.
            var defaultWorkspace = await db.Workspaces.FirstOrDefaultAsync(w => w.Key == "DEMO")
                ?? await CreateDefaultWorkspaceAsync(db);
            sp.GetRequiredService<IWorkspaceContext>().ActiveWorkspaceId = defaultWorkspace.Id;

            await using var fs = File.OpenRead(resolved);
            var report = await sp.GetRequiredService<IWorkbookImporter>().ImportAsync(fs);
            app.Logger.LogInformation(
                "Seed import into workspace '{Workspace}': {Ins} inserted, {Upd} updated across {N} registers ({People} people, {Owners} unresolved owners).",
                defaultWorkspace.Name, report.TotalInserted, report.TotalUpdated, report.Registers.Count, report.PeopleCreated, report.UnresolvedOwners.Count);
        }
    }
}

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors(SpaCorsPolicy);
app.UseAuthentication();
app.UseAuthorization();

// An omitted workspace header selects the portfolio view. An invalid selection fails explicitly.
app.Use(async (ctx, next) =>
{
    if (ctx.User.Identity?.IsAuthenticated == true &&
        ctx.Request.Headers.TryGetValue("X-Workspace-Id", out var raw))
    {
        if (!Guid.TryParse(raw, out var workspaceId) || workspaceId == Guid.Empty)
        {
            ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        var db = ctx.RequestServices.GetRequiredService<ProductOsDbContext>();
        if (!await db.Workspaces.AnyAsync(w => w.Id == workspaceId, ctx.RequestAborted))
        {
            ctx.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        ctx.RequestServices.GetRequiredService<IWorkspaceContext>().ActiveWorkspaceId = workspaceId;
    }
    await next();
});

app.MapControllers();

// Liveness: process is up. Readiness: dependencies (DB) are reachable.
app.MapHealthChecks("/alive", new() { Predicate = _ => false });
app.MapHealthChecks("/health", new() { Predicate = check => check.Tags.Contains("ready") });

app.Run();

// Creates the default workspace that bundled seed data is imported into (§ multi-workspace, req #4).
static async Task<Workspace> CreateDefaultWorkspaceAsync(ProductOsDbContext db)
{
    var workspace = new Workspace
    {
        Id = Guid.NewGuid(),
        Name = "Example Project",
        Key = "DEMO",
        Description = "Sample workspace for the synthetic project workbook.",
        Status = WorkspaceStatus.Active,
        OwnerName = "system"
    };
    db.Workspaces.Add(workspace);
    await db.SaveChangesAsync();
    return workspace;
}

/// <summary>Exposed so integration tests can drive the API via WebApplicationFactory.</summary>
public partial class Program;
