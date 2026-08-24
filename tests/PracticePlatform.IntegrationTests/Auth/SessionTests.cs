using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using PracticePlatform.Application.Auth;
using PracticePlatform.Domain.Auditing;
using PracticePlatform.Domain.Identity;
using PracticePlatform.IntegrationTests.Harness;

namespace PracticePlatform.IntegrationTests.Auth;

[Collection(ApiTestGroup.Name)]
public class SessionTests(PlatformApiFactory factory) : IDisposable
{
    private const string Password = "correct-horse-battery-staple";

    public void Dispose()
    {
        // Never leak a shifted clock into the next test.
        factory.Clock.Offset = TimeSpan.Zero;
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task ProtectedEndpoint_AcceptsValidToken()
    {
        await factory.SeedTenantUserAsync("session-ok", "gp@example.com", Password);
        using var client = factory.CreateClient();
        var auth = await client.LoginAsync("session-ok", "gp@example.com", Password);

        client.UseBearer(auth.AccessToken);
        var me = await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Logout_RevokesSession_SoAStillValidJwtIsRejectedImmediately()
    {
        await factory.SeedTenantUserAsync("session-logout", "gp@example.com", Password);
        using var client = factory.CreateClient();
        var auth = await client.LoginAsync("session-logout", "gp@example.com", Password);
        client.UseBearer(auth.AccessToken);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/v1/auth/logout", null)).StatusCode);

        // The JWT itself is still within its lifetime — the server-side session is the authority.
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Refresh_RotatesTheToken_AndReplayOfTheOldTokenKillsTheSession()
    {
        await factory.SeedTenantUserAsync("session-rotate", "gp@example.com", Password);
        using var client = factory.CreateClient();
        var auth = await client.LoginAsync("session-rotate", "gp@example.com", Password);

        var refreshed = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = auth.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var newAuth = (await refreshed.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.NotEqual(auth.RefreshToken, newAuth.RefreshToken);

        // Replaying the superseded token is treated as theft.
        var replay = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = auth.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        var alertAudited = await factory.WithDbAsync(db => db.AuditEvents.AnyAsync(e =>
            e.Action == AuditActions.SecurityAlert));
        Assert.True(alertAudited);

        // The whole session is dead: the rotated (newest) token no longer works either.
        var afterAlert = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = newAuth.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, afterAlert.StatusCode);

        client.UseBearer(newAuth.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/me")).StatusCode);
    }

    [Fact]
    public async Task IdleTimeout_ExpiresTheSession_ForBothApiCallsAndRefresh()
    {
        await factory.SeedTenantUserAsync("session-idle", "gp@example.com", Password);
        using var client = factory.CreateClient();
        var auth = await client.LoginAsync("session-idle", "gp@example.com", Password);
        client.UseBearer(auth.AccessToken);

        factory.Clock.Offset = TimeSpan.FromMinutes(31);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/me")).StatusCode);
        var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = auth.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);

        var expired = await factory.WithDbAsync(db => db.Sessions.AnyAsync(s =>
            s.RevokedReason == SessionRevocationReason.IdleExpired));
        Assert.True(expired);
    }

    [Fact]
    public async Task AbsoluteTimeout_ExpiresTheSession_RegardlessOfActivity()
    {
        await factory.SeedTenantUserAsync("session-absolute", "gp@example.com", Password);
        using var client = factory.CreateClient();
        var auth = await client.LoginAsync("session-absolute", "gp@example.com", Password);
        client.UseBearer(auth.AccessToken);

        factory.Clock.Offset = TimeSpan.FromHours(11);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/me")).StatusCode);

        var expiredAudited = await factory.WithDbAsync(db => db.AuditEvents.AnyAsync(e =>
            e.Action == AuditActions.SessionExpired));
        Assert.True(expiredAudited);
    }
}
