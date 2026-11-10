namespace ProductOs.Application.Workspaces;

/// <summary>A workspace as returned to the SPA. Flattens audit + retention fields the UI needs.</summary>
public sealed record WorkspaceDto(
    Guid Id,
    string Name,
    string? Key,
    string? Description,
    string? Color,
    string Status,
    string? OwnerUserId,
    string? OwnerName,
    bool IsDeleted,
    DateTimeOffset? DeletedAt,
    int? DaysUntilPurge,
    DateTimeOffset CreatedAt,
    string? CreatedBy,
    DateTimeOffset? UpdatedAt,
    string? UpdatedBy);

public sealed record CreateWorkspaceRequest(string Name, string? Key, string? Description, string? Color);

public sealed record UpdateWorkspaceRequest(string Name, string? Key, string? Description, string? Color, string? Status);

/// <summary>Outcome of a delete/restore/purge, so the controller can map to the right HTTP status.</summary>
public enum WorkspaceMutationResult
{
    Success,
    NotFound,
    Forbidden,
    /// <summary>Restore attempted on a workspace whose 30-day retention window has already lapsed.</summary>
    RetentionExpired
}
