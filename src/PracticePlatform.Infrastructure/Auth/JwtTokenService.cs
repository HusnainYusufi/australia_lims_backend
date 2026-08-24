using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PracticePlatform.Application.Abstractions;
using PracticePlatform.Application.Auth;

namespace PracticePlatform.Infrastructure.Auth;

/// <summary>Issues the short-lived access JWTs described in DD-001 §4. The session id claim ties every token to a revocable server-side session.</summary>
internal sealed class JwtTokenService(
    JwtSigningKeyProvider keyProvider,
    IOptions<AuthOptions> authOptions,
    IClock clock) : ITokenService
{
    public AccessToken CreateAccessToken(TokenSubject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);

        var now = clock.UtcNow;
        var expires = now.AddMinutes(authOptions.Value.AccessTokenMinutes);

        var claims = new Dictionary<string, object>
        {
            [JwtRegisteredClaimNames.Sub] = subject.SubjectId.ToString(),
            [JwtRegisteredClaimNames.Jti] = Guid.CreateVersion7().ToString("N"),
            [JwtRegisteredClaimNames.Email] = subject.Email,
            [JwtRegisteredClaimNames.Name] = subject.DisplayName,
            [AuthClaims.SessionId] = subject.SessionId.ToString(),
            [AuthClaims.Scope] = subject.Scope,
        };

        if (subject.TenantId is { } tenantId)
        {
            claims[AuthClaims.TenantId] = tenantId.ToString();
        }

        if (subject.MustChangePassword)
        {
            claims[AuthClaims.MustChangePassword] = "true";
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = keyProvider.Issuer,
            Audience = keyProvider.Audience,
            Claims = claims,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = new SigningCredentials(keyProvider.Key, SecurityAlgorithms.HmacSha256),
        };

        var handler = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false };
        return new AccessToken(handler.CreateToken(descriptor), expires);
    }
}
