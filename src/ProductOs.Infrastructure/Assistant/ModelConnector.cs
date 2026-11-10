using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Azure.AI.OpenAI;
using Azure.Identity;
using OpenAI.Chat;

namespace ProductOs.Infrastructure.Assistant;

/// <summary>Single text completion, with bounded responses and no tools or automatic failover.</summary>
public sealed partial class ModelConnector : IDisposable
{
    private readonly HttpClient _http;
    private readonly HttpClient _publicHttp;

    public ModelConnector() : this(
        new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseProxy = false, UseCookies = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        },
        new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseProxy = false, UseCookies = false, ConnectCallback = PublicModelNetwork.ConnectAsync,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        })
    {
    }

    internal ModelConnector(HttpMessageHandler transport, HttpMessageHandler publicTransport)
    {
        _http = new HttpClient(transport) { MaxResponseContentBufferSize = 1024 * 1024 };
        _publicHttp = new HttpClient(publicTransport) { MaxResponseContentBufferSize = 1024 * 1024 };
    }

    public async Task<string> CompleteAsync(
        AssistantOptions options, string system, string message, float temperature, int maxTokens, CancellationToken ct)
    {
        if (options.ValidationError is { } problem)
            throw new ModelConnectionException(problem);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(90));
        try
        {
            var answer = options.Provider.Id == "azure-openai"
                ? await CompleteAzureAsync(options, system, message, temperature, maxTokens, deadline.Token)
                : await CompleteHttpAsync(options, system, message, temperature, maxTokens, deadline.Token);
            return !string.IsNullOrWhiteSpace(answer)
                ? answer.Trim()
                : throw new ModelConnectionException("The model returned no visible text. Check the model and response length.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ModelConnectionException("The model did not reply in time. Check the server or try a smaller model.");
        }
        catch (ClientResultException ex)
        {
            throw new ModelConnectionException(HttpError(ex.Status));
        }
        catch (HttpRequestException)
        {
            throw new ModelConnectionException("Could not connect to the model endpoint. Check its address, TLS, and server availability.");
        }
        catch (JsonException)
        {
            throw new ModelConnectionException("The endpoint returned an invalid response for the selected provider.");
        }
    }

    private async Task<string?> CompleteHttpAsync(
        AssistantOptions options, string system, string message, float temperature, int maxTokens, CancellationToken ct)
    {
        var anthropic = options.Provider.Id == "anthropic";
        var path = anthropic ? "/messages" : "/chat/completions";
        using var request = new HttpRequestMessage(HttpMethod.Post, options.Endpoint!.AbsoluteUri.TrimEnd('/') + path);
        var messages = new List<object>();
        if (!anthropic)
            messages.Add(new { role = "system", content = system });
        messages.Add(new { role = "user", content = message });

        var body = new Dictionary<string, object>
        {
            ["model"] = options.Deployment!, ["messages"] = messages,
            [options.Provider.Id == "openai" ? "max_completion_tokens" : "max_tokens"] = maxTokens,
            ["stream"] = false,
        };
        if (options.Provider.SupportsTemperature)
            body["temperature"] = temperature;
        if (anthropic)
            body["system"] = system;

        ApplyProviderHeaders(request, options);
        request.Content = JsonContent.Create(body);
        using var response = await ClientFor(options).SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new ModelConnectionException(HttpError((int)response.StatusCode));

        await using var content = await response.Content.ReadAsStreamAsync(ct);
        using var json = await JsonDocument.ParseAsync(content, cancellationToken: ct);
        var root = json.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            return null;
        if (anthropic && root.TryGetProperty("content", out var blocks) && blocks.ValueKind == JsonValueKind.Array)
        {
            return string.Join("\n", blocks.EnumerateArray()
                .Where(block => StringProperty(block, "type") == "text")
                .Select(block => StringProperty(block, "text")));
        }
        if (root.TryGetProperty("choices", out var choices) && choices.ValueKind == JsonValueKind.Array &&
            choices.GetArrayLength() > 0 && choices[0].ValueKind == JsonValueKind.Object &&
            choices[0].TryGetProperty("message", out var reply))
            return StringProperty(reply, "content");
        return null;
    }

    private async Task<string> CompleteAzureAsync(
        AssistantOptions options, string system, string message, float temperature, int maxTokens, CancellationToken ct)
    {
        var sdkOptions = new AzureOpenAIClientOptions
        {
            RetryPolicy = new ClientRetryPolicy(0),
            Transport = new HttpClientPipelineTransport(_http)
        };
        var client = options.UsesApiKey
            ? new AzureOpenAIClient(options.Endpoint!, new ApiKeyCredential(options.ApiKey!), sdkOptions)
            : new AzureOpenAIClient(options.Endpoint!, new DefaultAzureCredential(), sdkOptions);
        ChatMessage[] messages = [new SystemChatMessage(system), new UserChatMessage(message)];
        var result = await client.GetChatClient(options.Deployment!).CompleteChatAsync(messages,
            new ChatCompletionOptions { Temperature = temperature, MaxOutputTokenCount = maxTokens }, ct);
        return string.Concat(result.Value.Content.Where(part => part.Kind == ChatMessageContentPartKind.Text)
            .Select(part => part.Text));
    }

    private static string? StringProperty(JsonElement value, string name) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) &&
        property.ValueKind == JsonValueKind.String ? property.GetString() : null;

    private HttpClient ClientFor(AssistantOptions options) => options.Provider.Id == "compatible" ? _publicHttp : _http;

    private static void ApplyProviderHeaders(HttpRequestMessage request, AssistantOptions options)
    {
        if (options.Provider.Id == "anthropic")
        {
            request.Headers.Add("anthropic-version", "2023-06-01");
            request.Headers.Add("x-api-key", options.ApiKey!);
        }
        else if (options.UsesApiKey)
        {
            if (options.Provider.Id == "azure-openai")
                request.Headers.Add("api-key", options.ApiKey!);
            else
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        }
    }

    private static string HttpError(int status) => status switch
    {
        400 or 422 => "The provider rejected the request. Check the model ID and its chat API support.",
        401 or 403 => "The provider denied access. Check the API key and model permissions.",
        402 => "The provider requires billing or account credits.",
        404 => "The endpoint or model was not found. Check the base URL and exact model ID.",
        429 => "The provider reached a rate or quota limit. Check the account limits and retry later.",
        >= 300 and < 400 => "The endpoint redirected the request. Use the provider's final API base URL.",
        >= 500 => "The model provider is temporarily unavailable. Try again later.",
        _ => "The provider could not complete the request."
    };

    public void Dispose()
    {
        _http.Dispose();
        _publicHttp.Dispose();
    }
}

public sealed class ModelConnectionException(string message) : Exception(message);
