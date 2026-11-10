using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace ProductOs.IntegrationTests;

/// <summary>
/// Verifies the RBAC policies (§11) enforced by the dev header-auth scheme: readers can read,
/// contributors can write but not delete, and a viewer is forbidden from writing.
/// </summary>
public class AuthPolicyTests(ProductOsWebFactory factory) : IClassFixture<ProductOsWebFactory>
{
    [Fact]
    public async Task Request_without_local_identity_is_unauthorized()
    {
        using var client = factory.CreateClient();
        (await client.GetAsync("/api/registers")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Viewer_can_read()
    {
        var response = await factory.CreateClientAs("Viewer").GetAsync("/api/registers");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Viewer_cannot_write()
    {
        var response = await factory.CreateClientAs("Viewer")
            .PostAsJsonAsync("/api/registers/principles", new { statement = "Viewer should not create this" });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Contributor_can_write_but_cannot_delete()
    {
        // Seed a record as Admin so the Contributor has a real target to attempt deleting.
        var admin = factory.CreateClientAs();
        var create = await admin.PostAsJsonAsync("/api/registers/principles",
            new { statement = "Owned by admin" });
        var id = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var contributor = factory.CreateClientAs("Contributor");

        var write = await contributor.PostAsJsonAsync("/api/registers/principles",
            new { statement = "Contributor may create this" });
        write.StatusCode.Should().Be(HttpStatusCode.Created);

        var delete = await contributor.DeleteAsync($"/api/registers/principles/{id}");
        delete.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
