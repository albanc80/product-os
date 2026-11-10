using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace ProductOs.Api.Auth;

/// <summary>
/// Identity simulation for a trusted local installation. The client explicitly supplies the
/// user and roles in <c>X-Dev-User</c> and <c>X-Dev-Roles</c>.
/// </summary>
public sealed class DevAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var user = Request.Headers["X-Dev-User"].FirstOrDefault()?.Trim();
        var rolesHeader = Request.Headers["X-Dev-Roles"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(rolesHeader))
            return Task.FromResult(AuthenticateResult.NoResult());

        var roles = rolesHeader
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (roles.Length == 0 || roles.Any(role => role is not
            (AuthConstants.Roles.Admin or AuthConstants.Roles.Editor or
             AuthConstants.Roles.Contributor or AuthConstants.Roles.Viewer)))
            return Task.FromResult(AuthenticateResult.Fail("Invalid local role."));

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user),
            new(ClaimTypes.Name, user)
        };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

        var identity = new ClaimsIdentity(claims, AuthConstants.DevScheme);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, AuthConstants.DevScheme);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
