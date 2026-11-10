namespace ProductOs.Application.Models;

using System.Text.Json.Serialization;

/// <summary>Describes a register (from <c>[Register]</c>) for the module inventory and SPA nav (§3).</summary>
public sealed class RegisterDescriptor
{
    public required string Slug { get; init; }
    public required string DisplayName { get; init; }
    public required int Layer { get; init; }
    public required string Module { get; init; }

    /// <summary>Runtime routing target for the generic register pipeline. Internal only — never serialized to the API contract.</summary>
    [JsonIgnore]
    public Type ClrType { get; init; } = default!;

    /// <summary>CLR entity type name (e.g. <c>Component</c>). Serialized so the SPA can address the audit-history endpoint (§5.7).</summary>
    public string EntityType => ClrType?.Name ?? string.Empty;

    public required IReadOnlyList<FieldDescriptor> Fields { get; init; }
}

/// <summary>A single field's metadata, driving the config-driven grid/detail forms in the SPA.</summary>
public sealed class FieldDescriptor
{
    public required string Name { get; init; }
    public required string ClrType { get; init; }
    public bool IsRequired { get; init; }
    public bool IsGap { get; init; }
    public string? GapHint { get; init; }
    public bool IsOwnerRef { get; init; }
    public string[]? EnumValues { get; init; }
}
