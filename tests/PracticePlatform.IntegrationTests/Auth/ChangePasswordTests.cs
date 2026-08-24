using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using PracticePlatform.Domain.Auditing;
using PracticePlatform.IntegrationTests.Harness;

namespace PracticePlatform.IntegrationTests.Auth;

[Collection(ApiTestGroup.Name)]
public class ChangePasswordTests(PlatformApiFactory factory)
{
    private const string Password = "correct-horse-battery-staple";
    private const string NewPassword = "a-brand-new-secret-phrase";

    [Fact]
    public async Task ChangePassword_RevokesEverySession_AndOldCredentialStopsWorking()
    {
        var (tenantId, userId) = await factory.SeedTenantUserAsync("pwd-change", "gp@example.com", Password);
        using var client = factory.CreateClient();
        var auth = await client.LoginAsync("pwd-change", "gp@example.com", Password);
        client.UseBearer(auth.AccessToken);

        var change = await client.PostAsJsonAsync("/api/v1/auth/change-password",
            new { currentPassword = Password, newPassword = NewPassword });
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);

        // Every session died with the credential change — including this one.
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/me")).StatusCode);

        // Old password rejected, new password works.
        client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostLoginAsync("pwd-change", "gp@example.com", Password)).StatusCode);
        var reLogin = await client.LoginAsync("pwd-change", "gp@example.com", NewPassword);
        Assert.NotEmpty(reLogin.AccessToken);

        var audited = await factory.WithDbAsync(db => db.AuditEvents.AnyAsync(e =>
            e.Action == AuditActions.PasswordChanged && e.TenantId == tenantId && e.UserId == userId));
        Assert.True(audited);
    }

    [Fact]
    public async Task ChangePassword_RejectsWeakNewPassword()
    {
        await factory.SeedTenantUserAsync("pwd-weak", "gp@example.com", Password);
        using var client = factory.CreateClient();
        var auth = await client.LoginAsync("pwd-weak", "gp@example.com", Password);
        client.UseBearer(auth.AccessToken);

        var change = await client.PostAsJsonAsync("/api/v1/auth/change-password",
            new { currentPassword = Password, newPassword = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, change.StatusCode);

        // Session survives a rejected change.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/me")).StatusCode);
    }

    [Fact]
    public async Task MustChangePassword_BlocksEverythingExceptTheAuthSurface_UntilChanged()
    {
        await factory.SeedOperatorAsync("bootstrap-ops@example.com", Password, mustChangePassword: true);
        using var client = factory.CreateClient();
        var auth = await client.LoginAsync(null, "bootstrap-ops@example.com", Password);
        Assert.True(auth.MustChangePassword);
        client.UseBearer(auth.AccessToken);

        // Anything outside /auth is gated until the credential is replaced.
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/tenants")).StatusCode);

        var change = await client.PostAsJsonAsync("/api/v1/auth/change-password",
            new { currentPassword = Password, newPassword = NewPassword });
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);

        client.DefaultRequestHeaders.Authorization = null;
        var reLogin = await client.LoginAsync(null, "bootstrap-ops@example.com", NewPassword);
        Assert.False(reLogin.MustChangePassword);
        client.UseBearer(reLogin.AccessToken);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/admin/tenants")).StatusCode);
    }
}
