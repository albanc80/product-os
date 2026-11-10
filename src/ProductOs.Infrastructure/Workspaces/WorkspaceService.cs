using Microsoft.EntityFrameworkCore;
using ProductOs.Application.Abstractions;
using ProductOs.Application.Workspaces;
using ProductOs.Domain.Common;
using ProductOs.Domain.Entities;
using ProductOs.Infrastructure.Persistence;

namespace ProductOs.Infrastructure.Workspaces;

/// <summary>
/// EF Core implementation of <see cref="IWorkspaceService"/>. Workspaces are global (not themselves
/// workspace-scoped), so only the soft-delete filter applies here; <c>IgnoreQueryFilters</c> is used
/// deliberately when the retention/restore flows need to see soft-deleted rows.
/// </summary>
public sealed class WorkspaceService(ProductOsDbContext db, ICurrentUser currentUser) : IWorkspaceService
{
    private const string AdminRole = "Admin";
    public static readonly TimeSpan RetentionWindow = TimeSpan.FromDays(30);

    // Scoped CLR types resolved once from the model; used to cascade-purge a workspace's rows.
    private static readonly Lazy<IReadOnlyList<Type>> ScopedTypes = new(() =>
        typeof(IWorkspaceScoped).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IWorkspaceScoped).IsAssignableFrom(t))
            .ToList());

    private string? CurrentUserKey => currentUser.UserId ?? currentUser.Name;
    private bool IsAdmin => currentUser.Roles.Contains(AdminRole);

    public async Task<IReadOnlyList<WorkspaceDto>> ListAsync(bool includeDeleted, CancellationToken ct)
    {
        var query = includeDeleted
            ? db.Workspaces.IgnoreQueryFilters()
            : db.Workspaces.AsQueryable();

        var rows = await query.OrderBy(w => w.Name).ToListAsync(ct);
        return rows.Select(Map).ToList();
    }

    public async Task<WorkspaceDto?> GetAsync(Guid id, CancellationToken ct)
    {
        var ws = await db.Workspaces.IgnoreQueryFilters().FirstOrDefaultAsync(w => w.Id == id, ct);
        return ws is null ? null : Map(ws);
    }

    public async Task<WorkspaceDto> CreateAsync(CreateWorkspaceRequest request, CancellationToken ct)
    {
        var ws = new Workspace
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Key = string.IsNullOrWhiteSpace(request.Key) ? null : request.Key.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Color = string.IsNullOrWhiteSpace(request.Color) ? null : request.Color.Trim(),
            Status = WorkspaceStatus.Active,
            OwnerUserId = CurrentUserKey,
            OwnerName = currentUser.Name
        };

        db.Workspaces.Add(ws);
        await db.SaveChangesAsync(ct);
        return Map(ws);
    }

    public async Task<WorkspaceDto?> UpdateAsync(Guid id, UpdateWorkspaceRequest request, CancellationToken ct)
    {
        var ws = await db.Workspaces.FirstOrDefaultAsync(w => w.Id == id, ct);
        if (ws is null) return null;

        ws.Name = request.Name.Trim();
        ws.Key = string.IsNullOrWhiteSpace(request.Key) ? null : request.Key.Trim();
        ws.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        ws.Color = string.IsNullOrWhiteSpace(request.Color) ? null : request.Color.Trim();
        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse<WorkspaceStatus>(request.Status, ignoreCase: true, out var status))
        {
            ws.Status = status;
        }

        await db.SaveChangesAsync(ct);
        return Map(ws);
    }

    public async Task<WorkspaceMutationResult> SoftDeleteAsync(Guid id, CancellationToken ct)
    {
        var ws = await db.Workspaces.FirstOrDefaultAsync(w => w.Id == id, ct);
        if (ws is null) return WorkspaceMutationResult.NotFound;
        if (!CanManage(ws)) return WorkspaceMutationResult.Forbidden;

        ws.IsDeleted = true;
        ws.DeletedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return WorkspaceMutationResult.Success;
    }

    public async Task<WorkspaceMutationResult> RestoreAsync(Guid id, CancellationToken ct)
    {
        var ws = await db.Workspaces.IgnoreQueryFilters().FirstOrDefaultAsync(w => w.Id == id, ct);
        if (ws is null || !ws.IsDeleted) return WorkspaceMutationResult.NotFound;
        if (!CanManage(ws)) return WorkspaceMutationResult.Forbidden;
        if (ws.DeletedAt is { } deletedAt && DateTimeOffset.UtcNow - deletedAt > RetentionWindow)
            return WorkspaceMutationResult.RetentionExpired;

        ws.IsDeleted = false;
        ws.DeletedAt = null;
        await db.SaveChangesAsync(ct);
        return WorkspaceMutationResult.Success;
    }

    public async Task<WorkspaceMutationResult> PurgeAsync(Guid id, CancellationToken ct)
    {
        if (!IsAdmin) return WorkspaceMutationResult.Forbidden;

        var ws = await db.Workspaces.IgnoreQueryFilters().FirstOrDefaultAsync(w => w.Id == id, ct);
        if (ws is null) return WorkspaceMutationResult.NotFound;

        await PurgeWorkspaceRowsAsync(id, ct);
        await db.Workspaces.IgnoreQueryFilters().Where(w => w.Id == id).ExecuteDeleteAsync(ct);
        return WorkspaceMutationResult.Success;
    }

    public async Task<int> PurgeExpiredAsync(TimeSpan retention, CancellationToken ct)
    {
        var cutoff = DateTimeOffset.UtcNow - retention;
        var expired = await db.Workspaces.IgnoreQueryFilters()
            .Where(w => w.IsDeleted && w.DeletedAt != null && w.DeletedAt < cutoff)
            .Select(w => w.Id)
            .ToListAsync(ct);

        foreach (var id in expired)
        {
            await PurgeWorkspaceRowsAsync(id, ct);
            await db.Workspaces.IgnoreQueryFilters().Where(w => w.Id == id).ExecuteDeleteAsync(ct);
        }

        return expired.Count;
    }

    /// <summary>Bulk-delete every scoped row belonging to a workspace, across all scoped entity types.</summary>
    private async Task PurgeWorkspaceRowsAsync(Guid workspaceId, CancellationToken ct)
    {
        foreach (var type in ScopedTypes.Value)
        {
            await (Task)PurgeScopedMethod
                .MakeGenericMethod(type)
                .Invoke(this, [workspaceId, ct])!;
        }
    }

    private static readonly System.Reflection.MethodInfo PurgeScopedMethod =
        typeof(WorkspaceService).GetMethod(nameof(PurgeScopedAsync),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

    private Task PurgeScopedAsync<T>(Guid workspaceId, CancellationToken ct) where T : class, IWorkspaceScoped =>
        db.Set<T>().IgnoreQueryFilters().Where(e => e.WorkspaceId == workspaceId).ExecuteDeleteAsync(ct);

    /// <summary>Any workspace owner, or an Admin, may soft-delete/restore.</summary>
    private bool CanManage(Workspace ws) =>
        IsAdmin || (ws.OwnerUserId is not null && ws.OwnerUserId == CurrentUserKey);

    private static WorkspaceDto Map(Workspace w)
    {
        int? daysUntilPurge = w is { IsDeleted: true, DeletedAt: { } deletedAt }
            ? Math.Max(0, (int)Math.Ceiling((RetentionWindow - (DateTimeOffset.UtcNow - deletedAt)).TotalDays))
            : null;

        return new WorkspaceDto(
            w.Id, w.Name, w.Key, w.Description, w.Color, w.Status.ToString(),
            w.OwnerUserId, w.OwnerName, w.IsDeleted, w.DeletedAt, daysUntilPurge,
            w.CreatedAt, w.CreatedBy, w.UpdatedAt, w.UpdatedBy);
    }
}
