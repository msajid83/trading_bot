using TradingBot.Application;

namespace TradingBot.Application.Tests;

/// <summary>
/// Smoke test proving the Application project builds and the test harness is wired correctly.
/// The Domain -> Application dependency direction is enforced by
/// TradingBot.ArchitectureTests.LayeringRulesTests rather than by reflecting over emitted
/// assembly references here, since the compiler omits references that no type currently uses.
/// Use-case behavior arrives in later stages.
/// </summary>
public sealed class AssemblyScaffoldingTests
{
    [Fact]
    public void ApplicationAssembly_ShouldBeResolvable()
    {
        typeof(AssemblyMarker).Assembly.Should().NotBeNull();
    }
}
