using ProductOs.Application.Models;
using ProductOs.Domain.Common;

namespace ProductOs.Application.Abstractions;

/// <summary>
/// Data-access facade for register entities (the Repository layer, §6). Works by runtime
/// <see cref="Type"/> so the single generic register pattern can serve all ~16 registers.
/// All reads exclude soft-deleted rows unless explicitly included.
/// </summary>
public interface IRegisterRepository
{
    Task<(IReadOnlyList<object> Items, int Total)> ListAsync(Type entityType, RegisterQuery query, CancellationToken ct);

    Task<object?> GetAsync(Type entityType, Guid id, CancellationToken ct);

    /// <summary>All rows of a type (for gap scanning / search); excludes soft-deleted unless requested.</summary>
    Task<IReadOnlyList<object>> AllAsync(Type entityType, bool includeDeleted, CancellationToken ct);

    Task AddAsync(BaseEntity entity, CancellationToken ct);

    /// <summary>Loads the tracked entity, invokes <paramref name="apply"/> to mutate it, then saves. Returns the updated entity or null if not found.</summary>
    Task<object?> UpdateAsync(Type entityType, Guid id, Action<object> apply, CancellationToken ct);

    /// <summary>Soft-deletes (IsDeleted = true). Returns false if not found.</summary>
    Task<bool> SoftDeleteAsync(Type entityType, Guid id, CancellationToken ct);
}
