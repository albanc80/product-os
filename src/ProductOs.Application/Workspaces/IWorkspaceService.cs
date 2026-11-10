namespace ProductOs.Application.Workspaces;

/// <summary>
/// Manages the lifecycle of Workspaces — the top-level product/portfolio containers. Ownership and
/// retention rules (§ multi-workspace): any authenticated writer can create; owners (or Admins) can
/// soft-delete/restore within 30 days; Admins can hard-delete (purge) immediately. Register scoping
/// itself is handled by the DbContext query filter, not here.
/// </summary>
public interface IWorkspaceService
{
    Task<IReadOnlyList<WorkspaceDto>> ListAsync(bool includeDeleted, CancellationToken ct);

    Task<WorkspaceDto?> GetAsync(Guid id, CancellationToken ct);

    Task<WorkspaceDto> CreateAsync(CreateWorkspaceRequest request, CancellationToken ct);

    Task<WorkspaceDto?> UpdateAsync(Guid id, UpdateWorkspaceRequest request, CancellationToken ct);

    /// <summary>Soft-delete: owner or Admin only. Starts the 30-day retention clock.</summary>
    Task<WorkspaceMutationResult> SoftDeleteAsync(Guid id, CancellationToken ct);

    /// <summary>Restore a soft-deleted workspace within its retention window: owner or Admin only.</summary>
    Task<WorkspaceMutationResult> RestoreAsync(Guid id, CancellationToken ct);

    /// <summary>Hard-delete a workspace and cascade-remove all of its scoped rows: Admin only.</summary>
    Task<WorkspaceMutationResult> PurgeAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Purge every workspace whose retention window has lapsed and all of its scoped rows. Called by
    /// the retention background service; runs with no active workspace so it sees all workspaces.
    /// </summary>
    Task<int> PurgeExpiredAsync(TimeSpan retention, CancellationToken ct);
}
