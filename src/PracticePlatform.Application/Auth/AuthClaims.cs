namespace PracticePlatform.Application.Auth;

/// <summary>Claim types and scope values carried by our access tokens (DD-001 §4).</summary>
public static class AuthClaims
{
    public const string SessionId = "sid";
    public const string TenantId = "tenant_id";
    public const string Scope = "scope";

    /// <summary>Present (value "true") while the account must change its password; restricts the API surface.</summary>
    public const string MustChangePassword = "pwd_change";
}

public static class AuthScopes
{
    public const string Tenant = "tenant";
    public const string Platform = "platform";
}
