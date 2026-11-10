namespace ProductOs.Application.Models;

/// <summary>Query options for a register list request (paging, sort, filter). §4.1 FR-R2/R3.</summary>
public sealed class RegisterQuery
{
    public int Skip { get; init; }
    public int Take { get; init; } = 50;

    /// <summary>Property name to sort by (whitelisted against the entity's fields); defaults to CreatedAt.</summary>
    public string? Sort { get; init; }
    public bool Desc { get; init; } = true;

    /// <summary>Free-text filter applied across the entity's string fields.</summary>
    public string? Search { get; init; }

    public bool IncludeDeleted { get; init; }
}

public sealed class PagedResult<T>
{
    public required IReadOnlyList<T> Items { get; init; }
    public int Total { get; init; }
    public int Skip { get; init; }
    public int Take { get; init; }
}
