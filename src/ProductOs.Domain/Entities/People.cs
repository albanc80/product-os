using System.ComponentModel.DataAnnotations;
using ProductOs.Domain.Common;

namespace ProductOs.Domain.Entities;

/// <summary>
/// Directory-backed person (§5.1). Ownership fields across the app reference a
/// <see cref="Person"/> by id, never free text — this is what makes the RACI real.
/// </summary>
public class Person : BaseEntity
{
    /// <summary>Entra ID object id when resolved from the directory; null for unresolved roster entries.</summary>
    public string? EntraObjectId { get; set; }

    [Required, MaxLength(200)]
    public string DisplayName { get; set; } = "";

    [MaxLength(256)]
    public string? Email { get; set; }

    [MaxLength(200)]
    public string? Title { get; set; }

    public Guid? ManagerId { get; set; }

    /// <summary>Suggested area from the source roster ("[confirm]" until verified).</summary>
    [MaxLength(400)]
    public string? SuggestedArea { get; set; }

    public bool IsActive { get; set; } = true;
}

public class Team : BaseEntity
{
    [Required, MaxLength(200)]
    public string Name { get; set; } = "";

    public List<TeamMember> Members { get; set; } = new();
}

public class TeamMember : BaseEntity
{
    public Guid TeamId { get; set; }
    public Guid PersonId { get; set; }

    [MaxLength(120)]
    public string? RoleOnTeam { get; set; }
}
