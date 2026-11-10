namespace ProductOs.Api.Auth;

/// <summary>
/// Role and policy names for RBAC (§11). Four roles map to three capability policies plus an
/// admin gate. Roles are additive: Admin ⊇ Editor ⊇ Contributor ⊇ Viewer.
/// </summary>
public static class AuthConstants
{
    public const string DevScheme = "Dev";

    /// <summary>Microsoft Entra ID JWT bearer scheme (config-gated, see Auth:Entra).</summary>
    public const string EntraScheme = "Entra";

    /// <summary>Okta JWT bearer scheme (config-gated, see Auth:Okta).</summary>
    public const string OktaScheme = "Okta";

    public static class Roles
    {
        public const string Admin = "Admin";
        public const string Editor = "Editor";
        public const string Contributor = "Contributor";
        public const string Viewer = "Viewer";
    }

    public static class Policies
    {
        /// <summary>Any authenticated user can read.</summary>
        public const string Read = "read";
        /// <summary>Create/update register records.</summary>
        public const string Write = "write";
        /// <summary>Soft-delete register records.</summary>
        public const string Delete = "delete";
        /// <summary>Administrative actions (people, imports, config).</summary>
        public const string Admin = "admin";
    }
}
