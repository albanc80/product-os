using System.ComponentModel.DataAnnotations;
using ProductOs.Domain.Common;

namespace ProductOs.Domain.Entities;

/// <summary>Layer 4 — Stakeholder register (§4.13).</summary>
[Register("stakeholders", "Stakeholders", 4, "Governance")]
public class Stakeholder : ScopedEntity, IRegisterEntity
{
    [Required, MaxLength(200)]
    public string Name { get; set; } = "";

    public StakeholderType Type { get; set; } = StakeholderType.Business;

    [MaxLength(200)]
    public string? Role { get; set; }

    [MaxLength(120)]
    public string? Interest { get; set; }

    [MaxLength(120)]
    public string? Influence { get; set; }

    public Guid? PersonId { get; set; }

    public string? Notes { get; set; }
}

/// <summary>Layer 4 — Decision Log entry for non-architecture decisions (§4.14).</summary>
[Register("decisions", "Decision Log", 4, "Governance")]
public class Decision : ScopedEntity, IRegisterEntity
{
    [MaxLength(40)]
    public string? Code { get; set; }

    [Required, MaxLength(300)]
    public string Title { get; set; } = "";

    public DecisionType Type { get; set; } = DecisionType.Scope;

    public string? Context { get; set; }

    [Gap("record the decision made")]
    public string? DecisionMade { get; set; }

    public string? Consequences { get; set; }

    public DecisionStatus Status { get; set; } = DecisionStatus.Proposed;

    [Gap("record who decided")]
    public Guid? DecidedById { get; set; }

    public DateTimeOffset? DecidedOn { get; set; }
}

/// <summary>Layer 4 — Architecture Decision Record (§4.15). Self-referencing via links.</summary>
[Register("adrs", "ADR Log", 4, "Governance")]
public class Adr : ScopedEntity, IRegisterEntity
{
    [MaxLength(40)]
    public string? Code { get; set; }

    [Required, MaxLength(300)]
    public string Title { get; set; } = "";

    public AdrStatus Status { get; set; } = AdrStatus.Proposed;

    public string? Context { get; set; }

    [Gap("record the architecture decision")]
    public string? DecisionMade { get; set; }

    public string? Consequences { get; set; }

    public DateTimeOffset? DecidedOn { get; set; }

    public Guid? OwnerId { get; set; }
}

/// <summary>
/// Layer 4 — a Component: the products/systems being built and tracked
/// (for example, a customer portal, a reporting service, or a delivery workstream).
/// This is the primary object a PM watches on the portfolio dashboard.
/// </summary>
[Register("components", "Components", 4, "Governance")]
public class Component : ScopedEntity, IRegisterEntity
{
    [Required, MaxLength(200)]
    public string Name { get; set; } = "";

    public string? Description { get; set; }

    [MaxLength(120)]
    public string? Stack { get; set; }

    [MaxLength(60)]
    public string? ModernizationStage { get; set; }

    [MaxLength(60)]
    public string? Status { get; set; }

    /// <summary>Person accountable for the component.</summary>
    [Gap("assign an accountable owner")]
    public Guid? OwnerId { get; set; }

    [Gap("assign a backup owner")]
    public Guid? BackupOwnerId { get; set; }

    [MaxLength(500)]
    public string? RepositoryUrl { get; set; }

    /// <summary>
    /// Link to the delivery tool's work item (GitHub issue/project URL, Azure Boards work-item URL,
    /// or external ID). Integrate, don't duplicate (§5A / Principle #1): the board stays the master;
    /// ProductOS references it so a PM can jump from a component to its live delivery work.
    /// </summary>
    [MaxLength(500)]
    public string? WorkItemRef { get; set; }
}

/// <summary>
/// Layer 4 — RACI-lite ownership assignment tying a component/artifact to Primary + Backup
/// people (§4.17). Missing Primary/Backup is the headline gap.
/// </summary>
[Register("ownership", "Ownership (RACI)", 4, "Governance")]
public class OwnershipAssignment : ScopedEntity, IRegisterEntity
{
    [Required, MaxLength(200)]
    public string Area { get; set; } = "";

    public Guid? ComponentId { get; set; }

    [Gap("assign a primary owner")]
    public Guid? PrimaryOwnerId { get; set; }

    [Gap("assign a backup owner")]
    public Guid? BackupOwnerId { get; set; }

    /// <summary>Consulted SMEs — free text for MVP; normalized to a join table in Phase 2 (see PENDING-REVIEW).</summary>
    public string? Consulted { get; set; }

    /// <summary>Informed parties — free text for MVP.</summary>
    public string? Informed { get; set; }

    [MaxLength(60)]
    public string? Cadence { get; set; }
}

/// <summary>Layer 4 — link to a system/user document that lives elsewhere (§4.18, §5A don't re-host).</summary>
[Register("doc-links", "Documentation", 4, "Governance")]
public class DocLink : ScopedEntity, IRegisterEntity
{
    [Required, MaxLength(300)]
    public string Title { get; set; } = "";

    public DocKind Kind { get; set; } = DocKind.System;

    [Gap("add the document URL")]
    [MaxLength(1000)]
    public string? Url { get; set; }

    public Guid? ComponentId { get; set; }

    public Guid? OwnerId { get; set; }
}

/// <summary>Layer 4 — Lessons Learned register (§4.19).</summary>
[Register("lessons", "Lessons Learned", 4, "Governance")]
public class Lesson : ScopedEntity, IRegisterEntity
{
    [Required, MaxLength(300)]
    public string Title { get; set; } = "";

    public string? Context { get; set; }

    public string? WhatHappened { get; set; }

    [Gap("record the action to take")]
    public string? Action { get; set; }

    public LessonStatus Status { get; set; } = LessonStatus.Open;

    public Guid? OwnerId { get; set; }

    /// <summary>DoD criterion this lesson drove into the checklist, if any.</summary>
    public Guid? DoDCriterionId { get; set; }
}
