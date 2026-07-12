using TradingBot.Domain.Strategies;
using TradingBot.Domain.TradeIntents;

namespace TradingBot.Domain.Tests.Backtesting;

/// <summary>Configurable <see cref="IStrategy"/> test double — the caller's delegate decides what
/// (if anything) to propose for each evaluation, with no production strategy logic involved.</summary>
internal sealed class FakeStrategy(Func<StrategyContext, IReadOnlyList<TradeIntent>> evaluate) : IStrategy
{
    public StrategyManifest Manifest { get; } = StrategyManifest.CreateUnsigned(
        "FakeStrategy", new Version(1, 0), "Test", "Test double for BacktestEngineTests.",
        [], StrategyCompatibility.Create(new Version(1, 0)));

    public IReadOnlyList<TradeIntent> Evaluate(StrategyContext context) => evaluate(context);
}
