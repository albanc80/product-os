using System.ComponentModel.DataAnnotations;
using ProductOs.Domain.Common;

namespace ProductOs.Domain.Entities;

/// <summary>Layer 3 — a delivery Commitment (§4.8).</summary>
[Register("commitments", "Commitments", 3, "Delivery")]
public class Commitment : ScopedEntity, IRegisterEntity
{
    [Required, MaxLength(300)]
    public string Title { get; set; } = "";

    public string? Outcome { get; set; }

    public CommitmentStatus Status { get; set; } = CommitmentStatus.Proposed;

    [Gap("set a target date")]
    public DateTimeOffset? TargetDate { get; set; }

    public Guid? RoadmapItemId { get; set; }

    [Gap("assign a delivery owner")]
    public Guid? OwnerId { get; set; }

    [MaxLength(500)]
    public string? ExternalRef { get; set; }
}

/// <summary>Layer 3 — Roadmap item on the Now / Next / Later board (§4.9).</summary>
[Register("roadmap-items", "Product Roadmap", 3, "Delivery")]
public class RoadmapItem : ScopedEntity, IRegisterEntity
{
    [Required, MaxLength(300)]
    public string Title { get; set; } = "";

    public string? Outcome { get; set; }

    public Horizon Horizon { get; set; } = Horizon.Next;

    [MaxLength(60)]
    public string? Status { get; set; }

    /// <summary>Linked Layer-1 objective — a roadmap item with no OKR is flagged by the consistency linter.</summary>
    public Guid? ObjectiveId { get; set; }

    public Guid? ComponentId { get; set; }

    [Gap("assign a roadmap-item owner")]
    public Guid? OwnerId { get; set; }

    [MaxLength(500)]
    public string? ExternalRef { get; set; }

    public int SortOrder { get; set; }
}

/// <summary>Layer 3 — a Story Map grouping activities/steps for a component or release (§4.10).</summary>
public class StoryMap : ScopedEntity
{
    [Required, MaxLength(300)]
    public string Title { get; set; } = "";

    public Guid? ComponentId { get; set; }

    public List<StoryActivity> Activities { get; set; } = new();
}

public class StoryActivity : BaseEntity
{
    public Guid StoryMapId { get; set; }
    public int Seq { get; set; }

    [Required, MaxLength(300)]
    public string Title { get; set; } = "";

    public List<StoryStep> Steps { get; set; } = new();
}

public class StoryStep : BaseEntity
{
    public Guid StoryActivityId { get; set; }
    public int Seq { get; set; }

    [Required, MaxLength(300)]
    public string Title { get; set; } = "";

    [MaxLength(30)]
    public string? Release { get; set; }
}

/// <summary>Layer 3 — Definition of Done criterion, the release checklist template (§4.11).</summary>
[Register("dod-criteria", "Definition of Done", 3, "Delivery")]
public class DoDCriterion : ScopedEntity, IRegisterEntity
{
    [Required, MaxLength(300)]
    public string Criterion { get; set; } = "";

    [MaxLength(120)]
    public string? Category { get; set; }

    public string? Guidance { get; set; }

    public bool IsMandatory { get; set; } = true;

    public int SortOrder { get; set; }
}

/// <summary>Layer 3/4 — Source-of-Truth matrix entry: one authoritative system per data domain (§4.12, Principle #1).</summary>
[Register("source-of-truth", "Source of Truth", 4, "Governance")]
public class SourceOfTruthEntry : ScopedEntity, IRegisterEntity
{
    [Required, MaxLength(200)]
    public string DataDomain { get; set; } = "";

    [Gap("name the single authoritative system")]
    [MaxLength(200)]
    public string? AuthoritativeSystem { get; set; }

    /// <summary>The component that is the system of record for this domain.</summary>
    public Guid? SystemOfRecordComponentId { get; set; }

    public string? DownstreamConsumers { get; set; }

    [Gap("assign a data-domain owner")]
    public Guid? OwnerId { get; set; }

    public string? Notes { get; set; }
}
