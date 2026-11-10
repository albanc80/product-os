using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductOs.Api.Auth;
using ProductOs.Api.Configuration;
using ProductOs.Infrastructure.Assistant;

namespace ProductOs.Api.Controllers;

[ApiController]
[Route("api/assistant/config")]
[Authorize(Policy = AuthConstants.Policies.Admin)]
[RequestSizeLimit(16 * 1024)]
public sealed class AssistantConfigController(
    AssistantConfigStore store, IWebHostEnvironment environment, ModelConnector connector) : ControllerBase
{
    [HttpGet]
    public ActionResult<AssistantConfigView> Get() =>
        AuthenticationSetup.IsLocalEnvironment(environment) ? Ok(View(store.Resolve())) : NotFound();

    [HttpPut]
    public ActionResult<AssistantConfigView> Update([FromBody] AssistantConfigUpdate request)
    {
        if (!AuthenticationSetup.IsLocalEnvironment(environment))
            return NotFound();
        try
        {
            var next = store.Save(current =>
            {
                if (current.ManagedExternally)
                    throw new ModelConnectionException("This connection is managed by server configuration.");
                var draft = Draft(current, request);
                if (draft.Provider.Id != "none" && !request.ClearApiKey && draft.ValidationError is { } problem)
                    throw new ModelConnectionException(problem);
                return draft;
            });
            return Ok(View(next));
        }
        catch (ModelConnectionException ex)
        {
            return ValidationProblem(ex.Message);
        }
    }

    [HttpPost("models")]
    public async Task<ActionResult<ModelCatalog>> ListModels(
        [FromBody] AssistantConfigUpdate request, CancellationToken ct)
    {
        if (!AuthenticationSetup.IsLocalEnvironment(environment))
            return NotFound();

        AssistantOptions options;
        try
        {
            options = Draft(store.Resolve(), request);
            if (options.ConnectionError is { } problem)
                return ValidationProblem(problem);
        }
        catch (ModelConnectionException ex)
        {
            return ValidationProblem(ex.Message);
        }

        try
        {
            return Ok(await connector.ListModelsAsync(options, ct));
        }
        catch (ModelConnectionException ex)
        {
            return Problem(statusCode: StatusCodes.Status502BadGateway, detail: ex.Message);
        }
    }

    [HttpPost("test")]
    public async Task<ActionResult<AssistantConnectionTest>> Test(
        [FromBody] AssistantConfigUpdate request, CancellationToken ct)
    {
        if (!AuthenticationSetup.IsLocalEnvironment(environment))
            return NotFound();
        try
        {
            var options = Draft(store.Resolve(), request);
            await connector.CompleteAsync(options, "You are responding to a connection test.",
                "Reply with the word connected.", options.Temperature, 256, ct);
            return Ok(new AssistantConnectionTest(true, "The model returned a text response."));
        }
        catch (ModelConnectionException ex)
        {
            return Ok(new AssistantConnectionTest(false, ex.Message));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Ok(new AssistantConnectionTest(false, "The connection test failed. Check the server and provider settings."));
        }
    }

    private AssistantOptions Draft(AssistantOptions current, AssistantConfigUpdate request)
    {
        CheckText(request.Provider, 40);
        CheckText(request.Endpoint, 2048);
        CheckText(request.Deployment, 256);
        CheckText(request.ApiKey, 4096);
        if (request.ApiKey?.Trim().Any(char.IsWhiteSpace) == true)
            throw new ModelConnectionException("The API key must be a single value without spaces.");

        var id = request.Provider?.Trim();
        if (id is null && current.Provider.Id == "none" && !string.IsNullOrWhiteSpace(request.Endpoint))
            id = "azure-openai"; // Older clients submitted Azure resource URLs without a provider ID.
        var provider = id is null ? current.Provider : AssistantProviders.Find(id)
            ?? throw new ModelConnectionException("Choose a supported model provider.");

        var sameProvider = provider.Id == current.Provider.Id;
        var endpoint = AssistantProviders.NormalizeEndpoint(provider,
            request.Endpoint ?? (sameProvider ? current.Endpoint?.AbsoluteUri : null), store.UsesDockerHost);
        var sameConnection = sameProvider && endpoint == current.Endpoint;
        var apiKey = request.ClearApiKey ? null : NonEmpty(request.ApiKey) ?? (sameConnection ? current.ApiKey : null);
        var temperature = request.Temperature ?? current.Temperature;
        return new AssistantOptions
        {
            Provider = provider,
            Endpoint = endpoint,
            Deployment = provider.Id == "none" ? null :
                NonEmpty(request.Deployment ?? (sameProvider ? current.Deployment : null)),
            ApiKey = provider.Id == "none" ? null : apiKey,
            Temperature = float.IsFinite(temperature) ? Math.Clamp(temperature, 0f, 1f) : current.Temperature,
            MaxOutputTokens = Math.Clamp(request.MaxOutputTokens ?? current.MaxOutputTokens, 128, 4000),
        };
    }

    private AssistantConfigView View(AssistantOptions options) => new(
        options.Provider.Id, options.Endpoint?.AbsoluteUri, options.Deployment, options.UsesApiKey,
        options.Temperature, options.MaxOutputTokens, AppliesOnRestart: false, options.ManagedExternally,
        AssistantProviders.All.Select(provider => provider with
        {
            DefaultEndpoint = AssistantProviders.DefaultEndpoint(provider, store.UsesDockerHost)
        }).ToArray());

    private static void CheckText(string? value, int limit)
    {
        if (value is not null && (value.Length > limit || value.Any(char.IsControl)))
            throw new ModelConnectionException("Connection fields must contain short, single-line values.");
    }

    private static string? NonEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed record AssistantConfigView(
    string Provider, string? Endpoint, string? Deployment, bool ApiKeySet, float Temperature,
    int MaxOutputTokens, bool AppliesOnRestart, bool ManagedExternally, IReadOnlyList<AssistantProvider> Providers);

public sealed record AssistantConfigUpdate
{
    public string? Provider { get; init; }
    public string? Endpoint { get; init; }
    public string? Deployment { get; init; }
    public string? ApiKey { get; init; }
    public bool ClearApiKey { get; init; }
    public float? Temperature { get; init; }
    public int? MaxOutputTokens { get; init; }
}

public sealed record AssistantConnectionTest(bool Connected, string Message);
