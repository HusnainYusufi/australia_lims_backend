using Microsoft.IdentityModel.Tokens;

namespace PracticePlatform.Infrastructure.Auth;

/// <summary>
/// Single source of the JWT signing key and issuer/audience values so token
/// issuance and validation can never drift apart. The key material comes from
/// configuration (a managed secret store in every non-development
/// environment); Development without a configured key gets an ephemeral one,
/// regenerated per process (NFR-SEC-02).
/// </summary>
public sealed class JwtSigningKeyProvider(byte[] keyBytes, string issuer, string audience)
{
    public SymmetricSecurityKey Key { get; } = new(keyBytes);

    public string Issuer { get; } = issuer;

    public string Audience { get; } = audience;
}
