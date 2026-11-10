namespace ProductOs.Domain.Common;

/// <summary>
/// Declares register metadata used to drive the module inventory (§3), API routing,
/// and the four-layer navigation in the SPA — defined once on the entity so the
/// module list stays in sync with the domain model.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public sealed class RegisterAttribute : Attribute
{
    public RegisterAttribute(string slug, string displayName, int layer, string module)
    {
        Slug = slug;
        DisplayName = displayName;
        Layer = layer;
        Module = module;
    }

    /// <summary>URL slug, e.g. "adrs" → /api/adrs.</summary>
    public string Slug { get; }

    /// <summary>Human-facing register name, e.g. "ADR Log".</summary>
    public string DisplayName { get; }

    /// <summary>Product OS layer 1–4.</summary>
    public int Layer { get; }

    /// <summary>Module grouping, e.g. "Governance".</summary>
    public string Module { get; }
}
