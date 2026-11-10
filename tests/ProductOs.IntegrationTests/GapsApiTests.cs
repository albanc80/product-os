using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace ProductOs.IntegrationTests;

/// <summary>
/// End-to-end coverage of the flagship Gap Report (§5.4). A freshly created objective is
/// deliberately incomplete — an unset [Gap] field and a lingering "[assign]" marker — and must
/// surface as live, ownable backlog items through <c>/api/gaps</c>.
/// </summary>
public class GapsApiTests(ProductOsWebFactory factory) : IClassFixture<ProductOsWebFactory>
{
    [Fact]
    public async Task Incomplete_objective_surfaces_missing_required_and_open_marker_gaps()
    {
        var client = factory.CreateClientAs();

        var create = await client.PostAsJsonAsync("/api/registers/objectives",
            new { title = "Grow [assign] adoption" });
        create.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var response = await client.GetAsync("/api/gaps/objectives");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var gapsForObjective = doc.RootElement.EnumerateArray()
            .Where(g => g.GetProperty("entityId").GetGuid() == id)
            .ToList();

        gapsForObjective.Should().NotBeEmpty();

        gapsForObjective.Should().Contain(g =>
            g.GetProperty("field").GetString() == "Timeframe" &&
            g.GetProperty("kind").GetString() == "MissingRequired");

        gapsForObjective.Should().Contain(g =>
            g.GetProperty("field").GetString() == "OwnerId" &&
            g.GetProperty("kind").GetString() == "MissingRequired");

        gapsForObjective.Should().Contain(g =>
            g.GetProperty("field").GetString() == "Title" &&
            g.GetProperty("kind").GetString() == "OpenMarker" &&
            g.GetProperty("marker").GetString() == "[assign]");
    }

    [Fact]
    public async Task Scan_all_returns_gaps_across_registers()
    {
        var client = factory.CreateClientAs();
        await client.PostAsJsonAsync("/api/registers/objectives", new { title = "Objective [confirm]" });

        var response = await client.GetAsync("/api/gaps");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetArrayLength().Should().BeGreaterThan(0);
    }
}
