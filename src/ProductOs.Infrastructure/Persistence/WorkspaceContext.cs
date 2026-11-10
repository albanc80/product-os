using ProductOs.Application.Abstractions;

namespace ProductOs.Infrastructure.Persistence;

/// <summary>
/// Scoped, mutable holder for the active workspace id. Registered per request so the API
/// middleware, DbContext, and audit interceptor all observe the same value within one request.
/// </summary>
public sealed class WorkspaceContext : IWorkspaceContext
{
    public Guid? ActiveWorkspaceId { get; set; }
}
