using TradingBot.Domain.TradeIntents;

namespace TradingBot.Domain.Strategies;

/// <summary>
/// The contract every strategy plugin implements. Per the master prompt's non-negotiable rule
/// "strategies generate TradeIntent objects only; they never call Binance or place orders",
/// <see cref="Evaluate"/> takes only a read-only <see cref="StrategyContext"/> and returns only
/// <see cref="TradeIntent"/> values — inert proposals, not orders. Implementations are expected to
/// be deterministic and free of side effects (no I/O, no mutable static state): the same context
/// should always produce the same intents, so a proposal is always explainable and reproducible
/// after the fact.
/// </summary>
public interface IStrategy
{
    public StrategyManifest Manifest { get; }

    public IReadOnlyList<TradeIntent> Evaluate(StrategyContext context);
}
