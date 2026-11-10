namespace ProductOs.Application.Models;

/// <summary>Kind of gap detected (§5.4).</summary>
public enum GapKind
{
    /// <summary>A [Gap]-marked required field is empty.</summary>
    MissingRequired,
    /// <summary>A field still contains a workbook-style marker token, e.g. "[assign]".</summary>
    OpenMarker
}

/// <summary>One open item in the Gap Report — the digital successor to the workbook's [assign]/[confirm] tags.</summary>
public sealed class GapItem
{
    public required string RegisterSlug { get; init; }
    public required string RegisterName { get; init; }
    public required int Layer { get; init; }
    public required Guid EntityId { get; init; }
    public required string EntityLabel { get; init; }
    public required string Field { get; init; }
    public required GapKind Kind { get; init; }
    public string? Hint { get; init; }
    /// <summary>For OpenMarker, the raw marker text found, e.g. "[set baseline]".</summary>
    public string? Marker { get; init; }
}
