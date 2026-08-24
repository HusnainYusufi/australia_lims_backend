using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PracticePlatform.Application.Auth;
using PracticePlatform.Domain.Identity;
using PracticePlatform.Domain.Tenancy;
using PracticePlatform.Infrastructure.Persistence;
using PracticePlatform.Infrastructure.Tenancy;

namespace PracticePlatform.IntegrationTests.Harness;

public static class TestData
{
    /// <summary>Seeds a tenant (idempotent by code) and a user inside it, through the real UserManager + stores.</summary>
    public static async Task<(Guid TenantId, Guid UserId)> SeedTenantUserAsync(
        this PlatformApiFactory factory,
        string tenantCode,
        string email,
        string password)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();

        var tenant = await db.Tenants.FirstOrDefaultAsync(t => t.Code == tenantCode);
        if (tenant is null)
        {
            tenant = Tenant.Create(tenantCode, $"Practice {tenantCode}");
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync();
        }

        scope.ServiceProvider.GetRequiredService<TenantContext>().SetTenant(tenant.Id);

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var user = new User { Email = email, GivenName = "Test", FamilyName = "User" };
        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Seeding user failed: " + string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        return (tenant.Id, user.Id);
    }

    public static async Task<Guid> SeedOperatorAsync(
        this PlatformApiFactory factory,
        string email,
        string password,
        bool mustChangePassword = false)
    {
        using var scope = factory.Services.CreateScope();
        var operators = scope.ServiceProvider.GetRequiredService<UserManager<PlatformOperator>>();
        var op = new PlatformOperator
        {
            Email = email,
            GivenName = "Ops",
            FamilyName = "Operator",
            MustChangePassword = mustChangePassword,
        };
        var result = await operators.CreateAsync(op, password);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Seeding operator failed: " + string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        return op.Id;
    }

    public static async Task<HttpResponseMessage> PostLoginAsync(
        this HttpClient client, string? tenantCode, string email, string password)
        => await client.PostAsJsonAsync("/api/v1/auth/login", new { tenantCode, email, password });

    public static async Task<AuthResponse> LoginAsync(
        this HttpClient client, string? tenantCode, string email, string password)
    {
        var response = await client.PostLoginAsync(tenantCode, email, password);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    public static void UseBearer(this HttpClient client, string accessToken)
        => client.DefaultRequestHeaders.Authorization = new("Bearer", accessToken);

    /// <summary>Runs a query/assertion against the real database.</summary>
    public static async Task<T> WithDbAsync<T>(this PlatformApiFactory factory, Func<PlatformDbContext, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        return await action(db);
    }
}
