using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.CircuitBreakers;

/// <summary>
/// One realized-PnL event, as the circuit breaker engine needs to see it — deliberately not
/// <c>Positions.Position</c> (a position spans its whole lifecycle; a single position can realize
/// PnL across several partial reductions, and consecutive-loss counting needs one row per
/// realization, not one row per position) nor <c>Account.TradeRecord</c> (a raw fill has no
/// realized PnL or strategy attribution at all). The same lightweight-projection reasoning
/// <c>Sizing.ExistingExposure</c> already used for exposure data.
/// </summary>
public sealed record ClosedTradeOutcome
{
    private ClosedTradeOutcome(Symbol symbol, string strategyName, decimal realizedPnl, Instant closedAtUtc)
    {
        Symbol = symbol;
        StrategyName = strategyName;
        RealizedPnl = realizedPnl;
        ClosedAtUtc = closedAtUtc;
    }

    public Symbol Symbol { get; }

    public string StrategyName { get; }

    /// <summary>Negative for a loss, positive for a gain.</summary>
    public decimal RealizedPnl { get; }

    public Instant ClosedAtUtc { get; }

    public static ClosedTradeOutcome Create(Symbol symbol, string strategyName, decimal realizedPnl, Instant closedAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(strategyName, nameof(strategyName));
        return new ClosedTradeOutcome(symbol, strategyName, realizedPnl, closedAtUtc);
    }
}
