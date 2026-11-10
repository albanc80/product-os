using System.ComponentModel.DataAnnotations;
using ProductOs.Domain.Common;

namespace ProductOs.Domain.Entities;

/// <summary>
/// A versioned narrative document (§4.3): Vision, Strategy, Principles narrative,
/// Migration Playbook. Registers are grids; these are rich-text/Markdown bodies.
/// </summary>
public class NarrativeDoc : ScopedEntity
{
    /// <summary>Module key, e.g. "vision", "strategy", "playbook".</summary>
    [Required, MaxLength(60)]
    public string Module { get; set; } = "";

    [Required, MaxLength(300)]
    public string Title { get; set; } = "";

    public string BodyMarkdown { get; set; } = "";

    public PublishState PublishState { get; set; } = PublishState.Draft;

    public DateTimeOffset? LastReviewedAt { get; set; }
    public DateTimeOffset? NextReviewAt { get; set; }
    public Guid? ReviewerId { get; set; }

    public List<NarrativeDocVersion> Versions { get; set; } = new();
}

public class NarrativeDocVersion : BaseEntity
{
    public Guid DocId { get; set; }
    public int VersionNo { get; set; }
    public string BodyMarkdown { get; set; } = "";
    public Guid? SavedById { get; set; }
    public DateTimeOffset SavedAt { get; set; }
}
