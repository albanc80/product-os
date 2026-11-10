namespace ProductOs.Domain.Common;

/// <summary>
/// Base for every persisted entity. Carries the audit + soft-delete fields the
/// specification requires on all records (§7): id, created/updated by/at, isDeleted.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>Soft delete flag. Hard delete is disabled by default (FR-R9).</summary>
    public bool IsDeleted { get; set; }
}
