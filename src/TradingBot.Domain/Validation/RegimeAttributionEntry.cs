using TradingBot.Domain.Regime;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Validation;

/// <summary>Aggregated backtest trade performance for one <see cref="MarketRegime"/>.</summary>
public sealed record RegimeAttributionEntry(MarketRegime Regime, int TradeCount, decimal TotalRealizedPnl, Percentage WinRate);
