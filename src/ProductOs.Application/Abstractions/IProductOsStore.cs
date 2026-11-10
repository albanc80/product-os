using ProductOs.Domain.Common;
using ProductOs.Domain.Entities;

namespace ProductOs.Application.Abstractions;

/// <summary>
/// Focused data access for the cross-cutting concerns that aren't plain registers:
/// the link graph (§5.2), history (§5.7), people/owner lookups, and OKR rollups.
/// Kept as one intentionally small facade to avoid interface sprawl for the MVP.
/// </summary>
public interface IProductOsStore
{
    // Links (typed relationship graph)
    Task<IReadOnlyList<Link>> LinksForAsync(string entityType, Guid entityId, CancellationToken ct);
    Task<Link> AddLinkAsync(Link link, CancellationToken ct);
    Task<bool> RemoveLinkAsync(Guid linkId, CancellationToken ct);

    // History (audit trail)
    Task<IReadOnlyList<ChangeEvent>> HistoryForAsync(string entityType, Guid entityId, CancellationToken ct);

    // People (owner directory)
    Task<IReadOnlyList<Person>> PeopleAsync(bool includeInactive, CancellationToken ct);
    Task<Person?> PersonAsync(Guid id, CancellationToken ct);
    Task<Person> AddPersonAsync(Person person, CancellationToken ct);
    Task<Person?> UpdatePersonAsync(Guid id, Action<Person> apply, CancellationToken ct);
    Task<bool> SoftDeletePersonAsync(Guid id, CancellationToken ct);

    // OKR rollup (objectives with their key results)
    Task<IReadOnlyList<Objective>> ObjectivesWithKeyResultsAsync(CancellationToken ct);
    Task<Objective?> ObjectiveAsync(Guid id, CancellationToken ct);

    // Key results (child collection of an objective, managed via dedicated endpoints)
    Task<KeyResult?> KeyResultAsync(Guid id, CancellationToken ct);
    Task<KeyResult> AddKeyResultAsync(KeyResult keyResult, CancellationToken ct);
    Task<KeyResult?> UpdateKeyResultAsync(Guid id, Action<KeyResult> apply, CancellationToken ct);
    Task<bool> SoftDeleteKeyResultAsync(Guid id, CancellationToken ct);
}
