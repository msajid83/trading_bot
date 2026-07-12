using System.Reflection;
using NetArchTest.Rules;

namespace TradingBot.ArchitectureTests;

/// <summary>
/// Pins down "direct-exchange-access prevention" (stage 17) as an explicit, regression-tested
/// guarantee rather than relying solely on the coarser <see cref="LayeringRulesTests.Domain_ShouldNotDependOnAnyOtherLayer"/>
/// check. A strategy plugin implements <c>IStrategy</c> and only ever sees a <c>StrategyContext</c>
/// — both defined in <c>TradingBot.Domain.Strategies</c> — so if that namespace can never reach
/// networking types or the Infrastructure project, nothing reachable from a strategy's own
/// contract surface can either.
/// </summary>
public sealed class StrategyPluginSandboxTests
{
    private static readonly Assembly DomainAssembly = typeof(Domain.AssemblyMarker).Assembly;

    [Fact]
    public void StrategyContracts_MustNotDependOnInfrastructureOrOtherOutwardLayers()
    {
        TestResult result = Types.InAssembly(DomainAssembly)
            .That()
            .ResideInNamespace("TradingBot.Domain.Strategies")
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
    public void StrategyContracts_MustNotDependOnNetworkingTypes()
    {
        TestResult result = Types.InAssembly(DomainAssembly)
            .That()
            .ResideInNamespace("TradingBot.Domain.Strategies")
            .ShouldNot()
            .HaveDependencyOnAny(
                "System.Net.Http",
                "System.Net.WebSockets",
                "System.Net.Sockets")
            .GetResult();

        AssertPassed(result);
    }

    private static void AssertPassed(TestResult result) =>
        result.IsSuccessful.Should().BeTrue(because: FormatFailingTypes(result));

    private static string FormatFailingTypes(TestResult result) =>
        result.FailingTypes is null
            ? "strategy plugin sandbox rule violated"
            : "strategy plugin sandbox rule violated by: " + string.Join(", ", result.FailingTypeNames);
}
