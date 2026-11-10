using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace ProductOs.Api.Auth;

/// <summary>
/// Configures local identity simulation or JWT bearer authentication. Startup fails closed
/// when no scheme is configured, when the local scheme is used outside a trusted environment,
/// or when a bearer scheme lacks an audience.
/// </summary>
public static class AuthenticationSetup
{
    public static IServiceCollection AddProductOsAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment,
        out IReadOnlyList<string> activeSchemes)
    {
        var schemes = new List<string>();

        var devEnabled = configuration.GetValue("Auth:EnableDevScheme", false);
        if (devEnabled && !IsLocalEnvironment(environment))
            throw new InvalidOperationException("Local authentication is only available in Local, Development, or Testing.");

        var entra = configuration.GetSection("Auth:Entra");
        var okta = configuration.GetSection("Auth:Okta");
        var entraAuthority = ResolveAuthority(entra);
        var oktaAuthority = okta["Authority"];
        var entraEnabled = !string.IsNullOrWhiteSpace(entraAuthority);
        var oktaEnabled = !string.IsNullOrWhiteSpace(oktaAuthority);

        if (devEnabled && (entraEnabled || oktaEnabled))
            throw new InvalidOperationException("Local authentication and JWT bearer authentication cannot be enabled together.");
        if (entraEnabled && string.IsNullOrWhiteSpace(entra["Audience"]))
            throw new InvalidOperationException("Auth:Entra:Audience is required when Entra authentication is configured.");
        if (oktaEnabled && string.IsNullOrWhiteSpace(okta["Audience"]))
            throw new InvalidOperationException("Auth:Okta:Audience is required when Okta authentication is configured.");

        if (entraEnabled) schemes.Add(AuthConstants.EntraScheme);
        if (oktaEnabled) schemes.Add(AuthConstants.OktaScheme);
        if (devEnabled) schemes.Add(AuthConstants.DevScheme);

        if (schemes.Count == 0)
        {
            throw new InvalidOperationException(
                "No authentication scheme is configured. Set Auth:EnableDevScheme=true for local " +
                "development, or configure Auth:Entra (Authority/TenantId + Audience) and/or " +
                "Auth:Okta (Authority + Audience).");
        }

        var authBuilder = services.AddAuthentication(schemes[0]);

        if (devEnabled)
        {
            authBuilder.AddScheme<AuthenticationSchemeOptions, DevAuthenticationHandler>(
                AuthConstants.DevScheme, _ => { });
        }

        if (entraEnabled)
        {
            authBuilder.AddJwtBearer(AuthConstants.EntraScheme, options =>
                ConfigureJwtBearer(options, entra, entraAuthority!, defaultRoleClaim: "roles"));
        }

        if (oktaEnabled)
        {
            authBuilder.AddJwtBearer(AuthConstants.OktaScheme, options =>
                ConfigureJwtBearer(options, okta, oktaAuthority!, defaultRoleClaim: "groups"));
        }

        activeSchemes = schemes;
        return services;
    }

    public static bool IsLocalEnvironment(IWebHostEnvironment environment) =>
        environment.IsDevelopment() || environment.IsEnvironment("Local") || environment.IsEnvironment("Testing");

    /// <summary>Entra accepts either an explicit Authority or a TenantId we expand to the v2.0 authority.</summary>
    private static string? ResolveAuthority(IConfigurationSection entra)
    {
        var authority = entra["Authority"];
        if (!string.IsNullOrWhiteSpace(authority)) return authority;

        var tenantId = entra["TenantId"];
        return string.IsNullOrWhiteSpace(tenantId)
            ? null
            : $"https://login.microsoftonline.com/{tenantId}/v2.0";
    }

    private static void ConfigureJwtBearer(
        JwtBearerOptions options, IConfigurationSection section, string authority, string defaultRoleClaim)
    {
        options.Authority = authority;
        options.RequireHttpsMetadata = section.GetValue("RequireHttpsMetadata", true);

        options.Audience = section["Audience"];

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            RoleClaimType = section["RoleClaim"] ?? defaultRoleClaim,
            NameClaimType = section["NameClaim"] ?? "name",
        };
    }
}
