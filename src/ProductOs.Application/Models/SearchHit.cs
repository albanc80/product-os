namespace ProductOs.Application.Models;

/// <summary>A hit from cross-register search (§5.3).</summary>
public sealed class SearchHit
{
    public required string RegisterSlug { get; init; }
    public required string RegisterName { get; init; }
    public required int Layer { get; init; }
    public required Guid EntityId { get; init; }
    public required string Title { get; init; }
    public string? Snippet { get; init; }
}
