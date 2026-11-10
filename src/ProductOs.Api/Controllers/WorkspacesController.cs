using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductOs.Api.Auth;
using ProductOs.Application.Workspaces;

namespace ProductOs.Api.Controllers;

/// <summary>
/// CRUD + lifecycle for Workspaces — the top-level product/portfolio containers a product manager
/// switches between. Register data is scoped to the active workspace automatically by the DbContext
/// query filter (driven by the <c>X-Workspace-Id</c> header), so this controller only manages the
/// workspaces themselves. Ownership/retention rules are enforced in <see cref="IWorkspaceService"/>.
/// </summary>
[ApiController]
[Route("api/workspaces")]
[Authorize(Policy = AuthConstants.Policies.Read)]
public sealed class WorkspacesController(IWorkspaceService workspaces) : ControllerBase
{
    /// <summary>All active workspaces; pass <c>includeDeleted=true</c> to also list soft-deleted ones (restore UI).</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<WorkspaceDto>>> List(
        [FromQuery] bool includeDeleted = false, CancellationToken ct = default) =>
        Ok(await workspaces.ListAsync(includeDeleted, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<WorkspaceDto>> Get(Guid id, CancellationToken ct)
    {
        var ws = await workspaces.GetAsync(id, ct);
        return ws is null ? NotFound() : Ok(ws);
    }

    [HttpPost]
    [Authorize(Policy = AuthConstants.Policies.Write)]
    public async Task<ActionResult<WorkspaceDto>> Create([FromBody] CreateWorkspaceRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return ValidationProblem("Workspace name is required.");

        var created = await workspaces.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = AuthConstants.Policies.Write)]
    public async Task<ActionResult<WorkspaceDto>> Update(Guid id, [FromBody] UpdateWorkspaceRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return ValidationProblem("Workspace name is required.");

        var updated = await workspaces.UpdateAsync(id, request, ct);
        return updated is null ? NotFound() : Ok(updated);
    }

    /// <summary>Soft-delete (owner or Admin). Restorable within 30 days; then auto-purged.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = AuthConstants.Policies.Write)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        Map(await workspaces.SoftDeleteAsync(id, ct));

    [HttpPost("{id:guid}/restore")]
    [Authorize(Policy = AuthConstants.Policies.Write)]
    public async Task<IActionResult> Restore(Guid id, CancellationToken ct) =>
        Map(await workspaces.RestoreAsync(id, ct));

    /// <summary>Hard-delete a workspace and all its scoped data immediately (Admin only).</summary>
    [HttpDelete("{id:guid}/purge")]
    [Authorize(Policy = AuthConstants.Policies.Admin)]
    public async Task<IActionResult> Purge(Guid id, CancellationToken ct) =>
        Map(await workspaces.PurgeAsync(id, ct));

    private IActionResult Map(WorkspaceMutationResult result) => result switch
    {
        WorkspaceMutationResult.Success => NoContent(),
        WorkspaceMutationResult.NotFound => NotFound(),
        WorkspaceMutationResult.Forbidden => Forbid(),
        WorkspaceMutationResult.RetentionExpired =>
            Problem(statusCode: StatusCodes.Status410Gone,
                title: "Retention window elapsed",
                detail: "This workspace's 30-day restore window has passed and it can no longer be restored."),
        _ => StatusCode(StatusCodes.Status500InternalServerError)
    };
}
