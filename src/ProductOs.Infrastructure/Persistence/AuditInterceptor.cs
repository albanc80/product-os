using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ProductOs.Application.Abstractions;
using ProductOs.Domain.Common;
using ProductOs.Domain.Entities;

namespace ProductOs.Infrastructure.Persistence;

/// <summary>
/// Stamps created/updated audit fields and writes an immutable <see cref="ChangeEvent"/> per
/// changed entity with a field-level before/after diff (§5.7). Runs inside the same transaction
/// as the save, so the audit trail can never drift from the data.
/// </summary>
public sealed class AuditInterceptor(ICurrentUser currentUser, IWorkspaceContext workspace) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        if (eventData.Context is not null)
            Apply(eventData.Context);
        return base.SavingChangesAsync(eventData, result, ct);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
            Apply(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    private void Apply(DbContext context)
    {
        var now = DateTimeOffset.UtcNow;
        var user = currentUser.Name ?? currentUser.UserId ?? "system";

        // Snapshot first — we add ChangeEvents below and must not audit those.
        var entries = context.ChangeTracker.Entries<BaseEntity>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Where(e => e.Entity is not ChangeEvent)
            .ToList();

        var events = new List<ChangeEvent>();

        foreach (var entry in entries)
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = now;
                    entry.Entity.CreatedBy = user;
                    // Stamp the active workspace on newly-created scoped rows when the caller didn't
                    // set one explicitly, so a single choke point keeps every register in-workspace.
                    if (entry.Entity is IWorkspaceScoped scoped
                        && scoped.WorkspaceId == Guid.Empty
                        && workspace.ActiveWorkspaceId is { } activeId)
                    {
                        scoped.WorkspaceId = activeId;
                    }
                    events.Add(Event(entry, "Added", user, now, AddedChanges(entry)));
                    break;

                case EntityState.Modified:
                    entry.Entity.UpdatedAt = now;
                    entry.Entity.UpdatedBy = user;
                    var diff = ModifiedChanges(entry);
                    var action = entry.Entity.IsDeleted ? "Deleted" : "Modified";
                    events.Add(Event(entry, action, user, now, diff));
                    break;

                case EntityState.Deleted:
                    // Hard delete is disabled elsewhere; capture it defensively if it ever occurs.
                    events.Add(Event(entry, "Deleted", user, now, null));
                    break;
            }
        }

        if (events.Count > 0)
            context.Set<ChangeEvent>().AddRange(events);
    }

    private static ChangeEvent Event(EntityEntry<BaseEntity> entry, string action, string user, DateTimeOffset now, string? changesJson) => new()
    {
        Id = Guid.NewGuid(),
        EntityType = entry.Entity.GetType().Name,
        EntityId = entry.Entity.Id,
        Action = action,
        ChangesJson = changesJson,
        ChangedBy = user,
        ChangedAt = now,
        CreatedAt = now,
        CreatedBy = user
    };

    private static string? ModifiedChanges(EntityEntry<BaseEntity> entry)
    {
        var changes = new List<object>();
        foreach (var prop in entry.Properties)
        {
            if (!prop.IsModified) continue;
            if (prop.Metadata.Name is nameof(BaseEntity.UpdatedAt) or nameof(BaseEntity.UpdatedBy)) continue;
            if (Equals(prop.OriginalValue, prop.CurrentValue)) continue;

            changes.Add(new { field = prop.Metadata.Name, from = prop.OriginalValue, to = prop.CurrentValue });
        }
        return changes.Count == 0 ? null : JsonSerializer.Serialize(changes);
    }

    private static string? AddedChanges(EntityEntry<BaseEntity> entry)
    {
        var values = entry.Properties
            .Where(p => p.Metadata.Name is not (nameof(BaseEntity.CreatedAt) or nameof(BaseEntity.CreatedBy)))
            .Where(p => p.CurrentValue is not null)
            .ToDictionary(p => p.Metadata.Name, p => p.CurrentValue);
        return values.Count == 0 ? null : JsonSerializer.Serialize(values);
    }
}
