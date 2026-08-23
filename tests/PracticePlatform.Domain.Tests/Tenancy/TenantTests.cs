using PracticePlatform.Domain.Common;
using PracticePlatform.Domain.Tenancy;

namespace PracticePlatform.Domain.Tests.Tenancy;

public class TenantTests
{
    [Fact]
    public void Create_NormalisesCodeAndName()
    {
        var tenant = Tenant.Create("  East-Point-Medical ", "  East Point Medical  ");

        Assert.Equal("east-point-medical", tenant.Code);
        Assert.Equal("East Point Medical", tenant.Name);
        Assert.Equal(TenantStatus.Active, tenant.Status);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("-starts-with-hyphen")]
    [InlineData("ends-with-hyphen-")]
    [InlineData("has spaces")]
    [InlineData("has_underscores")]
    [InlineData("this-code-is-far-too-long-to-be-a-valid-tenant-code")]
    public void Create_RejectsInvalidCodes(string code)
    {
        Assert.Throws<DomainException>(() => Tenant.Create(code, "Valid Name"));
    }

    [Fact]
    public void Create_RejectsEmptyName()
    {
        Assert.Throws<ArgumentException>(() => Tenant.Create("valid-code", "   "));
    }

    [Fact]
    public void Ids_AreUniquePerEntity()
    {
        var first = Tenant.Create("first-tenant", "First");
        var second = Tenant.Create("second-tenant", "Second");

        Assert.NotEqual(first.Id, second.Id);
        Assert.NotEqual(Guid.Empty, first.Id);
    }
}
