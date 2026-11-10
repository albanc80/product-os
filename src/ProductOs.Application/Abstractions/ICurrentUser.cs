namespace ProductOs.Application.Abstractions;

/// <summary>Ambient identity of the caller, used to stamp audit fields (§5.7).</summary>
public interface ICurrentUser
{
    string? UserId { get; }
    string? Name { get; }
    bool IsAuthenticated { get; }
    IReadOnlyCollection<string> Roles { get; }
}
