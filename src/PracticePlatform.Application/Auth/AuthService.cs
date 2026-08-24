using FluentValidation;
using Microsoft.AspNetCore.Identity;
using PracticePlatform.Application.Abstractions;
using PracticePlatform.Application.Common;
using PracticePlatform.Domain.Auditing;
using PracticePlatform.Domain.Identity;
using PracticePlatform.Domain.Tenancy;

namespace PracticePlatform.Application.Auth;

/// <summary>
/// Authentication orchestration (DD-001 §4). Uses ASP.NET Core Identity's
/// UserManager for credential verification and lockout bookkeeping over our
/// own stores; sessions and tokens are platform services. Every failure path
/// throws the same <see cref="AuthenticationFailedException"/> so responses
/// are uniform, and every outcome is audited.
/// </summary>
public sealed class AuthService(
    UserManager<User> userManager,
    UserManager<PlatformOperator> operatorManager,
    IPasswordHasher<User> passwordHasher,
    IIdentityRepository identityRepository,
    ITenantContextSetter tenantContextSetter,
    ISessionService sessionService,
    ITokenService tokenService,
    IAuditWriter auditWriter,
    IClock clock,
    IValidator<LoginRequest> loginValidator,
    IValidator<RefreshRequest> refreshValidator,
    IValidator<ChangePasswordRequest> changePasswordValidator)
{
    private const string AuthenticationEntityType = "Authentication";

    // Verified against when no account matches, so a missing account costs the
    // same wall-clock time as a wrong password (anti-enumeration, DD-001 §5).
    private static string? _timingDummyHash;

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await loginValidator.ValidateAndThrowAsync(request, cancellationToken);

        return string.IsNullOrWhiteSpace(request.TenantCode)
            ? await LoginOperatorAsync(request, cancellationToken)
            : await LoginTenantUserAsync(request, cancellationToken);
    }

    public async Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await refreshValidator.ValidateAndThrowAsync(request, cancellationToken);

        var result = await sessionService.RefreshAsync(request.RefreshToken, cancellationToken);
        if (result.Status != RefreshStatus.Rotated || result.Subject is null || result.Ticket is null)
        {
            throw new AuthenticationFailedException();
        }

        var subject = result.Subject;
        if (subject.Type == SessionSubjectType.TenantUser)
        {
            tenantContextSetter.SetTenant(subject.TenantId!.Value);
            var user = await identityRepository.FindUserByIdAsync(subject.Id, cancellationToken);
            if (user is null || user.Status != UserStatus.Active)
            {
                await sessionService.RevokeAsync(result.Ticket.SessionId, SessionRevocationReason.Admin, cancellationToken);
                throw new AuthenticationFailedException();
            }

            return BuildResponse(user, result.Ticket, AuthScopes.Tenant, subject.TenantId);
        }
        else
        {
            var op = await identityRepository.FindOperatorByIdAsync(subject.Id, cancellationToken);
            if (op is null || op.Status != UserStatus.Active)
            {
                await sessionService.RevokeAsync(result.Ticket.SessionId, SessionRevocationReason.Admin, cancellationToken);
                throw new AuthenticationFailedException();
            }

            return BuildResponse(op, result.Ticket, AuthScopes.Platform, tenantId: null);
        }
    }

    public async Task LogoutAsync(Guid sessionId, Guid subjectId, Guid? tenantId, CancellationToken cancellationToken = default)
    {
        await sessionService.RevokeAsync(sessionId, SessionRevocationReason.Logout, cancellationToken);
        await auditWriter.WriteAsync(
            AuditActions.Logout,
            AuthenticationEntityType,
            subjectId.ToString(),
            new { sessionId },
            tenantId ?? Guid.Empty,
            subjectId,
            cancellationToken);
    }

    public async Task ChangePasswordAsync(
        SessionSubjectType subjectType,
        Guid subjectId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await changePasswordValidator.ValidateAndThrowAsync(request, cancellationToken);

        Guid tenantBucket;
        if (subjectType == SessionSubjectType.TenantUser)
        {
            var user = await identityRepository.FindUserByIdAsync(subjectId, cancellationToken)
                ?? throw new AuthenticationFailedException();
            await ChangePasswordCoreAsync(userManager, user, request, cancellationToken);
            tenantBucket = user.TenantId;
        }
        else
        {
            var op = await identityRepository.FindOperatorByIdAsync(subjectId, cancellationToken)
                ?? throw new AuthenticationFailedException();
            await ChangePasswordCoreAsync(operatorManager, op, request, cancellationToken);
            tenantBucket = Guid.Empty;
        }

        // Credentials changed: every session for the subject dies, including the
        // current one — the client re-authenticates with the new password.
        await sessionService.RevokeAllForSubjectAsync(subjectType, subjectId, SessionRevocationReason.PasswordChanged, cancellationToken);
        await auditWriter.WriteAsync(
            AuditActions.PasswordChanged,
            AuthenticationEntityType,
            subjectId.ToString(),
            payload: null,
            tenantBucket,
            subjectId,
            cancellationToken);
    }

    private async Task<AuthResponse> LoginTenantUserAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var tenantCode = request.TenantCode!.Trim().ToLowerInvariant();
        var tenant = await identityRepository.FindTenantByCodeAsync(tenantCode, cancellationToken);
        if (tenant is null || tenant.Status != TenantStatus.Active)
        {
            EqualiseTiming(request.Password);
            await AuditLoginFailedAsync(Guid.Empty, actor: null, new { tenantCode, reason = "tenant" }, cancellationToken);
            throw new AuthenticationFailedException();
        }

        // From here every query runs inside the tenant boundary.
        tenantContextSetter.SetTenant(tenant.Id);

        var user = await identityRepository.FindUserByNormalizedEmailAsync(Normalize(request.Email), cancellationToken);
        if (user is null)
        {
            EqualiseTiming(request.Password);
            await AuditLoginFailedAsync(tenant.Id, actor: null, new { reason = "unknown-account" }, cancellationToken);
            throw new AuthenticationFailedException();
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            await AuditLoginFailedAsync(tenant.Id, user.Id, new { reason = "locked" }, cancellationToken);
            throw new AuthenticationFailedException();
        }

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            await userManager.AccessFailedAsync(user);
            if (await userManager.IsLockedOutAsync(user))
            {
                await auditWriter.WriteAsync(
                    AuditActions.Lockout, AuthenticationEntityType, user.Id.ToString(),
                    new { failedAttempts = user.FailedLoginAttempts }, tenant.Id, user.Id, cancellationToken);
            }

            await AuditLoginFailedAsync(tenant.Id, user.Id, new { reason = "password" }, cancellationToken);
            throw new AuthenticationFailedException();
        }

        if (user.Status != UserStatus.Active)
        {
            await AuditLoginFailedAsync(tenant.Id, user.Id, new { reason = "disabled" }, cancellationToken);
            throw new AuthenticationFailedException();
        }

        await userManager.ResetAccessFailedCountAsync(user);

        var ticket = await sessionService.CreateAsync(
            new SessionSubject(SessionSubjectType.TenantUser, user.Id, tenant.Id), cancellationToken);
        await auditWriter.WriteAsync(
            AuditActions.Login, AuthenticationEntityType, user.Id.ToString(),
            new { sessionId = ticket.SessionId }, tenant.Id, user.Id, cancellationToken);

        return BuildResponse(user, ticket, AuthScopes.Tenant, tenant.Id);
    }

    private async Task<AuthResponse> LoginOperatorAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var op = await identityRepository.FindOperatorByNormalizedEmailAsync(Normalize(request.Email), cancellationToken);
        if (op is null)
        {
            EqualiseTiming(request.Password);
            await AuditLoginFailedAsync(Guid.Empty, actor: null, new { reason = "unknown-account", scope = AuthScopes.Platform }, cancellationToken);
            throw new AuthenticationFailedException();
        }

        if (await operatorManager.IsLockedOutAsync(op))
        {
            await AuditLoginFailedAsync(Guid.Empty, op.Id, new { reason = "locked", scope = AuthScopes.Platform }, cancellationToken);
            throw new AuthenticationFailedException();
        }

        if (!await operatorManager.CheckPasswordAsync(op, request.Password))
        {
            await operatorManager.AccessFailedAsync(op);
            if (await operatorManager.IsLockedOutAsync(op))
            {
                await auditWriter.WriteAsync(
                    AuditActions.Lockout, AuthenticationEntityType, op.Id.ToString(),
                    new { failedAttempts = op.FailedLoginAttempts, scope = AuthScopes.Platform }, Guid.Empty, op.Id, cancellationToken);
            }

            await AuditLoginFailedAsync(Guid.Empty, op.Id, new { reason = "password", scope = AuthScopes.Platform }, cancellationToken);
            throw new AuthenticationFailedException();
        }

        if (op.Status != UserStatus.Active)
        {
            await AuditLoginFailedAsync(Guid.Empty, op.Id, new { reason = "disabled", scope = AuthScopes.Platform }, cancellationToken);
            throw new AuthenticationFailedException();
        }

        await operatorManager.ResetAccessFailedCountAsync(op);

        var ticket = await sessionService.CreateAsync(
            new SessionSubject(SessionSubjectType.PlatformOperator, op.Id, TenantId: null), cancellationToken);
        await auditWriter.WriteAsync(
            AuditActions.Login, AuthenticationEntityType, op.Id.ToString(),
            new { sessionId = ticket.SessionId, scope = AuthScopes.Platform }, Guid.Empty, op.Id, cancellationToken);

        return BuildResponse(op, ticket, AuthScopes.Platform, tenantId: null);
    }

    private async Task ChangePasswordCoreAsync<TAccount>(
        UserManager<TAccount> manager,
        TAccount account,
        ChangePasswordRequest request,
        CancellationToken cancellationToken)
        where TAccount : class, ICredentialAccount
    {
        var result = await manager.ChangePasswordAsync(account, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
            {
                throw new AuthenticationFailedException();
            }

            throw new ValidationException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        account.MustChangePassword = false;
        account.PasswordChangedAtUtc = clock.UtcNow;
        await manager.UpdateAsync(account);
    }

    private AuthResponse BuildResponse(ICredentialAccount account, SessionTicket ticket, string scope, Guid? tenantId)
    {
        var (givenName, familyName) = account switch
        {
            User u => (u.GivenName, u.FamilyName),
            PlatformOperator o => (o.GivenName, o.FamilyName),
            _ => (string.Empty, string.Empty),
        };

        var access = tokenService.CreateAccessToken(new TokenSubject(
            account.Id,
            ticket.SessionId,
            tenantId,
            scope,
            account.MustChangePassword,
            account.Email,
            $"{givenName} {familyName}".Trim()));

        return new AuthResponse(
            access.Token,
            access.ExpiresAtUtc,
            ticket.RefreshToken,
            account.MustChangePassword,
            new AuthUserInfo(account.Id, account.Email, givenName, familyName, scope, tenantId));
    }

    private Task AuditLoginFailedAsync(Guid tenantBucket, Guid? actor, object payload, CancellationToken cancellationToken)
        => auditWriter.WriteAsync(AuditActions.LoginFailed, AuthenticationEntityType, actor?.ToString(), payload, tenantBucket, actor, cancellationToken);

    private void EqualiseTiming(string password)
    {
        var dummy = new User { Email = "timing@invalid.local", GivenName = "-", FamilyName = "-" };
        _timingDummyHash ??= passwordHasher.HashPassword(dummy, Guid.NewGuid().ToString("N"));
        passwordHasher.VerifyHashedPassword(dummy, _timingDummyHash, password);
    }

    private static string Normalize(string email) => email.Trim().ToUpperInvariant();
}
