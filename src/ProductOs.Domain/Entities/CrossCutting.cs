using System.ComponentModel.DataAnnotations;
using ProductOs.Domain.Common;

namespace ProductOs.Domain.Entities;

/// <summary>Cross-cutting — a tag applied to any record (§5.1).</summary>
public class Tag : BaseEntity
{
    [Required, MaxLength(80)]
    public string Name { get; set; } = "";

    [MaxLength(20)]
    public string? Color { get; set; }
}

public class TaggedItem : BaseEntity
{
    public Guid TagId { get; set; }

    /// <summary>Register slug of the tagged entity, e.g. "components".</summary>
    [Required, MaxLength(60)]
    public string EntityType { get; set; } = "";

    public Guid EntityId { get; set; }
}

/// <summary>
/// Cross-cutting — the typed relationship engine (§5.2). A link is directional:
/// (FromType,FromId) --Type--> (ToType,ToId). This is the connective tissue that
/// turns flat registers into a knowledge graph.
/// </summary>
public class Link : BaseEntity
{
    [Required, MaxLength(60)]
    public string FromType { get; set; } = "";
    public Guid FromId { get; set; }

    [Required, MaxLength(60)]
    public string ToType { get; set; } = "";
    public Guid ToId { get; set; }

    public LinkType Type { get; set; } = LinkType.RelatesTo;

    [MaxLength(300)]
    public string? Note { get; set; }
}

/// <summary>Cross-cutting — a comment thread entry on any record (§5.1).</summary>
public class Comment : BaseEntity
{
    [Required, MaxLength(60)]
    public string EntityType { get; set; } = "";
    public Guid EntityId { get; set; }

    [Required]
    public string Body { get; set; } = "";

    public Guid? ParentCommentId { get; set; }
}

/// <summary>Cross-cutting — metadata for an uploaded attachment (§5.1). Bytes live in blob storage; only metadata here.</summary>
public class Attachment : BaseEntity
{
    [Required, MaxLength(60)]
    public string EntityType { get; set; } = "";
    public Guid EntityId { get; set; }

    [Required, MaxLength(400)]
    public string FileName { get; set; } = "";

    [MaxLength(120)]
    public string? ContentType { get; set; }

    public long SizeBytes { get; set; }

    [MaxLength(1000)]
    public string? StorageUrl { get; set; }
}

/// <summary>
/// Cross-cutting — immutable audit record written by the SaveChanges interceptor (§5.7).
/// One row per changed entity per save, with a field-level before/after diff.
/// </summary>
public class ChangeEvent : BaseEntity
{
    [Required, MaxLength(60)]
    public string EntityType { get; set; } = "";
    public Guid EntityId { get; set; }

    /// <summary>Added | Modified | Deleted.</summary>
    [Required, MaxLength(20)]
    public string Action { get; set; } = "";

    /// <summary>JSON array of { field, from, to } — the changed properties only.</summary>
    public string? ChangesJson { get; set; }

    [MaxLength(256)]
    public string? ChangedBy { get; set; }

    public DateTimeOffset ChangedAt { get; set; }
}

/// <summary>
/// Cross-cutting — operating-rhythm review record (§5.5). Each artifact/register has a
/// cadence and keeper; a Review captures a completed or due review so stale artifacts surface.
/// </summary>
public class Review : BaseEntity
{
    /// <summary>Register slug or module the review applies to.</summary>
    [Required, MaxLength(60)]
    public string Scope { get; set; } = "";

    public Guid? ReviewerId { get; set; }

    [MaxLength(60)]
    public string? Cadence { get; set; }

    public DateTimeOffset? LastReviewedAt { get; set; }
    public DateTimeOffset? NextDueAt { get; set; }

    public ReviewStatus Status { get; set; } = ReviewStatus.Ok;

    public string? Notes { get; set; }
}
