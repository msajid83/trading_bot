using System.Reflection;
using NetArchTest.Rules;

namespace TradingBot.ArchitectureTests;

/// <summary>
/// Enforces the dependency-direction rules from docs_governance/03_Architecture_Principles.md:
/// Domain is innermost and dependency-free, the WPF control plane never talks to the trading
/// core directly (only through TradingBot.Contracts / IPC), and no downstream layer leaks back
/// into an upstream one.
/// </summary>
public sealed class LayeringRulesTests
{
    private static readonly Assembly DomainAssembly = typeof(Domain.AssemblyMarker).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(Application.AssemblyMarker).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(Infrastructure.AssemblyMarker).Assembly;
    private static readonly Assembly PersistenceAssembly = typeof(Persistence.AssemblyMarker).Assembly;
    private static readonly Assembly ContractsAssembly = typeof(Contracts.AssemblyMarker).Assembly;
    private static readonly Assembly ServiceAssembly = typeof(Service.Worker).Assembly;
    private static readonly Assembly DesktopAssembly = typeof(Desktop.App).Assembly;

    [Fact]
    public void Domain_ShouldNotDependOnAnyOtherLayer()
    {
        TestResult result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "TradingBot.Application",
                "TradingBot.Infrastructure",
                "TradingBot.Persistence",
                "TradingBot.Contracts",
                "TradingBot.Service",
                "TradingBot.Desktop")
            .GetResult();

        AssertPassed(result);
    }

    [Fact]
    public void Application_ShouldOnlyDependOnDomain()
    {
        TestResult result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "TradingBot.Infrastructure",
                "TradingBot.Persistence",
                "TradingBot.Contracts",
                "TradingBot.Service",
                "TradingBot.Desktop")
            .GetResult();

        AssertPassed(result);
    }

    [Fact]
    public void Infrastructure_ShouldNotDependOnPersistenceServiceOrDesktop()
    {
        TestResult result = Types.InAssembly(InfrastructureAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "TradingBot.Persistence",
                "TradingBot.Service",
                "TradingBot.Desktop")
            .GetResult();

        AssertPassed(result);
    }

    [Fact]
    public void Persistence_ShouldNotDependOnInfrastructureServiceOrDesktop()
    {
        TestResult result = Types.InAssembly(PersistenceAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "TradingBot.Infrastructure",
                "TradingBot.Service",
                "TradingBot.Desktop")
            .GetResult();

        AssertPassed(result);
    }

    [Fact]
    public void Contracts_ShouldNotDependOnAnyOtherLayer()
    {
        // Contracts are the serializable IPC boundary between Service and Desktop; they must
        // stay free of business logic and framework dependencies so both sides can share them.
        TestResult result = Types.InAssembly(ContractsAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "TradingBot.Domain",
                "TradingBot.Application",
                "TradingBot.Infrastructure",
                "TradingBot.Persistence",
                "TradingBot.Service",
                "TradingBot.Desktop")
            .GetResult();

        AssertPassed(result);
    }

    [Fact]
    public void Desktop_ShouldNotDependOnTradingCoreDirectly()
    {
        // The WPF control plane must reach the trading core only through the Windows Service's
        // IPC surface (TradingBot.Contracts), never by referencing Domain/Application/Infrastructure/
        // Persistence in-process. This preserves the runtime/control-plane separation mandated by
        // docs_governance/03_Architecture_Principles.md.
        TestResult result = Types.InAssembly(DesktopAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "TradingBot.Domain",
                "TradingBot.Application",
                "TradingBot.Infrastructure",
                "TradingBot.Persistence",
                "TradingBot.Service")
            .GetResult();

        AssertPassed(result);
    }

    [Fact]
    public void Service_ShouldNotDependOnDesktop()
    {
        // The Windows Service must run headless with no dependency on the WPF shell.
        TestResult result = Types.InAssembly(ServiceAssembly)
            .ShouldNot()
            .HaveDependencyOn("TradingBot.Desktop")
            .GetResult();

        AssertPassed(result);
    }

    private static void AssertPassed(TestResult result)
    {
        result.IsSuccessful.Should().BeTrue(
            because: FormatFailingTypes(result));
    }

    private static string FormatFailingTypes(TestResult result) =>
        result.FailingTypes is null
            ? "layering rule violated"
            : "layering rule violated by: " + string.Join(", ", result.FailingTypeNames);
}
