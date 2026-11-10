namespace ProductOs.Application.Assistant;

/// <summary>Severity of a consistency-linter finding (§5.5 feature #4).</summary>
public enum LintSeverity
{
    /// <summary>Advisory — a soft inconsistency worth noting.</summary>
    Info,
    /// <summary>Should be fixed — breaks a soft rule or leaves a governance gap.</summary>
    Warning,
    /// <summary>Violates a hard principle (e.g. a second source of truth) — fix required.</summary>
    Error
}

/// <summary>
/// One relational/cross-entity inconsistency found by the <see cref="IConsistencyLinter"/>.
/// Complements the field-level <c>GapItem</c>: gaps are single empty fields; lint findings are
/// broken links and principle violations across records.
/// </summary>
public sealed class LintFinding
{
    /// <summary>Stable rule id, e.g. "R1-roadmap-no-okr".</summary>
    public required string Rule { get; init; }
    public required LintSeverity Severity { get; init; }
    public required string RegisterSlug { get; init; }
    public required string RegisterName { get; init; }
    public required Guid EntityId { get; init; }
    public required string EntityLabel { get; init; }
    public required string Message { get; init; }
    /// <summary>Actionable next step.</summary>
    public string? Hint { get; init; }
}

/// <summary>A grounded source the assistant used to answer, surfaced to the user for verification.</summary>
public sealed class AssistantCitation
{
    /// <summary>Register/source kind, e.g. "ADR", "Principle", "Source of Truth".</summary>
    public required string Kind { get; init; }
    /// <summary>Human label, e.g. the ADR title or principle statement.</summary>
    public required string Label { get; init; }
    /// <summary>Slug/code reference the UI can deep-link on, e.g. "adrs" or "ADR-007".</summary>
    public required string Reference { get; init; }
}

/// <summary>The assistant's answer to a grounded question (§5.5 feature #1, read-only, human-in-the-loop).</summary>
public sealed class AssistantAnswer
{
    public required string Answer { get; init; }
    public IReadOnlyList<AssistantCitation> Citations { get; init; } = [];
    /// <summary>True when a live model produced the answer; false for the disabled/fallback path.</summary>
    public bool Grounded { get; init; }
}

/// <summary>
/// Optional per-request tuning for a grounded ask, set from the client Settings surface.
/// Both are nullable so existing callers keep the server defaults; implementations clamp them to
/// safe ranges (Temperature 0–1, MaxOutputTokens 128–4000). Endpoint/deployment/key stay
/// server-side secrets and are never accepted from the client.
/// </summary>
public sealed class AskOverrides
{
    /// <summary>Sampling temperature 0–1 (lower = more precise, higher = more creative).</summary>
    public float? Temperature { get; init; }

    /// <summary>Response length budget in output tokens.</summary>
    public int? MaxOutputTokens { get; init; }
}

/// <summary>Whether the AI assistant is wired to a live model, for the status endpoint + UI banner.</summary>
public sealed class AssistantStatus
{
    public required bool Configured { get; init; }
    public required string Provider { get; init; }
    public string? Model { get; init; }
    public required string Message { get; init; }
}

/// <summary>One retrieved corpus item the assistant grounds on (principle, ADR, SoT entry, decision, …).</summary>
public sealed class GroundingItem
{
    public required string Kind { get; init; }
    public required string Label { get; init; }
    public required string Reference { get; init; }
    public required string Text { get; init; }

    public AssistantCitation ToCitation() => new() { Kind = Kind, Label = Label, Reference = Reference };
}

/// <summary>The grounding corpus assembled from the ProductOS database for a question.</summary>
public sealed class GroundingCorpus
{
    public IReadOnlyList<GroundingItem> Items { get; init; } = [];
    public bool IsEmpty => Items.Count == 0;
}
