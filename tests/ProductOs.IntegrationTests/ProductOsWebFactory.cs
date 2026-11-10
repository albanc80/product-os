using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProductOs.Infrastructure.Persistence;

namespace ProductOs.IntegrationTests;

/// <summary>
/// Boots the real API in-process against a Sqlite database so the full request pipeline
/// (routing, auth, model binding, validation, the audit interceptor, EF Core) is exercised.
///
/// The harness relies on two production behaviours: (1) the base <c>appsettings.json</c> ships
/// an empty connection string, and (2) <c>AddInfrastructure</c> skips Npgsql wiring when that
/// string is empty. Running under the <c>Testing</c> environment therefore loads only the base
/// settings — so the Program's migrate/seed startup blocks stay dormant and no Npgsql
/// <see cref="ProductOsDbContext"/> is registered — leaving us free to register a Sqlite one here.
/// </summary>
public sealed class ProductOsWebFactory : WebApplicationFactory<Program>
{
    // A single kept-open in-memory connection: the schema and data live for the factory lifetime
    // and are shared across every request scope.
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly string _settingsDirectory = Directory.CreateTempSubdirectory("product-os-tests-").FullName;

    public ProductOsWebFactory()
    {
        // Touching Services builds the host (invoking ConfigureWebHost), then we create the schema.
        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ProductOsDbContext>().Database.EnsureCreated();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();
        builder.UseEnvironment("Testing");
        // Dev header-auth is opt-in outside Development (§2 auth model). The harness exercises the
        // RBAC policies through that scheme, so enable it explicitly — mirroring docker-compose's
        // Auth__EnableDevScheme=true for local runs.
        builder.UseSetting("Auth:EnableDevScheme", "true");
        builder.UseSetting("LocalSettings:Directory", _settingsDirectory);
        builder.ConfigureServices(services =>
        {
            services.AddDbContext<ProductOsDbContext>((sp, options) =>
                options.UseSqlite(_connection)
                       .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));
        });
    }

    /// <summary>
    /// A client that explicitly supplies the local identity and roles.
    /// </summary>
    public HttpClient CreateClientAs(params string[] roles) =>
        CreateClientWithIdentity("dev@productos.local", roles);

    public HttpClient CreateClientWithIdentity(string user, params string[] roles)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Dev-User", user);
        client.DefaultRequestHeaders.Add("X-Dev-Roles", roles.Length > 0 ? string.Join(",", roles) : "Admin");
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
            if (Directory.Exists(_settingsDirectory))
            {
                File.Delete(Path.Combine(_settingsDirectory, ".env"));
                Directory.Delete(_settingsDirectory);
            }
        }
    }
}
