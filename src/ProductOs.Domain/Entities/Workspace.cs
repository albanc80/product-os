using System.ComponentModel.DataAnnotations;
using ProductOs.Domain.Common;

namespace ProductOs.Domain.Entities;

/// <summary>
/// A top-level Workspace — the container a product manager creates per product/portfolio. Every
/// workspace-scoped register (OKRs, Components, Roadmap, Decisions, …) belongs to exactly one
/// Workspace; People/Teams are shared across all workspaces. Deletion is soft with a 30-day
/// retention window (<see cref="DeletedAt"/> drives the purge); Admins may hard-delete immediately.
/// </summary>
public class Workspace : BaseEntity
{
    [Required, MaxLength(120)]
    public string Name { get; set; } = "";

    /// <summary>Short human key shown in the switcher (e.g. "PORTAL"). Optional, derived from Name when absent.</summary>
    [MaxLength(20)]
    public string? Key { get; set; }

    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>Accent colour for the switcher/badge (hex). Optional; the UI falls back to the brand colour.</summary>
    [MaxLength(9)]
    public string? Color { get; set; }

    public WorkspaceStatus Status { get; set; } = WorkspaceStatus.Active;

    /// <summary>
    /// Owner identity (the creating user's id/name from the auth token). "Any role can delete their
    /// OWN workspace" is enforced by comparing this to the current user; Admins bypass the check.
    /// </summary>
    [MaxLength(256)]
    public string? OwnerUserId { get; set; }

    [MaxLength(200)]
    public string? OwnerName { get; set; }

    /// <summary>When the workspace was soft-deleted. Cleared on restore; drives the 30-day purge.</summary>
    public DateTimeOffset? DeletedAt { get; set; }
}

public enum WorkspaceStatus
{
    Active,
    Archived
}
