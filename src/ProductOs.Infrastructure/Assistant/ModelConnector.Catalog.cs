using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;

namespace ProductOs.Infrastructure.Assistant;

public sealed partial class ModelConnector
{
    private const int MaxCatalogPages = 10;
    private const int MaxCatalogModels = 2500;
    private const int MaxCatalogBytes = 8 * 1024 * 1024;

    public async Task<ModelCatalog> ListModelsAsync(AssistantOptions options, CancellationToken ct)
    {
        if (options.ConnectionError is { } problem)
            throw new ModelConnectionException(problem);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(25));
        try
        {
            return await ReadCatalogAsync(options, deadline.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ModelConnectionException("The model server did not return its catalog in time.");
        }
        catch (AuthenticationFailedException)
        {
            throw new ModelConnectionException("Azure identity could not authenticate. Check its permissions or enter an Azure API key.");
        }
        catch (HttpRequestException)
        {
            throw new ModelConnectionException("Could not read the model catalog. Check the endpoint, TLS, and server availability.");
        }
        catch (JsonException)
        {
            throw new ModelConnectionException("The endpoint returned an invalid model catalog.");
        }
    }

    private async Task<ModelCatalog> ReadCatalogAsync(AssistantOptions options, CancellationToken ct)
    {
        var provider = options.Provider.Id;
        var path = provider switch
        {
            "openrouter" => "/models/user",
            "azure-openai" => "/openai/v1/models",
            _ => "/models"
        };
        var url = options.Endpoint!.AbsoluteUri.TrimEnd('/') + path;
        string? azureToken = null;
        if (provider == "azure-openai" && !options.UsesApiKey)
        {
            azureToken = (await new DefaultAzureCredential().GetTokenAsync(
                new TokenRequestContext(["https://cognitiveservices.azure.com/.default"]), ct)).Token;
        }

        var models = new Dictionary<string, DiscoveredModel>(StringComparer.Ordinal);
        var cursors = new HashSet<string>(StringComparer.Ordinal);
        string? cursor = null;
        var hasMore = false;
        for (var page = 0; page < MaxCatalogPages; page++)
        {
            var target = provider == "anthropic" ? url + "?limit=250" : url;
            if (cursor is not null)
                target += "&after_id=" + Uri.EscapeDataString(cursor);
            using var request = new HttpRequestMessage(HttpMethod.Get, target);
            ApplyProviderHeaders(request, options);
            if (azureToken is not null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", azureToken);

            using var response = await ClientFor(options).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
                throw new ModelConnectionException(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed
                    ? "This endpoint does not offer a model catalog. Check the base URL or enter the model ID manually."
                    : response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity
                        ? "The provider rejected the catalog request. Check the provider and API base URL."
                        : HttpError((int)response.StatusCode));

            await response.Content.LoadIntoBufferAsync(MaxCatalogBytes, ct);
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("data", out var data) ||
                data.ValueKind != JsonValueKind.Array)
                throw new ModelConnectionException("The endpoint returned an invalid model catalog.");

            foreach (var entry in data.EnumerateArray())
            {
                var id = SafeField(StringProperty(entry, "id"), 256);
                if (id is null || HasCredential(id, options.ApiKey, azureToken) || models.ContainsKey(id))
                    continue;
                if (models.Count == MaxCatalogModels)
                    return SortedCatalog(models, truncated: true);

                var name = SafeField(StringProperty(entry, provider == "anthropic" ? "display_name" : "name"), 256);
                models.Add(id, new DiscoveredModel(id, HasCredential(name, options.ApiKey, azureToken) ? null : name));
            }

            hasMore = provider == "anthropic" && root.TryGetProperty("has_more", out var more) &&
                more.ValueKind == JsonValueKind.True;
            if (!hasMore)
                break;
            cursor = SafeField(StringProperty(root, "last_id"), 512);
            if (cursor is null || !cursors.Add(cursor))
                throw new ModelConnectionException("The provider returned an invalid catalog page.");
        }
        return SortedCatalog(models, hasMore);
    }

    private static ModelCatalog SortedCatalog(Dictionary<string, DiscoveredModel> models, bool truncated) =>
        new(models.Values.OrderBy(model => model.Id, StringComparer.OrdinalIgnoreCase).ToArray(), truncated);

    private static string? SafeField(string? value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= maxLength && !value.Any(char.IsControl)
            ? value.Trim()
            : null;

    private static bool HasCredential(string? value, string? apiKey, string? token) => value is not null &&
        (ContainsCredential(value, apiKey) || ContainsCredential(value, token));

    private static bool ContainsCredential(string value, string? credential) =>
        !string.IsNullOrEmpty(credential) &&
        (credential.Length < 8 ? value == credential : value.Contains(credential, StringComparison.Ordinal));
}

public sealed record DiscoveredModel(string Id, string? Name);
public sealed record ModelCatalog(IReadOnlyList<DiscoveredModel> Models, bool Truncated);
