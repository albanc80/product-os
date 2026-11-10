using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace ProductOs.Infrastructure.Assistant;

public sealed class AssistantOptions
{
    private static readonly string[] ConnectionKeys = ["Provider", "Endpoint", "Deployment", "ApiKey"];

    public required AssistantProvider Provider { get; init; }
    public Uri? Endpoint { get; init; }
    public string? Deployment { get; init; }
    public string? ApiKey { get; init; }
    public float Temperature { get; init; } = 0.2f;
    public int MaxOutputTokens { get; init; } = 800;
    public bool ManagedExternally { get; init; }
    public bool UsesApiKey => !string.IsNullOrWhiteSpace(ApiKey);

    public string? ConnectionError =>
        Provider.Id == "none" ? "Choose a model provider in Settings." :
        Endpoint is null ? EndpointError(Provider.Id) :
        Provider.KeyMode == "required" && !UsesApiKey ? "This provider requires an API key." :
        null;

    public string? ValidationError => ConnectionError ??
        (string.IsNullOrWhiteSpace(Deployment) ? "Enter the provider's exact model or deployment ID." : null);

    public bool IsConfigured => ValidationError is null;

    public static AssistantOptions FromConfiguration(
        IConfiguration configuration, IReadOnlyDictionary<string, string>? saved = null, bool docker = false)
    {
        var external = ConnectionKeys.Any(key =>
            Environment.GetEnvironmentVariable($"Assistant__{key}") is not null ||
            !string.IsNullOrWhiteSpace(configuration[$"Assistant:{key}"]));

        string? Read(string key)
        {
            if (Environment.GetEnvironmentVariable($"Assistant__{key}") is { } environmentValue)
                return environmentValue;
            if ((!external || !ConnectionKeys.Contains(key)) &&
                saved?.TryGetValue($"Assistant__{key}", out var value) == true)
                return value;
            return configuration[$"Assistant:{key}"];
        }

        var id = Read("Provider");
        var endpoint = Read("Endpoint");
        var deployment = Read("Deployment");
        var key = Read("ApiKey");
        var legacy = saved?.ContainsKey("Assistant__Provider") != true || external;
        if (legacy && (string.IsNullOrWhiteSpace(id) || id.Equals("azure-openai", StringComparison.OrdinalIgnoreCase)))
        {
            endpoint = FirstNonEmpty(endpoint, Environment.GetEnvironmentVariable("PROJECT_ENDPOINT"),
                Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT"),
                Environment.GetEnvironmentVariable("AZURE_AI_FOUNDRY_ENDPOINT"));
            deployment = FirstNonEmpty(deployment, Environment.GetEnvironmentVariable("MODEL_DEPLOYMENT_NAME"),
                Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT"));
            key = FirstNonEmpty(key, Environment.GetEnvironmentVariable("AZURE_API_KEY"),
                Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY"));
            if (string.IsNullOrWhiteSpace(id) && (endpoint is not null || deployment is not null))
                id = "azure-openai";
            if (endpoint is not null && deployment is not null &&
                saved?.Keys.Any(k => k.StartsWith("Assistant__", StringComparison.Ordinal)) != true)
                external = true;
        }

        var provider = AssistantProviders.Find(id) ?? AssistantProviders.All[0];
        return new AssistantOptions
        {
            Provider = provider,
            Endpoint = AssistantProviders.NormalizeEndpoint(provider, endpoint, docker),
            Deployment = FirstNonEmpty(deployment),
            ApiKey = provider.Id == "none" ? null : FirstNonEmpty(key),
            ManagedExternally = external,
            Temperature = float.TryParse(Read("Temperature"), CultureInfo.InvariantCulture, out var temperature) &&
                float.IsFinite(temperature) ? Math.Clamp(temperature, 0f, 1f) : 0.2f,
            MaxOutputTokens = int.TryParse(Read("MaxOutputTokens"), CultureInfo.InvariantCulture, out var tokens)
                ? Math.Clamp(tokens, 128, 4000) : 800
        };
    }

    private static string EndpointError(string id) => id switch
    {
        "ollama" or "lm-studio" => "Use a loopback or host.docker.internal URL ending in /v1.",
        "azure-openai" => "Enter an HTTPS Azure OpenAI or AI Foundry resource URL.",
        _ => "Enter a public HTTPS API base URL without credentials, query parameters, or fragments."
    };

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
}
