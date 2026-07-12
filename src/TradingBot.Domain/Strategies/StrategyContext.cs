using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.Signals;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Strategies;

/// <summary>
/// The complete, read-only input surface an <see cref="IStrategy"/> receives each evaluation —
/// composed entirely of types from other <c>TradingBot.Domain</c> namespaces (candles, signal
/// readings, a composite score, a regime classification). This is the structural half of
/// "direct-exchange-access prevention": <c>TradingBot.Domain</c> itself has zero project
/// references (see <c>TradingBot.Domain.csproj</c>), so nothing reachable from this type — or from
/// <see cref="IStrategy"/> itself — can possibly hold an <c>HttpClient</c>, a WebSocket, or any
/// Binance client. A strategy plugin compiled only against these contracts has no code path to the
/// network at all, not merely a convention asking it not to use one. <c>ArchitectureTests</c> pins
/// this down as an explicit, regression-tested guarantee.
///
/// <c>HigherTimeframeCandles</c> carries optional candles from a higher timeframe than
/// <c>Candles</c>, for strategies that need multi-timeframe confirmation (e.g. stage 18's
/// trend-following strategy requires a higher timeframe's own trend direction to agree with the
/// current regime before proposing a trade). <see langword="null"/> when the caller hasn't
/// supplied one — a strategy requiring multi-timeframe confirmation should treat that as
/// "confirmation unavailable," not silently skip the check. Added after stage 17 as a
/// backward-compatible optional trailing parameter — every existing positional construction still
/// compiles unchanged.
///
/// <c>Bids</c>/<c>Asks</c> carry an optional order-book snapshot (best-price-first, matching
/// <c>MarketData.OrderBook.Bids</c>/<c>Asks</c>'s own convention), for strategies that need real
/// cost/liquidity data — e.g. stage 21's scalping strategy computes actual spread via
/// <c>Microstructure.SpreadCalculator</c> rather than an assumed cost. Added after stage 18 as two
/// more backward-compatible optional trailing parameters.
/// </summary>
public sealed record StrategyContext(
    Symbol Symbol,
    IReadOnlyList<Candle> Candles,
    IReadOnlyList<SignalReading> Signals,
    CompositeScore? CompositeScore,
    MarketRegimeClassification? Regime,
    IReadOnlyDictionary<string, string> ParameterValues,
    Instant EvaluatedAtUtc,
    IReadOnlyList<Candle>? HigherTimeframeCandles = null,
    IReadOnlyList<OrderBookLevel>? Bids = null,
    IReadOnlyList<OrderBookLevel>? Asks = null);
