using System.Net;
using System.Net.Http.Json;
using PracticePlatform.IntegrationTests.Harness;

namespace PracticePlatform.IntegrationTests.Auth;

/// <summary>
/// Closes DD-001 decision #3 with evidence: tenant provisioning is reachable
/// only by platform operators — not anonymously, and not by tenant users.
/// </summary>
[Collection(ApiTestGroup.Name)]
public class TenantProvisioningAuthTests(PlatformApiFactory factory)
{
    private const string Password = "correct-horse-battery-staple";

    [Fact]
    public async Task Anonymous_CannotReachTenantProvisioning()
    {
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/admin/tenants")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/v1/admin/tenants", new { code = "sneaky", name = "Sneaky" })).StatusCode);
    }

    [Fact]
    public async Task TenantUser_CannotReachTenantProvisioning()
    {
        await factory.SeedTenantUserAsync("prov-user", "gp@example.com", Password);
        using var client = factory.CreateClient();
        var auth = await client.LoginAsync("prov-user", "gp@example.com", Password);
        client.UseBearer(auth.AccessToken);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/tenants")).StatusCode);
    }

    [Fact]
    public async Task PlatformOperator_CanProvisionAndListTenants()
    {
        await factory.SeedOperatorAsync("provisioning-ops@example.com", Password);
        using var client = factory.CreateClient();
        var auth = await client.LoginAsync(null, "provisioning-ops@example.com", Password);
        Assert.Equal("platform", auth.User.Scope);
        Assert.Null(auth.User.TenantId);
        client.UseBearer(auth.AccessToken);

        var created = await client.PostAsJsonAsync("/api/v1/admin/tenants",
            new { code = "operator-made", name = "Operator Made Practice" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/admin/tenants")).StatusCode);
    }
}
