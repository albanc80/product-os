using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using ProductOs.Infrastructure.Assistant;

namespace ProductOs.UnitTests;

public class ModelConnectorTests
{
    [Theory]
    [InlineData("ollama", "http://host.docker.internal:11434/v1/chat/completions")]
    [InlineData("lm-studio", "http://host.docker.internal:1234/v1/chat/completions")]
    [InlineData("openai", "https://api.openai.com/v1/chat/completions")]
    [InlineData("openrouter", "https://openrouter.ai/api/v1/chat/completions")]
    [InlineData("deepseek", "https://api.deepseek.com/chat/completions")]
    [InlineData("anthropic", "https://api.anthropic.com/v1/messages")]
    [InlineData("compatible", "https://example.com/gateway/v1/chat/completions")]
    public async Task Sends_provider_protocol_and_reads_text(string id, string expectedUrl)
    {
        var provider = AssistantProviders.Find(id)!;
        var options = new AssistantOptions
        {
            Provider = provider,
            Endpoint = AssistantProviders.NormalizeEndpoint(provider,
                id == "compatible" ? "https://example.com/gateway/v1/" : null, docker: true),
            Deployment = "example/chat-model",
            ApiKey = provider.KeyMode == "required" ? "test-provider-credential" : null
        };
        var anthropic = id == "anthropic";
        var response = anthropic
            ? """{"content":[{"type":"thinking","thinking":"private"},{"type":"text","text":"Connected"}]}"""
            : """{"choices":[{"message":{"reasoning_content":"private","content":"Connected"}}]}""";
        using var handler = new StubHandler(async (request, ct) =>
        {
            request.RequestUri!.AbsoluteUri.Should().Be(expectedUrl);
            request.Method.Should().Be(HttpMethod.Post);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var root = body.RootElement;
            root.GetProperty("model").GetString().Should().Be(options.Deployment);
            root.GetProperty(id == "openai" ? "max_completion_tokens" : "max_tokens").GetInt32().Should().Be(128);
            root.GetProperty("stream").GetBoolean().Should().BeFalse();
            root.TryGetProperty("temperature", out _).Should().Be(provider.SupportsTemperature);
            if (anthropic)
            {
                request.Headers.GetValues("anthropic-version").Should().ContainSingle().Which.Should().Be("2023-06-01");
                request.Headers.GetValues("x-api-key").Should().ContainSingle().Which.Should().Be(options.ApiKey);
                root.GetProperty("system").GetString().Should().Be("System");
                root.GetProperty("messages").GetArrayLength().Should().Be(1);
            }
            else
            {
                (request.Headers.Authorization?.Parameter).Should().Be(options.ApiKey);
                root.GetProperty("messages").GetArrayLength().Should().Be(2);
            }
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response, Encoding.UTF8, "application/json")
            };
        });
        using var connector = new ModelConnector(handler, handler);

        (await connector.CompleteAsync(options, "System", "Test", 0.2f, 128, CancellationToken.None))
            .Should().Be("Connected");
    }

    [Theory]
    [InlineData("ollama", "http://host.docker.internal:11434/v1/models")]
    [InlineData("lm-studio", "http://host.docker.internal:1234/v1/models")]
    [InlineData("openai", "https://api.openai.com/v1/models")]
    [InlineData("openrouter", "https://openrouter.ai/api/v1/models/user")]
    [InlineData("deepseek", "https://api.deepseek.com/models")]
    [InlineData("azure-openai", "https://sample.openai.azure.com/openai/v1/models")]
    [InlineData("compatible", "https://example.com/gateway/v1/models")]
    public async Task Reads_catalog_without_a_model_or_completion(string id, string expectedUrl)
    {
        var provider = AssistantProviders.Find(id)!;
        var endpoint = id switch
        {
            "azure-openai" => "https://sample.openai.azure.com/",
            "compatible" => "https://example.com/gateway/v1/",
            _ => null
        };
        var key = id is "ollama" or "lm-studio" ? null : "example-catalog-credential";
        var options = new AssistantOptions
        {
            Provider = provider,
            Endpoint = AssistantProviders.NormalizeEndpoint(provider, endpoint, docker: true),
            ApiKey = key
        };
        using var handler = new StubHandler((request, _) =>
        {
            request.Method.Should().Be(HttpMethod.Get);
            request.RequestUri!.AbsoluteUri.Should().Be(expectedUrl);
            request.Content.Should().BeNull();
            if (id == "azure-openai")
                request.Headers.GetValues("api-key").Should().ContainSingle().Which.Should().Be(key);
            else
                (request.Headers.Authorization?.Parameter).Should().Be(key);
            return Task.FromResult(JsonResponse("""
                {"data":[{"id":"provider/b","name":"Model B"},{"id":"provider/a"},
                 {"id":"provider/b"},{"id":""},{"id":"example-catalog-credential"},
                 {"id":"provider/c","name":"echo example-catalog-credential"}]}
                """));
        });
        using var connector = new ModelConnector(handler, handler);

        var result = await connector.ListModelsAsync(options, CancellationToken.None);
        var expectedIds = key is null
            ? new[] { "example-catalog-credential", "provider/a", "provider/b", "provider/c" }
            : ["provider/a", "provider/b", "provider/c"];
        result.Models.Select(model => model.Id).Should().Equal(expectedIds);
        result.Models.Single(model => model.Id == "provider/b").Name.Should().Be("Model B");
        if (key is not null)
            result.Models.Single(model => model.Id == "provider/c").Name.Should().BeNull();
        result.Truncated.Should().BeFalse();
    }

    [Fact]
    public async Task Anthropic_catalog_uses_native_headers_and_follows_the_cursor()
    {
        var provider = AssistantProviders.Find("anthropic")!;
        var options = new AssistantOptions
        {
            Provider = provider, Endpoint = new Uri(provider.DefaultEndpoint!), ApiKey = "example-anthropic-credential"
        };
        var queries = new List<string>();
        using var handler = new StubHandler((request, _) =>
        {
            request.RequestUri!.AbsolutePath.Should().Be("/v1/models");
            request.Headers.GetValues("x-api-key").Should().ContainSingle().Which.Should().Be(options.ApiKey);
            request.Headers.GetValues("anthropic-version").Should().ContainSingle().Which.Should().Be("2023-06-01");
            queries.Add(request.RequestUri.Query);
            return Task.FromResult(JsonResponse(queries.Count == 1
                ? """{"data":[{"id":"example-b","display_name":"Example B"}],"has_more":true,"last_id":"cursor+1"}"""
                : """{"data":[{"id":"example-a"}],"has_more":false}"""));
        });
        using var connector = new ModelConnector(handler, handler);
        var catalog = await connector.ListModelsAsync(options, CancellationToken.None);

        queries.Should().Equal("?limit=250", "?limit=250&after_id=cursor%2B1");
        catalog.Models.Should().Equal(new DiscoveredModel("example-a", null), new DiscoveredModel("example-b", "Example B"));
    }

    [Fact]
    public async Task Missing_catalog_preserves_the_manual_model_path()
    {
        var provider = AssistantProviders.Find("compatible")!;
        var options = new AssistantOptions { Provider = provider, Endpoint = new Uri("https://example.com/v1") };
        using var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));
        using var connector = new ModelConnector(handler, handler);
        var list = () => connector.ListModelsAsync(options, CancellationToken.None);
        await list.Should().ThrowAsync<ModelConnectionException>().WithMessage("*enter the model ID manually*");
    }

    private static HttpResponseMessage JsonResponse(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::ffff:192.168.1.1")]
    [InlineData("169.254.169.254")]
    [InlineData("100.100.100.200")]
    [InlineData("fd00::1")]
    [InlineData("fe80::1")]
    public void Custom_transport_excludes_private_addresses(string ip) =>
        PublicModelNetwork.IsPublic(IPAddress.Parse(ip)).Should().BeFalse();

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("2606:4700:4700::1111")]
    public void Custom_transport_accepts_public_addresses(string ip) =>
        PublicModelNetwork.IsPublic(IPAddress.Parse(ip)).Should().BeTrue();

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            send(request, ct);
    }
}
