using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.Exchange;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>Integration tests against the real public Binance REST API
/// (docs_governance/06_Test_Strategy.md lists "Testnet" as a real-external-resource test
/// category; this hits the always-available public production endpoint, which needs no API key
/// and carries no trading risk) — the same "use the real thing" philosophy as this project's real
/// DPAPI, SQLite, and named-pipe integration tests.</summary>
public sealed class BinanceExchangeTimeClientTests
{
    private static BinanceExchangeTimeClient CreateSut()
    {
        var httpClient = new HttpClient();
        var executor = new ResilientHttpRequestExecutor(
            httpClient, TimeProvider.System, new RateLimitUsageTracker(),
            NullLogger<ResilientHttpRequestExecutor>.Instance, BinanceRestClientOptions.Default);
        return new BinanceExchangeTimeClient(executor, TimeProvider.System, BinanceRestClientOptions.Default);
    }

    [Fact]
    public async Task GetServerTimeAsync_ReturnsATimeCloseToNow()
    {
        var sut = CreateSut();

        var sample = await sut.GetServerTimeAsync(CancellationToken.None);

        sample.ServerTimeUtc.Value.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task GetServerTimeAsync_ReportsSmallDrift()
    {
        // A healthy local clock against Binance's server should show a small drift; a large value
        // here would indicate either a real clock problem on the test machine or a mapping bug.
        var sut = CreateSut();

        var sample = await sut.GetServerTimeAsync(CancellationToken.None);

        Math.Abs(sample.EstimatedDriftMilliseconds).Should().BeLessThan(30_000);
    }

    [Fact]
    public async Task GetServerTimeAsync_ResponseReceivedIsNotBeforeRequestSent()
    {
        var sut = CreateSut();

        var sample = await sut.GetServerTimeAsync(CancellationToken.None);

        sample.LocalResponseReceivedAtUtc.Value.Should().BeOnOrAfter(sample.LocalRequestSentAtUtc.Value);
    }
}
