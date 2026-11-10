using System.ComponentModel.DataAnnotations;
using ProductOs.Domain.Common;

namespace ProductOs.Domain.Entities;

/// <summary>Layer 2 — Opportunity Assessment, the 4-question discovery gate (§4.4).</summary>
[Register("opportunities", "Opportunity Assessments", 2, "Discovery")]
public class OpportunityAssessment : ScopedEntity, IRegisterEntity
{
    [Required, MaxLength(300)]
    public string Title { get; set; } = "";

    /// <summary>Q1 — What problem, for whom?</summary>
    [Gap("answer: what problem, and for whom?")]
    public string? ProblemStatement { get; set; }

    /// <summary>Q2 — Why us, why now?</summary>
    [Gap("answer: why us, why now?")]
    public string? WhyUsWhyNow { get; set; }

    /// <summary>Q3 — How do we win / what's the wedge?</summary>
    [Gap("answer: how do we win?")]
    public string? HowWeWin { get; set; }

    /// <summary>Q4 — What has to be true?</summary>
    [Gap("answer: what has to be true?")]
    public string? WhatHasToBeTrue { get; set; }

    public OpportunityDecision Decision { get; set; } = OpportunityDecision.Assess;

    [Gap("assign an opportunity owner")]
    public Guid? OwnerId { get; set; }

    /// <summary>Linked Layer-1 objective this opportunity advances.</summary>
    public Guid? ObjectiveId { get; set; }
}

/// <summary>Layer 2 — Prototype / experiment tracked toward a market-fit step (§4.5).</summary>
[Register("prototypes", "Prototypes", 2, "Discovery")]
public class Prototype : ScopedEntity, IRegisterEntity
{
    [Required, MaxLength(300)]
    public string Name { get; set; } = "";

    public PrototypeType Type { get; set; } = PrototypeType.Feasibility;

    public string? Hypothesis { get; set; }

    public string? Result { get; set; }

    [MaxLength(60)]
    public string? Status { get; set; }

    public Guid? OpportunityId { get; set; }

    [Gap("assign a prototype owner")]
    public Guid? OwnerId { get; set; }
}

/// <summary>Layer 2 — Reference-customer program entry (§4.6).</summary>
[Register("reference-customers", "Reference Customers", 2, "Discovery")]
public class ReferenceCustomer : ScopedEntity, IRegisterEntity
{
    [Gap("name the target reference customer")]
    [MaxLength(200)]
    public string? Name { get; set; }

    [MaxLength(200)]
    public string? Segment { get; set; }

    public ReferenceCustomerStatus Status { get; set; } = ReferenceCustomerStatus.Target;

    public string? Notes { get; set; }

    [Gap("assign a relationship owner")]
    public Guid? OwnerId { get; set; }

    [MaxLength(200)]
    public string? ProductFocus { get; set; }
}

/// <summary>Layer 2 — Discovery backlog item feeding delivery (§4.7).</summary>
[Register("backlog-items", "Discovery Backlog", 2, "Discovery")]
public class BacklogItem : ScopedEntity, IRegisterEntity
{
    [Required, MaxLength(300)]
    public string Title { get; set; } = "";

    public string? Description { get; set; }

    [MaxLength(30)]
    public string? Priority { get; set; }

    [MaxLength(60)]
    public string? Status { get; set; }

    public Guid? OpportunityId { get; set; }

    /// <summary>External delivery reference (GitHub issue / Azure Boards work item URL). §5A integrate-don't-duplicate.</summary>
    [MaxLength(500)]
    public string? ExternalRef { get; set; }

    public Guid? OwnerId { get; set; }
}
