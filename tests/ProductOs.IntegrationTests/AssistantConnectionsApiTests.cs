using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using ProductOs.Infrastructure.Assistant;

namespace ProductOs.IntegrationTests;

public class AssistantConnectionsApiTests(ProductOsWebFactory factory) : IClassFixture<ProductOsWebFactory>
{
    [Fact]
    public void Legacy_azure_settings_keep_the_resource_authority_and_credentials()
    {
        var settings = new Dictionary<string, string>
        {
            ["Assistant__Endpoint"] = "https://demo.services.ai.azure.com/api/projects/example",
            ["Assistant__Deployment"] = "example-deployment",
            ["Assistant__ApiKey"] = "test-azure-credential"
        };
        var options = AssistantOptions.FromConfiguration(new ConfigurationBuilder().Build(), settings);
        options.Provider.Id.Should().Be("azure-openai");
        options.Endpoint!.GetLeftPart(UriPartial.Authority).Should().Be("https://demo.services.ai.azure.com");
        options.Endpoint.AbsolutePath.Should().Be("/");
        options.IsConfigured.Should().BeTrue();
        options.ApiKey.Should().Be("test-azure-credential");
    }

    [Fact]
    public async Task Settings_apply_to_the_next_request_and_credentials_stay_with_the_connection()
    {
        using var admin = factory.CreateClientAs();
        using var viewer = factory.CreateClientAs("Viewer");
        (await viewer.GetAsync("/api/assistant/config")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await viewer.PostAsJsonAsync("/api/assistant/config/test", new { })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await viewer.PostAsJsonAsync("/api/assistant/config/models", new { })).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var missingKey = await admin.PostAsJsonAsync("/api/assistant/config/models", new { provider = "openai" });
        missingKey.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await missingKey.Content.ReadAsStringAsync()).Should().Contain("requires an API key");

        const string sampleKey = "test-openai-credential";
        var saved = await admin.PutAsJsonAsync("/api/assistant/config", new
        {
            provider = "openai", deployment = "example-model", apiKey = sampleKey,
            endpoint = "https://untrusted.example/v1"
        });
        saved.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await saved.Content.ReadAsStringAsync();
        json.Should().NotContain(sampleKey);
        using var config = JsonDocument.Parse(json);
        config.RootElement.GetProperty("endpoint").GetString().Should().Be("https://api.openai.com/v1");
        config.RootElement.GetProperty("apiKeySet").GetBoolean().Should().BeTrue();
        var reread = await admin.GetAsync("/api/assistant/config");
        (await reread.Content.ReadAsStringAsync()).Should().NotContain(sampleKey);

        var status = await admin.GetFromJsonAsync<JsonElement>("/api/assistant/status");
        status.GetProperty("model").GetString().Should().Be("example-model");
        status.GetProperty("configured").GetBoolean().Should().BeTrue();

        var crossProvider = await admin.PutAsJsonAsync("/api/assistant/config",
            new { provider = "anthropic", deployment = "another-model" });
        crossProvider.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await crossProvider.Content.ReadAsStringAsync()).Should().NotContain(sampleKey);

        var invalidDestination = await admin.PostAsJsonAsync("/api/assistant/config/test",
            new { provider = "compatible", endpoint = "https://127.0.0.1/v1", deployment = "example-model" });
        var result = await invalidDestination.Content.ReadFromJsonAsync<JsonElement>();
        result.GetProperty("connected").GetBoolean().Should().BeFalse();

        var cleared = await admin.PutAsJsonAsync("/api/assistant/config", new { clearApiKey = true });
        var clearedConfig = await cleared.Content.ReadFromJsonAsync<JsonElement>();
        clearedConfig.GetProperty("provider").GetString().Should().Be("openai");
        clearedConfig.GetProperty("deployment").GetString().Should().Be("example-model");
        clearedConfig.GetProperty("apiKeySet").GetBoolean().Should().BeFalse();
        (await admin.GetFromJsonAsync<JsonElement>("/api/assistant/status")).GetProperty("configured")
            .GetBoolean().Should().BeFalse();

        await admin.PutAsJsonAsync("/api/assistant/config", new
        {
            provider = "compatible", endpoint = "https://first.example/v1", deployment = "example-model",
            apiKey = "test-custom-credential"
        });
        var changed = await admin.PutAsJsonAsync("/api/assistant/config", new { endpoint = "https://second.example/v1" });
        changed.StatusCode.Should().Be(HttpStatusCode.OK);
        (await changed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("apiKeySet").GetBoolean().Should().BeFalse();
    }
}
