using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ProductOs.Infrastructure.Persistence;

/// <summary>
/// Enables <c>dotnet ef migrations</c> without spinning up the API host. The connection string
/// here is only used to build the model/provider for design-time tooling — it is never opened
/// during migration scaffolding — so a static local value is fine and intentional.
/// </summary>
public sealed class ProductOsDbContextFactory : IDesignTimeDbContextFactory<ProductOsDbContext>
{
    public ProductOsDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("PRODUCTOS_DB")
            ?? "Host=localhost;Port=5432;Database=productos;Username=productos;Password=productos";

        var options = new DbContextOptionsBuilder<ProductOsDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new ProductOsDbContext(options, new WorkspaceContext());
    }
}
