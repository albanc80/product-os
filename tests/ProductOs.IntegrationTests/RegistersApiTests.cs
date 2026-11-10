using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace ProductOs.IntegrationTests;

/// <summary>
/// End-to-end tests for the single generic register endpoint (§8): the full CRUD + soft-delete
/// lifecycle, validation, and unknown-slug handling, driven through HTTP against a live host.
/// </summary>
public class RegistersApiTests(ProductOsWebFactory factory) : IClassFixture<ProductOsWebFactory>
{
    [Fact]
    public async Task Get_registers_returns_the_full_inventory()
    {
        var response = await factory.CreateClientAs().GetAsync("/api/registers");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetArrayLength().Should().Be(17);
    }

    [Fact]
    public async Task Crud_roundtrip_on_principles()
    {
        var client = factory.CreateClientAs(); // default Admin

        // Create
        var create = await client.PostAsJsonAsync("/api/registers/principles",
            new { statement = "Prefer one source of truth" });
        create.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Read
        var get = await client.GetAsync($"/api/registers/principles/{id}");
        get.StatusCode.Should().Be(HttpStatusCode.OK);
        (await get.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("statement").GetString()
            .Should().Be("Prefer one source of truth");

        // Update
        var update = await client.PutAsJsonAsync($"/api/registers/principles/{id}",
            new { statement = "Prefer a single source of truth", sortOrder = 3 });
        update.StatusCode.Should().Be(HttpStatusCode.OK);
        (await update.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("statement").GetString()
            .Should().Be("Prefer a single source of truth");

        // Delete (soft) then confirm it's gone from reads
        (await client.DeleteAsync($"/api/registers/principles/{id}")).StatusCode
            .Should().Be(HttpStatusCode.NoContent);
        (await client.GetAsync($"/api/registers/principles/{id}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Create_with_missing_required_field_returns_400()
    {
        var response = await factory.CreateClientAs()
            .PostAsJsonAsync("/api/registers/principles", new { statement = "" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Unknown_register_returns_404()
    {
        var response = await factory.CreateClientAs().GetAsync("/api/registers/not-a-register");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
