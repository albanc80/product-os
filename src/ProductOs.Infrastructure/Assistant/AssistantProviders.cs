using System.Net;

namespace ProductOs.Infrastructure.Assistant;

public sealed record AssistantProvider(
    string Id, string Label, string? DefaultEndpoint, bool EditableEndpoint, string KeyMode,
    bool SupportsTemperature = true);

public static class AssistantProviders
{
    public static IReadOnlyList<AssistantProvider> All { get; } =
    [
        new("none", "Disabled", null, false, "none", false),
        new("ollama", "Ollama", "http://localhost:11434/v1", true, "optional"),
        new("lm-studio", "LM Studio", "http://localhost:1234/v1", true, "optional"),
        new("openai", "OpenAI", "https://api.openai.com/v1", false, "required", false),
        new("openrouter", "OpenRouter", "https://openrouter.ai/api/v1", false, "required"),
        new("deepseek", "DeepSeek", "https://api.deepseek.com", false, "required"),
        new("anthropic", "Anthropic", "https://api.anthropic.com/v1", false, "required", false),
        new("azure-openai", "Azure OpenAI / AI Foundry", null, true, "azure"),
        new("compatible", "Custom OpenAI-compatible", null, true, "optional"),
    ];

    public static AssistantProvider? Find(string? id) =>
        All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    public static string? DefaultEndpoint(AssistantProvider provider, bool docker) =>
        docker && provider.Id is "ollama" or "lm-studio"
            ? provider.DefaultEndpoint?.Replace("localhost", "host.docker.internal", StringComparison.Ordinal)
            : provider.DefaultEndpoint;

    public static Uri? NormalizeEndpoint(AssistantProvider provider, string? input, bool docker)
    {
        var raw = provider.EditableEndpoint && !string.IsNullOrWhiteSpace(input)
            ? input.Trim()
            : DefaultEndpoint(provider, docker);
        if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri) ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            return null;

        if (provider.Id is "ollama" or "lm-studio")
        {
            if (!IsLocalHost(uri) || uri.AbsolutePath.TrimEnd('/') is not ("" or "/v1"))
                return null;
            return new Uri(uri.GetLeftPart(UriPartial.Authority) + "/v1");
        }

        if (uri.Scheme != Uri.UriSchemeHttps)
            return null;

        if (provider.Id == "azure-openai")
        {
            string[] azureDomains = [".openai.azure.com", ".services.ai.azure.com", ".cognitiveservices.azure.com",
                ".openai.azure.us", ".cognitiveservices.azure.us", ".openai.azure.cn", ".cognitiveservices.azure.cn"];
            if (!azureDomains.Any(suffix => uri.IdnHost.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)))
                return null;
            return new Uri(uri.GetLeftPart(UriPartial.Authority));
        }

        if (provider.Id == "compatible" && (IsLocalHost(uri) || uri.HostNameType != UriHostNameType.Dns))
            return null;

        return new Uri(uri.AbsoluteUri.TrimEnd('/'));
    }

    private static bool IsLocalHost(Uri uri) =>
        uri.IdnHost.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
        uri.IdnHost.Equals("host.docker.internal", StringComparison.OrdinalIgnoreCase) ||
        (IPAddress.TryParse(uri.IdnHost, out var ip) && IPAddress.IsLoopback(ip));
}
