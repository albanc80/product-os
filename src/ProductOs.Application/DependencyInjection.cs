using Microsoft.Extensions.DependencyInjection;
using ProductOs.Application.Assistant;
using ProductOs.Application.Gaps;
using ProductOs.Application.Registers;
using ProductOs.Application.Search;

namespace ProductOs.Application;

/// <summary>Registers the Application (Processor) layer services.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<RegisterCatalog>();
        services.AddScoped<IRegisterProcessor, RegisterProcessor>();
        services.AddScoped<IGapScanner, GapScanner>();
        services.AddScoped<ISearchService, SearchService>();

        // Agentic layer (§5): rule-based linter + grounding retrieval run offline; the assistant
        // implementation itself is registered in Infrastructure (it needs the AI SDK + config).
        services.AddScoped<IConsistencyLinter, ConsistencyLinter>();
        services.AddScoped<IGroundingService, GroundingService>();
        return services;
    }
}
