using TradingBot.Domain;

namespace TradingBot.Domain.Tests;

/// <summary>
/// Smoke test proving the Domain project builds, the test harness (xUnit + FluentAssertions)
/// is wired correctly, and the project reference resolves. Domain behavior arrives in a later stage.
/// </summary>
public sealed class AssemblyScaffoldingTests
{
    [Fact]
    public void DomainAssembly_ShouldBeResolvable()
    {
        typeof(AssemblyMarker).Assembly.Should().NotBeNull();
    }
}
