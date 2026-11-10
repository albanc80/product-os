using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace ProductOs.IntegrationTests;

/// <summary>
/// End-to-end tests for multi-workspace management: workspace CRUD, the <c>X-Workspace-Id</c>
/// scoping that isolates register data per workspace, the soft-delete/restore retention flow, the
/// cascade purge, and the owner/admin authorization rules — all driven through HTTP against a live
/// host. Each test provisions its own workspaces so the shared in-memory DB stays test-independent.
/// </summary>
public class WorkspacesApiTests(ProductOsWebFactory factory) : IClassFixture<ProductOsWebFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Client authenticated as a specific dev user with the given roles (defaults to Admin).</summary>
    private HttpClient ClientAs(string user, params string[] roles) => factory.CreateClientWithIdentity(user, roles);

    private static async Task<Guid> CreateWorkspaceAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/workspaces", new { name });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        return dto.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreatePrincipleAsync(HttpClient client, Guid workspaceId, string statement)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/registers/principles")
        {
            Content = JsonContent.Create(new { statement })
        };
        request.Headers.Add("X-Workspace-Id", workspaceId.ToString());
        var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("id").GetGuid();
    }

    private static async Task<IReadOnlyList<string>> ListPrincipleStatementsAsync(
        HttpClient client, Guid? workspaceId, bool includeDeleted = false)
    {
        var path = includeDeleted ? "/api/registers/principles?includeDeleted=true" : "/api/registers/principles";
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (workspaceId is { } id)
            request.Headers.Add("X-Workspace-Id", id.ToString());
        var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("items").EnumerateArray()
            .Select(e => e.GetProperty("statement").GetString()!)
            .ToList();
    }

    [Fact]
    public async Task Created_workspace_appears_in_the_list()
    {
        var client = ClientAs("creator");
        var id = await CreateWorkspaceAsync(client, "Alpha Portfolio");

        var list = await client.GetFromJsonAsync<JsonElement>("/api/workspaces", Json);
        list.EnumerateArray().Select(w => w.GetProperty("id").GetGuid())
            .Should().Contain(id);
    }

    [Fact]
    public async Task Register_data_is_isolated_by_active_workspace()
    {
        var client = ClientAs("pm");
        var wsA = await CreateWorkspaceAsync(client, "Workspace A");
        var wsB = await CreateWorkspaceAsync(client, "Workspace B");

        var principle = await CreatePrincipleAsync(client, wsA, "Only in A");

        (await ListPrincipleStatementsAsync(client, wsA)).Should().Contain("Only in A");
        (await ListPrincipleStatementsAsync(client, wsB)).Should().NotContain("Only in A");
        // No header ⇒ unscoped ⇒ sees every workspace's rows (global/admin view).
        (await ListPrincipleStatementsAsync(client, null)).Should().Contain("Only in A");

        using var delete = new HttpRequestMessage(HttpMethod.Delete, $"/api/registers/principles/{principle}");
        delete.Headers.Add("X-Workspace-Id", wsA.ToString());
        (await client.SendAsync(delete)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ListPrincipleStatementsAsync(client, wsA)).Should().NotContain("Only in A");
        (await ListPrincipleStatementsAsync(client, wsA, includeDeleted: true)).Should().Contain("Only in A");
        (await ListPrincipleStatementsAsync(client, wsB, includeDeleted: true)).Should().NotContain("Only in A");

        using var viewer = ClientAs("reader", "Viewer");
        (await viewer.GetAsync("/api/registers/principles?includeDeleted=true")).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Soft_delete_hides_then_restore_brings_back()
    {
        var client = ClientAs("owner-a");
        var id = await CreateWorkspaceAsync(client, "Deletable");

        (await client.DeleteAsync($"/api/workspaces/{id}")).StatusCode
            .Should().Be(HttpStatusCode.NoContent);

        // Default list omits it; includeDeleted surfaces it flagged for restore.
        var active = await client.GetFromJsonAsync<JsonElement>("/api/workspaces", Json);
        active.EnumerateArray().Select(w => w.GetProperty("id").GetGuid()).Should().NotContain(id);

        var withDeleted = await client.GetFromJsonAsync<JsonElement>("/api/workspaces?includeDeleted=true", Json);
        var deleted = withDeleted.EnumerateArray().Single(w => w.GetProperty("id").GetGuid() == id);
        deleted.GetProperty("isDeleted").GetBoolean().Should().BeTrue();
        deleted.GetProperty("daysUntilPurge").GetInt32().Should().BeGreaterThan(0);

        (await client.PostAsync($"/api/workspaces/{id}/restore", null)).StatusCode
            .Should().Be(HttpStatusCode.NoContent);

        var afterRestore = await client.GetFromJsonAsync<JsonElement>("/api/workspaces", Json);
        afterRestore.EnumerateArray().Select(w => w.GetProperty("id").GetGuid()).Should().Contain(id);
    }

    [Fact]
    public async Task Purge_removes_the_workspace_and_cascades_its_scoped_rows()
    {
        var admin = ClientAs("admin", "Admin");
        var id = await CreateWorkspaceAsync(admin, "Purge Me");
        await CreatePrincipleAsync(admin, id, "Doomed principle");

        (await admin.DeleteAsync($"/api/workspaces/{id}/purge")).StatusCode
            .Should().Be(HttpStatusCode.NoContent);

        (await admin.GetAsync($"/api/workspaces/{id}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        // The scoped row is gone even from the unscoped (all-workspace) view.
        (await ListPrincipleStatementsAsync(admin, null)).Should().NotContain("Doomed principle");
    }

    [Fact]
    public async Task Non_admin_cannot_purge()
    {
        var admin = ClientAs("admin", "Admin");
        var id = await CreateWorkspaceAsync(admin, "Protected");

        var contributor = ClientAs("mallory", "Contributor");
        (await contributor.DeleteAsync($"/api/workspaces/{id}/purge")).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Non_owner_non_admin_cannot_soft_delete_anothers_workspace()
    {
        var alice = ClientAs("alice", "Contributor");
        var id = await CreateWorkspaceAsync(alice, "Alice's workspace");

        var bob = ClientAs("bob", "Contributor");
        (await bob.DeleteAsync($"/api/workspaces/{id}")).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);

        // The owner can delete their own.
        (await alice.DeleteAsync($"/api/workspaces/{id}")).StatusCode
            .Should().Be(HttpStatusCode.NoContent);
    }
}
