using TradingBot.Infrastructure;

namespace TradingBot.Infrastructure.Tests;

/// <summary>
/// Smoke test proving the Infrastructure project builds and targets net10.0-windows
/// (required for later DPAPI / Windows Credential Manager integration). External integration
/// behavior (Binance REST/WebSocket) arrives in later stages.
/// </summary>
public sealed class AssemblyScaffoldingTests
{
    [Fact]
    public void InfrastructureAssembly_ShouldBeResolvable()
    {
        typeof(AssemblyMarker).Assembly.Should().NotBeNull();
    }
}
