using Microsoft.EntityFrameworkCore;
using ProductOs.Application.Abstractions;
using ProductOs.Domain.Entities;
using ProductOs.Infrastructure.Persistence;

namespace ProductOs.Infrastructure.Repositories;

/// <summary>EF Core implementation of the cross-cutting store (links, history, people, OKRs).</summary>
public sealed class ProductOsStore(ProductOsDbContext db) : IProductOsStore
{
    public async Task<IReadOnlyList<Link>> LinksForAsync(string entityType, Guid entityId, CancellationToken ct) =>
        await db.Links
            .Where(l => (l.FromType == entityType && l.FromId == entityId)
                     || (l.ToType == entityType && l.ToId == entityId))
            .ToListAsync(ct);

    public async Task<Link> AddLinkAsync(Link link, CancellationToken ct)
    {
        db.Links.Add(link);
        await db.SaveChangesAsync(ct);
        return link;
    }

    public async Task<bool> RemoveLinkAsync(Guid linkId, CancellationToken ct)
    {
        var link = await db.Links.FirstOrDefaultAsync(l => l.Id == linkId, ct);
        if (link is null) return false;
        link.IsDeleted = true;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<ChangeEvent>> HistoryForAsync(string entityType, Guid entityId, CancellationToken ct) =>
        await db.ChangeEvents
            .Where(c => c.EntityType == entityType && c.EntityId == entityId)
            .OrderByDescending(c => c.ChangedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Person>> PeopleAsync(bool includeInactive, CancellationToken ct) =>
        await db.People
            .Where(p => includeInactive || p.IsActive)
            .OrderBy(p => p.DisplayName)
            .ToListAsync(ct);

    public async Task<Person?> PersonAsync(Guid id, CancellationToken ct) =>
        await db.People.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<Person> AddPersonAsync(Person person, CancellationToken ct)
    {
        db.People.Add(person);
        await db.SaveChangesAsync(ct);
        return person;
    }

    public async Task<Person?> UpdatePersonAsync(Guid id, Action<Person> apply, CancellationToken ct)
    {
        var person = await db.People.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (person is null) return null;
        apply(person);
        await db.SaveChangesAsync(ct);
        return person;
    }

    public async Task<bool> SoftDeletePersonAsync(Guid id, CancellationToken ct)
    {
        var person = await db.People.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (person is null) return false;
        person.IsDeleted = true;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<Objective>> ObjectivesWithKeyResultsAsync(CancellationToken ct) =>
        await db.Objectives
            .Include(o => o.KeyResults)
            .OrderBy(o => o.Title)
            .ToListAsync(ct);

    public async Task<Objective?> ObjectiveAsync(Guid id, CancellationToken ct) =>
        await db.Objectives.FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task<KeyResult?> KeyResultAsync(Guid id, CancellationToken ct)
    {
        var kr = await db.KeyResults.FirstOrDefaultAsync(k => k.Id == id, ct);
        if (kr is null || !await ObjectiveInScopeAsync(kr.ObjectiveId, ct)) return null;
        return kr;
    }

    public async Task<KeyResult> AddKeyResultAsync(KeyResult keyResult, CancellationToken ct)
    {
        db.KeyResults.Add(keyResult);
        await db.SaveChangesAsync(ct);
        return keyResult;
    }

    public async Task<KeyResult?> UpdateKeyResultAsync(Guid id, Action<KeyResult> apply, CancellationToken ct)
    {
        var kr = await db.KeyResults.FirstOrDefaultAsync(k => k.Id == id, ct);
        if (kr is null || !await ObjectiveInScopeAsync(kr.ObjectiveId, ct)) return null;
        apply(kr);
        await db.SaveChangesAsync(ct);
        return kr;
    }

    public async Task<bool> SoftDeleteKeyResultAsync(Guid id, CancellationToken ct)
    {
        var kr = await db.KeyResults.FirstOrDefaultAsync(k => k.Id == id, ct);
        if (kr is null || !await ObjectiveInScopeAsync(kr.ObjectiveId, ct)) return false;
        kr.IsDeleted = true;
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>
    /// Key results are not workspace-scoped themselves; scope is enforced through their parent
    /// objective. Objectives carry the active-workspace query filter, so this returns false for
    /// any key result whose objective lives in another workspace — blocking cross-workspace edits.
    /// </summary>
    private async Task<bool> ObjectiveInScopeAsync(Guid objectiveId, CancellationToken ct) =>
        await db.Objectives.AnyAsync(o => o.Id == objectiveId, ct);
}
