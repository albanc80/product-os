namespace ProductOs.Domain.Common;

/// <summary>
/// Marker for an entity that belongs to a single <c>Workspace</c> (a top-level product/portfolio
/// container). Every register, narrative doc, and story map is workspace-scoped so a product
/// manager can run many products side by side; People/Teams are shared org-wide and are NOT scoped.
/// The active workspace is resolved per request and applied uniformly through an EF Core query
/// filter, so no per-register query needs to know about workspaces.
/// </summary>
public interface IWorkspaceScoped
{
    Guid WorkspaceId { get; set; }
}
