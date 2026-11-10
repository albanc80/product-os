using System.ComponentModel.DataAnnotations;
using ProductOs.Domain.Common;

namespace ProductOs.Domain.Entities;

/// <summary>Layer 1 — Product Principles register (§4.2).</summary>
[Register("principles", "Product Principles", 1, "Principles")]
public class Principle : ScopedEntity, IRegisterEntity
{
    [Required, MaxLength(400)]
    public string Statement { get; set; } = "";

    public string? Rationale { get; set; }

    public PrincipleCategory Category { get; set; } = PrincipleCategory.Product;

    public string? Examples { get; set; }

    public PrincipleStatus Status { get; set; } = PrincipleStatus.Active;

    public int SortOrder { get; set; }
}

/// <summary>Layer 1 — OKR Objective (§4.2). Key results hang off this.</summary>
[Register("objectives", "OKRs", 1, "OKRs")]
public class Objective : ScopedEntity, IRegisterEntity
{
    [Required, MaxLength(300)]
    public string Title { get; set; } = "";

    public string? Description { get; set; }

    [Gap("set the timeframe, e.g. 2026 H2")]
    [MaxLength(60)]
    public string? Timeframe { get; set; }

    [Gap("assign an objective owner")]
    public Guid? OwnerId { get; set; }

    public OkrStatus Status { get; set; } = OkrStatus.NotStarted;

    public List<KeyResult> KeyResults { get; set; } = new();
}

/// <summary>Layer 1 — Key Result under an <see cref="Objective"/>.</summary>
public class KeyResult : BaseEntity
{
    public Guid ObjectiveId { get; set; }

    [Required, MaxLength(400)]
    public string Description { get; set; } = "";

    [Gap("set a baseline")]
    [MaxLength(120)]
    public string? Baseline { get; set; }

    [Gap("set a target")]
    [MaxLength(120)]
    public string? Target { get; set; }

    [MaxLength(120)]
    public string? Current { get; set; }

    [MaxLength(40)]
    public string? Unit { get; set; }

    [MaxLength(200)]
    public string? LinkedOutcome { get; set; }

    [Gap("assign a key-result owner")]
    public Guid? OwnerId { get; set; }

    public OkrStatus Status { get; set; } = OkrStatus.NotStarted;
}

/// <summary>Layer 1 — an ordered product/market-fit step under the Strategy doc (§4.3).</summary>
public class MarketFitStep : BaseEntity
{
    public Guid StrategyDocId { get; set; }
    public int Seq { get; set; }

    [Required, MaxLength(400)]
    public string Description { get; set; } = "";

    [MaxLength(200)]
    public string? TargetMarket { get; set; }

    [MaxLength(60)]
    public string? Status { get; set; }
}
