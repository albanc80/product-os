using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using ProductOs.Application.Abstractions;
using ProductOs.Application.Models;
using ProductOs.Application.Registers;
using ProductOs.Domain.Common;
using ProductOs.Infrastructure.Persistence;

namespace ProductOs.Infrastructure.Repositories;

/// <summary>
/// EF Core data access for register entities (Repository layer, §6). Uses a small amount of
/// cached reflection to reach the strongly-typed <c>DbSet&lt;T&gt;</c> so one implementation
/// serves every register. All heavy lifting stays typed inside the generic helpers.
/// </summary>
public sealed class RegisterRepository(ProductOsDbContext db, IWorkspaceContext workspace) : IRegisterRepository
{
    private static readonly ConcurrentDictionary<Type, MethodInfo> ListCache = new();
    private static readonly ConcurrentDictionary<Type, MethodInfo> GetCache = new();
    private static readonly ConcurrentDictionary<Type, MethodInfo> AllCache = new();
    private static readonly ConcurrentDictionary<Type, MethodInfo> UpdateCache = new();
    private static readonly ConcurrentDictionary<Type, MethodInfo> DeleteCache = new();

    private static readonly MethodInfo ListDef = Method(nameof(ListTypedAsync));
    private static readonly MethodInfo GetDef = Method(nameof(GetTypedAsync));
    private static readonly MethodInfo AllDef = Method(nameof(AllTypedAsync));
    private static readonly MethodInfo UpdateDef = Method(nameof(UpdateTypedAsync));
    private static readonly MethodInfo DeleteDef = Method(nameof(DeleteTypedAsync));

    public Task<(IReadOnlyList<object> Items, int Total)> ListAsync(Type entityType, RegisterQuery query, CancellationToken ct) =>
        (Task<(IReadOnlyList<object>, int)>)Closed(ListCache, ListDef, entityType).Invoke(this, [query, ct])!;

    public Task<object?> GetAsync(Type entityType, Guid id, CancellationToken ct) =>
        (Task<object?>)Closed(GetCache, GetDef, entityType).Invoke(this, [id, ct])!;

    public Task<IReadOnlyList<object>> AllAsync(Type entityType, bool includeDeleted, CancellationToken ct) =>
        (Task<IReadOnlyList<object>>)Closed(AllCache, AllDef, entityType).Invoke(this, [includeDeleted, ct])!;

    public async Task AddAsync(BaseEntity entity, CancellationToken ct)
    {
        db.Add(entity);
        await db.SaveChangesAsync(ct);
    }

    public Task<object?> UpdateAsync(Type entityType, Guid id, Action<object> apply, CancellationToken ct) =>
        (Task<object?>)Closed(UpdateCache, UpdateDef, entityType).Invoke(this, [id, apply, ct])!;

    public Task<bool> SoftDeleteAsync(Type entityType, Guid id, CancellationToken ct) =>
        (Task<bool>)Closed(DeleteCache, DeleteDef, entityType).Invoke(this, [id, ct])!;

    // ---- typed helpers (all real work happens here) ----

    private async Task<(IReadOnlyList<object>, int)> ListTypedAsync<T>(RegisterQuery q, CancellationToken ct) where T : BaseEntity
    {
        var query = Query<T>(q.IncludeDeleted);

        // Small registers → correct in-memory text filter when a search term is supplied.
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var all = await query.ToListAsync(ct);
            var filtered = all
                .Where(e => EntityReflection.StringFields(e).Any(f =>
                    f.Value.Contains(q.Search, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            var ordered = OrderInMemory(filtered, q);
            var pageItems = ordered.Skip(q.Skip).Take(Clamp(q.Take)).Cast<object>().ToList();
            return (pageItems, filtered.Count);
        }

        var total = await query.CountAsync(ct);
        var items = await Order(query, q).Skip(q.Skip).Take(Clamp(q.Take)).ToListAsync(ct);
        return (items.Cast<object>().ToList(), total);
    }

    private async Task<object?> GetTypedAsync<T>(Guid id, CancellationToken ct) where T : BaseEntity =>
        await db.Set<T>().FirstOrDefaultAsync(e => e.Id == id, ct);

    private async Task<IReadOnlyList<object>> AllTypedAsync<T>(bool includeDeleted, CancellationToken ct) where T : BaseEntity
    {
        var list = await Query<T>(includeDeleted).ToListAsync(ct);
        return list.Cast<object>().ToList();
    }

    private IQueryable<T> Query<T>(bool includeDeleted) where T : BaseEntity
    {
        if (!includeDeleted)
            return db.Set<T>();

        var query = db.Set<T>().IgnoreQueryFilters();
        if (workspace.ActiveWorkspaceId is { } id && typeof(IWorkspaceScoped).IsAssignableFrom(typeof(T)))
            return query.Where(entity => EF.Property<Guid>(entity, nameof(IWorkspaceScoped.WorkspaceId)) == id);

        return query;
    }

    private async Task<object?> UpdateTypedAsync<T>(Guid id, Action<object> apply, CancellationToken ct) where T : BaseEntity
    {
        var entity = await db.Set<T>().FirstOrDefaultAsync(e => e.Id == id, ct);
        if (entity is null) return null;
        apply(entity);
        entity.Id = id; // guard against payload overwriting the key
        await db.SaveChangesAsync(ct);
        return entity;
    }

    private async Task<bool> DeleteTypedAsync<T>(Guid id, CancellationToken ct) where T : BaseEntity
    {
        var entity = await db.Set<T>().FirstOrDefaultAsync(e => e.Id == id, ct);
        if (entity is null) return false;
        entity.IsDeleted = true;
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static IQueryable<T> Order<T>(IQueryable<T> q, RegisterQuery query) where T : BaseEntity
    {
        var prop = ResolveSortProp<T>(query.Sort);
        if (prop is null)
            return query.Desc ? q.OrderByDescending(e => e.CreatedAt) : q.OrderBy(e => e.CreatedAt);

        return query.Desc
            ? q.OrderByDescending(e => EF.Property<object>(e, prop))
            : q.OrderBy(e => EF.Property<object>(e, prop));
    }

    private static IEnumerable<T> OrderInMemory<T>(IEnumerable<T> items, RegisterQuery query) where T : BaseEntity
    {
        var name = ResolveSortProp<T>(query.Sort);
        if (name is null)
            return query.Desc ? items.OrderByDescending(e => e.CreatedAt) : items.OrderBy(e => e.CreatedAt);

        var prop = typeof(T).GetProperty(name)!;
        return query.Desc
            ? items.OrderByDescending(e => prop.GetValue(e))
            : items.OrderBy(e => prop.GetValue(e));
    }

    private static string? ResolveSortProp<T>(string? sort)
    {
        if (string.IsNullOrWhiteSpace(sort)) return null;
        var prop = typeof(T).GetProperty(sort,
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
        return prop?.Name;
    }

    private static int Clamp(int take) => Math.Clamp(take, 1, 500);

    private static MethodInfo Method(string name) =>
        typeof(RegisterRepository).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static MethodInfo Closed(ConcurrentDictionary<Type, MethodInfo> cache, MethodInfo def, Type t) =>
        cache.GetOrAdd(t, type => def.MakeGenericMethod(type));
}
