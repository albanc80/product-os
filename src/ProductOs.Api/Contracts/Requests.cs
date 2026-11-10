using ProductOs.Domain.Common;

namespace ProductOs.Api.Contracts;

/// <summary>Request to create a typed link between two records (§5.2).</summary>
public sealed record CreateLinkRequest(
    string FromType,
    Guid FromId,
    string ToType,
    Guid ToId,
    LinkType Type,
    string? Note);

/// <summary>Request to add a person to the owner directory (§5.1).</summary>
public sealed record CreatePersonRequest(
    string DisplayName,
    string? Email,
    string? Title,
    string? SuggestedArea,
    Guid? ManagerId = null);

/// <summary>Request to update a person in the owner directory (§5.1).</summary>
public sealed record UpdatePersonRequest(
    string DisplayName,
    string? Email,
    string? Title,
    string? SuggestedArea,
    Guid? ManagerId,
    bool IsActive);

/// <summary>Create/update payload for a key result under an objective (§4.2).</summary>
public sealed record KeyResultRequest(
    string Description,
    string? Baseline,
    string? Target,
    string? Current,
    string? Unit,
    string? LinkedOutcome,
    Guid? OwnerId,
    OkrStatus Status);
