using System.Reflection;
using NetArchTest.Rules;

namespace PracticePlatform.ArchitectureTests;

/// <summary>
/// Enforces the clean-architecture dependency rule (NFR-ARC-01/03) at build
/// time: Domain depends on nothing, Application depends only on Domain, and
/// only Infrastructure knows about EF Core. A failing test here means a layer
/// boundary was breached — fix the design, don't loosen the test.
/// </summary>
public class LayerDependencyTests
{
    private static readonly Assembly DomainAssembly = typeof(Domain.Common.Entity).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(Application.DependencyInjection).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(Infrastructure.DependencyInjection).Assembly;

    [Fact]
    public void Domain_HasNoDependency_OnOuterLayers()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "PracticePlatform.Application",
                "PracticePlatform.Infrastructure",
                "PracticePlatform.Api",
                "Microsoft.EntityFrameworkCore",
                "FluentValidation")
            .GetResult();

        Assert.True(result.IsSuccessful, FailureMessage(result));
    }

    [Fact]
    public void Application_HasNoDependency_OnInfrastructureOrApi()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "PracticePlatform.Infrastructure",
                "PracticePlatform.Api",
                "Microsoft.EntityFrameworkCore",
                "Npgsql")
            .GetResult();

        Assert.True(result.IsSuccessful, FailureMessage(result));
    }

    [Fact]
    public void Infrastructure_HasNoDependency_OnApi()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .ShouldNot()
            .HaveDependencyOn("PracticePlatform.Api")
            .GetResult();

        Assert.True(result.IsSuccessful, FailureMessage(result));
    }

    private static string FailureMessage(TestResult result)
        => "Layer boundary breached by: " + string.Join(", ", result.FailingTypeNames ?? []);
}
