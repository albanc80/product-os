namespace ProductOs.Domain.Common;

/// <summary>
/// Base for every workspace-scoped entity: a <see cref="BaseEntity"/> that also carries the
/// <see cref="IWorkspaceScoped.WorkspaceId"/> FK. Concrete registers inherit this instead of
/// <see cref="BaseEntity"/> so a single query filter can scope them all to the active workspace.
/// This is a CLR-only convenience base — like <see cref="BaseEntity"/> it has no table of its own.
/// </summary>
public abstract class ScopedEntity : BaseEntity, IWorkspaceScoped
{
    public Guid WorkspaceId { get; set; }
}
