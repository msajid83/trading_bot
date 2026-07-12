using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Signals;
using TradingBot.Domain.Strategies;
using TradingBot.Domain.Trading;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Strategies;

public sealed class StrategyContextAndIStrategyTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Instant Now = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public void StrategyContext_Construction_PopulatesFields()
    {
        var context = new StrategyContext(
            BtcUsdt, [], [], null, null, new Dictionary<string, string>(), Now);

        context.Symbol.Should().Be(BtcUsdt);
        context.EvaluatedAtUtc.Should().Be(Now);
    }

    [Fact]
    public void IStrategy_Implementation_CanProduceTradeIntentsFromReadOnlyContext()
    {
        var strategy = new AlwaysBuyStrategy();
        var context = new StrategyContext(BtcUsdt, [], [], null, null, new Dictionary<string, string>(), Now);

        IReadOnlyList<TradeIntent> intents = strategy.Evaluate(context);

        intents.Should().ContainSingle();
        intents[0].Symbol.Should().Be(BtcUsdt);
        intents[0].Side.Should().Be(TradeSide.Buy);
    }

    /// <summary>A minimal in-test fake proving the contract is implementable end to end without
    /// any exchange-access capability being available to reach for in the first place.</summary>
    private sealed class AlwaysBuyStrategy : IStrategy
    {
        public StrategyManifest Manifest { get; } = StrategyManifest.CreateUnsigned(
            "AlwaysBuy", new Version(1, 0), "Test", "Always proposes a buy.", [], StrategyCompatibility.Create(new Version(1, 0)));

        public IReadOnlyList<TradeIntent> Evaluate(StrategyContext context) =>
            [TradeIntent.Create(Manifest.Name, context.Symbol, TradeSide.Buy, Quantity.Create(1m), "Always buy.", context.EvaluatedAtUtc)];
    }
}
