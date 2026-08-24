using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PracticePlatform.Domain.Auditing;
using PracticePlatform.Domain.Identity;
using PracticePlatform.IntegrationTests.Harness;

namespace PracticePlatform.IntegrationTests.Auth;

[Collection(ApiTestGroup.Name)]
public class LoginTests(PlatformApiFactory factory)
{
    private const string Password = "correct-horse-battery-staple";

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsTokens_AndAuditsLogin()
    {
        var (tenantId, userId) = await factory.SeedTenantUserAsync("login-happy", "gp@example.com", Password);
        using var client = factory.CreateClient();

        var auth = await client.LoginAsync("login-happy", "gp@example.com", Password);

        Assert.NotEmpty(auth.AccessToken);
        Assert.NotEmpty(auth.RefreshToken);
        Assert.False(auth.MustChangePassword);
        Assert.Equal(tenantId, auth.User.TenantId);
        Assert.Equal("tenant", auth.User.Scope);

        var loginAudited = await factory.WithDbAsync(db => db.AuditEvents.AnyAsync(e =>
            e.Action == AuditActions.Login && e.TenantId == tenantId && e.UserId == userId));
        Assert.True(loginAudited);
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401_IncrementsFailures_AndAudits()
    {
        var (tenantId, userId) = await factory.SeedTenantUserAsync("login-fail", "gp@example.com", Password);
        using var client = factory.CreateClient();

        var response = await client.PostLoginAsync("login-fail", "gp@example.com", "wrong-password-here");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var failures = await factory.WithDbAsync(db => db.Users.IgnoreQueryFilters()
            .Where(u => u.Id == userId).Select(u => u.FailedLoginAttempts).SingleAsync());
        Assert.Equal(1, failures);

        var failureAudited = await factory.WithDbAsync(db => db.AuditEvents.AnyAsync(e =>
            e.Action == AuditActions.LoginFailed && e.TenantId == tenantId && e.UserId == userId));
        Assert.True(failureAudited);
    }

    [Fact]
    public async Task Login_FailureResponses_AreUniform_AcrossFailureClasses()
    {
        await factory.SeedTenantUserAsync("login-uniform", "gp@example.com", Password);
        var (_, disabledId) = await factory.SeedTenantUserAsync("login-uniform", "disabled@example.com", Password);
        await factory.WithDbAsync(async db =>
        {
            await db.Users.IgnoreQueryFilters().Where(u => u.Id == disabledId)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, UserStatus.Disabled));
            return 0;
        });

        using var client = factory.CreateClient();
        var responses = new[]
        {
            await client.PostLoginAsync("no-such-tenant", "gp@example.com", Password),
            await client.PostLoginAsync("login-uniform", "nobody@example.com", Password),
            await client.PostLoginAsync("login-uniform", "gp@example.com", "wrong-password-here"),
            await client.PostLoginAsync("login-uniform", "disabled@example.com", Password),
            await client.PostLoginAsync(null, "no-such-operator@example.com", Password),
        };

        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("Invalid credentials.", body.RootElement.GetProperty("title").GetString());
        }
    }

    [Fact]
    public async Task Login_SameEmailInTwoTenants_IsolatesCredentialsPerTenant()
    {
        const string sharedEmail = "locum@example.com";
        var (tenantA, _) = await factory.SeedTenantUserAsync("practice-a", sharedEmail, "password-for-practice-a");
        var (tenantB, _) = await factory.SeedTenantUserAsync("practice-b", sharedEmail, "password-for-practice-b");
        using var client = factory.CreateClient();

        var authA = await client.LoginAsync("practice-a", sharedEmail, "password-for-practice-a");
        Assert.Equal(tenantA, authA.User.TenantId);

        var crossTenant = await client.PostLoginAsync("practice-b", sharedEmail, "password-for-practice-a");
        Assert.Equal(HttpStatusCode.Unauthorized, crossTenant.StatusCode);

        var authB = await client.LoginAsync("practice-b", sharedEmail, "password-for-practice-b");
        Assert.Equal(tenantB, authB.User.TenantId);
    }

    [Fact]
    public async Task Login_LocksAccountAfterThreshold_AndRejectsCorrectPasswordWhileLocked()
    {
        var (tenantId, userId) = await factory.SeedTenantUserAsync("login-lockout", "gp@example.com", Password);
        using var client = factory.CreateClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var failed = await client.PostLoginAsync("login-lockout", "gp@example.com", "wrong-password-here");
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        var lockoutEnd = await factory.WithDbAsync(db => db.Users.IgnoreQueryFilters()
            .Where(u => u.Id == userId).Select(u => u.LockoutEndUtc).SingleAsync());
        Assert.NotNull(lockoutEnd);

        var lockoutAudited = await factory.WithDbAsync(db => db.AuditEvents.AnyAsync(e =>
            e.Action == AuditActions.Lockout && e.TenantId == tenantId && e.UserId == userId));
        Assert.True(lockoutAudited);

        // Correct password while locked: still the uniform 401.
        var whileLocked = await client.PostLoginAsync("login-lockout", "gp@example.com", Password);
        Assert.Equal(HttpStatusCode.Unauthorized, whileLocked.StatusCode);

        // Lockout window elapses (simulated) → login succeeds and counters reset.
        await factory.WithDbAsync(async db =>
        {
            await db.Users.IgnoreQueryFilters().Where(u => u.Id == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.LockoutEndUtc, DateTime.UtcNow.AddMinutes(-1)));
            return 0;
        });

        var afterLockout = await client.LoginAsync("login-lockout", "gp@example.com", Password);
        Assert.NotEmpty(afterLockout.AccessToken);

        var failures = await factory.WithDbAsync(db => db.Users.IgnoreQueryFilters()
            .Where(u => u.Id == userId).Select(u => u.FailedLoginAttempts).SingleAsync());
        Assert.Equal(0, failures);
    }
}
