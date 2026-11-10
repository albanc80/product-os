namespace ProductOs.Domain.Common;

/// <summary>
/// Marks a field as required-for-completeness. An empty value flags the record as
/// "incomplete" and surfaces it in the Gap Report (FR-R8, §5.4) — the digital
/// successor to the workbook's [assign] / [confirm] markers.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public sealed class GapAttribute : Attribute
{
    public GapAttribute(string? hint = null) => Hint = hint;

    /// <summary>Optional guidance shown in the gap report, e.g. "assign a primary owner".</summary>
    public string? Hint { get; }
}
