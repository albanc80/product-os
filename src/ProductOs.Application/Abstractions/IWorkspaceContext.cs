namespace ProductOs.Application.Abstractions;

/// <summary>
/// Ambient active-workspace for the current request/scope. Set once per request from the
/// <c>X-Workspace-Id</c> header (SPA) or directly by seed/import code, then read by the DbContext
/// query filter and audit interceptor so every workspace-scoped read/write is confined to one
/// workspace without any controller needing to know about it. A <c>null</c> value disables the
/// filter (returns all workspaces' data) — used by global/admin paths, seeding, and tests.
/// </summary>
public interface IWorkspaceContext
{
    Guid? ActiveWorkspaceId { get; set; }
}
