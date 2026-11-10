using ProductOs.Application.Abstractions;
using ProductOs.Application.Models;
using ProductOs.Domain.Common;

namespace ProductOs.UnitTests.Fakes;

/// <summary>
/// In-memory <see cref="IRegisterRepository"/> for unit tests. Only <see cref="AllAsync"/> is
/// exercised by <c>GapScanner</c>; the write/query members throw so a test that accidentally
/// relies on them fails loudly rather than silently passing.
/// </summary>
public sealed class FakeRegisterRepository(params BaseEntity[] entities) : IRegisterRepository
{
    private readonly List<BaseEntity> _entities = entities.ToList();

    public Task<IReadOnlyList<object>> AllAsync(Type entityType, bool includeDeleted, CancellationToken ct)
    {
        IReadOnlyList<object> rows = _entities
            .Where(e => entityType.IsInstanceOfType(e))
            .Where(e => includeDeleted || !e.IsDeleted)
            .Cast<object>()
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<(IReadOnlyList<object> Items, int Total)> ListAsync(Type entityType, RegisterQuery query, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<object?> GetAsync(Type entityType, Guid id, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task AddAsync(BaseEntity entity, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<object?> UpdateAsync(Type entityType, Guid id, Action<object> apply, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<bool> SoftDeleteAsync(Type entityType, Guid id, CancellationToken ct) =>
        throw new NotSupportedException();
}
