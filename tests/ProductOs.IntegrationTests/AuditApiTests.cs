using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace ProductOs.IntegrationTests;

/// <summary>
/// Verifies the automatic audit trail (§5.7): every write goes through the SaveChanges
/// interceptor, which stamps the actor and records an immutable change event readable via
/// <c>/api/history</c>.
/// </summary>
public class AuditApiTests(ProductOsWebFactory factory) : IClassFixture<ProductOsWebFactory>
{
    [Fact]
    public async Task Creating_a_record_writes_an_added_change_event()
    {
        var client = factory.CreateClientAs(); // default Admin → actor "dev@productos.local"

        var create = await client.PostAsJsonAsync("/api/registers/principles",
            new { statement = "Auditable principle" });
        var id = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var history = await client.GetAsync($"/api/history/Principle/{id}");
        history.StatusCode.Should().Be(HttpStatusCode.OK);

        using var doc = JsonDocument.Parse(await history.Content.ReadAsStringAsync());
        doc.RootElement.GetArrayLength().Should().BeGreaterThan(0);

        var latest = doc.RootElement[0];
        latest.GetProperty("action").GetString().Should().Be("Added");
        latest.GetProperty("entityType").GetString().Should().Be("Principle");
        latest.GetProperty("changedBy").GetString().Should().Be("dev@productos.local");
    }

    [Fact]
    public async Task Updating_a_record_appends_a_modified_change_event()
    {
        var client = factory.CreateClientAs();

        var create = await client.PostAsJsonAsync("/api/registers/principles",
            new { statement = "Before edit" });
        var id = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        await client.PutAsJsonAsync($"/api/registers/principles/{id}", new { statement = "After edit" });

        using var doc = JsonDocument.Parse(
            await (await client.GetAsync($"/api/history/Principle/{id}")).Content.ReadAsStringAsync());

        doc.RootElement.EnumerateArray()
            .Select(e => e.GetProperty("action").GetString())
            .Should().Contain(new[] { "Added", "Modified" });
    }
}
