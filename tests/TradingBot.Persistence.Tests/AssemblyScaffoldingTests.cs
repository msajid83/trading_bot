using TradingBot.Persistence;

namespace TradingBot.Persistence.Tests;

/// <summary>
/// Smoke test proving the Persistence project builds. EF Core / SQLite migrations and
/// repositories arrive in stage 06.
/// </summary>
public sealed class AssemblyScaffoldingTests
{
    [Fact]
    public void PersistenceAssembly_ShouldBeResolvable()
    {
        typeof(AssemblyMarker).Assembly.Should().NotBeNull();
    }
}
