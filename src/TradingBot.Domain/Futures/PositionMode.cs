namespace TradingBot.Domain.Futures;

/// <summary>Binance's account-wide USDS-M futures setting for how positions on the same symbol are
/// tracked. <see cref="OneWay"/> is this platform's only permitted mode — see
/// <see cref="FuturesTradingGateEvaluator"/> — because <see cref="Hedge"/> mode allows simultaneous
/// long and short positions on the same symbol, which none of this platform's existing
/// <c>Domain.Risk</c>/<c>Domain.Sizing</c> engines were designed to reason about (they all assume
/// at most one open position per symbol).</summary>
public enum PositionMode
{
    OneWay,
    Hedge,
}
