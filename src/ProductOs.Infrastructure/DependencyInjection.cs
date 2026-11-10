using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ProductOs.Application.Abstractions;
using ProductOs.Application.Assistant;
using ProductOs.Application.Import;
using ProductOs.Application.Workspaces;
using ProductOs.Infrastructure.Assistant;
using ProductOs.Infrastructure.Import;
using ProductOs.Infrastructure.Persistence;
using ProductOs.Infrastructure.Repositories;
using ProductOs.Infrastructure.Workspaces;

namespace ProductOs.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers persistence + repositories. The connection string is read from
    /// <c>ConnectionStrings:ProductOs</c>; when absent the caller (Api/tests) is expected to
    /// configure the context itself (e.g. Sqlite in tests), so we skip Npgsql wiring here.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("ProductOs");

        services.AddScoped<AuditInterceptor>();
        services.AddScoped<IWorkspaceContext, WorkspaceContext>();

        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddDbContext<ProductOsDbContext>((sp, options) =>
                options.UseNpgsql(connectionString)
                       .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));
        }

        services.AddScoped<IRegisterRepository, RegisterRepository>();
        services.AddScoped<IProductOsStore, ProductOsStore>();
        services.AddScoped<IWorkbookImporter, WorkbookImporter>();
        services.AddScoped<IWorkspaceService, WorkspaceService>();
        services.AddHostedService<WorkspaceRetentionService>();

        services.AddSingleton<ModelConnector>();
        services.AddScoped<IProductOsAssistant, GroundedAssistant>();

        return services;
    }
}
