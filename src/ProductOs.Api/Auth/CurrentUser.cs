using System.Security.Claims;
using ProductOs.Application.Abstractions;

namespace ProductOs.Api.Auth;

/// <summary>Resolves <see cref="ICurrentUser"/> from the ambient <see cref="HttpContext"/>.</summary>
public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public string? UserId => Principal?.FindFirstValue(ClaimTypes.NameIdentifier);

    public string? Name => Principal?.FindFirstValue(ClaimTypes.Name) ?? UserId;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

    public IReadOnlyCollection<string> Roles =>
        Principal?.FindAll(ClaimTypes.Role).Select(c => c.Value).ToArray() ?? [];
}
