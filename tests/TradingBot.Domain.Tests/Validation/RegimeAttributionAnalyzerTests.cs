using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;
using TradingBot.Domain.Validation;

namespace TradingBot.Domain.Tests.Validation;

/// <summary>Coverage for <see cref="RegimeAttributionAnalyzer"/>.</summary>
public sealed class RegimeAttributionAnalyzerTests
{
    private static Instant At(int minute) => Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    private static BacktestTrade Trade(int minute, decimal realizedPnl) =>
        new(At(minute), TradeSide.Sell, Price.Create(100m), Quantity.Create(1m), Fee: 0m, RealizedPnlDelta: realizedPnl, ExitReason.TakeProfit);

    // ---- Normal: two regimes, mixed outcomes ----

    [Fact]
    public void Attribute_TradesAcrossTwoRegimes_GroupsAndAggregatesCorrectly()
    {
        List<BacktestTrade> trades =
        [
            Trade(0, 10m), // Trending, win
            Trade(1, -5m), // Trending, loss
            Trade(2, 20m), // Ranging, win
        ];
        var regimeByCloseTime = new Dictionary<Instant, MarketRegime>
        {
            [At(0)] = MarketRegime.Trending,
            [At(1)] = MarketRegime.Trending,
            [At(2)] = MarketRegime.Ranging,
        };

        IReadOnlyList<RegimeAttributionEntry> result = RegimeAttributionAnalyzer.Attribute(trades, regimeByCloseTime);

        result.Should().HaveCount(2);
        RegimeAttributionEntry trending = result.Single(e => e.Regime == MarketRegime.Trending);
        trending.TradeCount.Should().Be(2);
        trending.TotalRealizedPnl.Should().Be(5m);
        trending.WinRate.Value.Should().Be(0.5m);

        RegimeAttributionEntry ranging = result.Single(e => e.Regime == MarketRegime.Ranging);
        ranging.TradeCount.Should().Be(1);
        ranging.TotalRealizedPnl.Should().Be(20m);
        ranging.WinRate.Value.Should().Be(1m);
    }

    // ---- Boundary: a trade with no matching regime entry is excluded ----

    [Fact]
    public void Attribute_TradeWithNoRegimeMapping_IsExcluded()
    {
        List<BacktestTrade> trades = [Trade(0, 10m), Trade(99, 5m)];
        var regimeByCloseTime = new Dictionary<Instant, MarketRegime> { [At(0)] = MarketRegime.Volatile };

        IReadOnlyList<RegimeAttributionEntry> result = RegimeAttributionAnalyzer.Attribute(trades, regimeByCloseTime);

        result.Should().ContainSingle();
        result[0].TradeCount.Should().Be(1);
    }

    // ---- Boundary: empty trades list produces an empty result ----

    [Fact]
    public void Attribute_NoTrades_ReturnsEmpty()
    {
        IReadOnlyList<RegimeAttributionEntry> result = RegimeAttributionAnalyzer.Attribute([], new Dictionary<Instant, MarketRegime>());

        result.Should().BeEmpty();
    }

    // ---- Failure ----

    [Fact]
    public void Attribute_NullTrades_Throws()
    {
        Action act = () => RegimeAttributionAnalyzer.Attribute(null!, new Dictionary<Instant, MarketRegime>());

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Attribute_NullRegimeMap_Throws()
    {
        Action act = () => RegimeAttributionAnalyzer.Attribute([], null!);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Concurrency ----

    [Fact]
    public void Attribute_ManyParallelCalls_AllProduceEquivalentResults()
    {
        List<BacktestTrade> trades = [Trade(0, 10m), Trade(1, -5m), Trade(2, 20m)];
        var regimeByCloseTime = new Dictionary<Instant, MarketRegime>
        {
            [At(0)] = MarketRegime.Trending, [At(1)] = MarketRegime.Trending, [At(2)] = MarketRegime.Ranging,
        };
        var results = new IReadOnlyList<RegimeAttributionEntry>[20];

        Parallel.For(0, 20, i => results[i] = RegimeAttributionAnalyzer.Attribute(trades, regimeByCloseTime));

        results.Should().AllSatisfy(r => r.Should().BeEquivalentTo(results[0]));
    }
}
