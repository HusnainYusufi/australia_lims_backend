using Microsoft.EntityFrameworkCore;
using PracticePlatform.Domain.Auditing;
using PracticePlatform.IntegrationTests.Harness;

namespace PracticePlatform.IntegrationTests.Auth;

[Collection(ApiTestGroup.Name)]
public class AuditChainTests(PlatformApiFactory factory)
{
    private const string Password = "correct-horse-battery-staple";

    /// <summary>
    /// After a realistic mix of activity — logins, failures, logout — every
    /// per-tenant audit chain must still verify end-to-end: each row's stored
    /// hash recomputes from its own fields, and each row links to its
    /// predecessor (NFR-AUD-03). This sweeps the WHOLE store, including events
    /// written by every other test that ran before it.
    /// </summary>
    [Fact]
    public async Task AuditChains_RecomputeAndLink_AcrossAllTenantsAfterMixedActivity()
    {
        await factory.SeedTenantUserAsync("chain-check", "gp@example.com", Password);
        using var client = factory.CreateClient();
        _ = await client.PostLoginAsync("chain-check", "gp@example.com", "wrong-password-here");
        var auth = await client.LoginAsync("chain-check", "gp@example.com", Password);
        client.UseBearer(auth.AccessToken);
        _ = await client.PostAsync("/api/v1/auth/logout", null);

        var events = await factory.WithDbAsync(db =>
            db.AuditEvents.AsNoTracking().OrderBy(e => e.Id).ToListAsync());
        Assert.NotEmpty(events);

        foreach (var tenantChain in events.GroupBy(e => e.TenantId))
        {
            string? previousHash = null;
            foreach (var auditEvent in tenantChain.OrderBy(e => e.Id))
            {
                Assert.Equal(previousHash, auditEvent.PreviousHash);
                Assert.Equal(AuditHasher.ComputeHash(auditEvent), auditEvent.Hash);
                previousHash = auditEvent.Hash;
            }
        }
    }
}
