using TradingBot.Domain.Account;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Candles;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Exchange;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Regime;
using TradingBot.Domain.Safety;
using TradingBot.Domain.Signals;
using TradingBot.Domain.TradeIntents;

namespace TradingBot.Domain.Risk;

/// <summary>
/// Everything <see cref="PreTradeRiskEngine"/> needs to evaluate one <see cref="TradeIntent"/> —
/// the risk-engine analogue of <c>Strategies.StrategyContext</c>. Every field beyond
/// <see cref="Intent"/>/<see cref="EvaluatedAtUtc"/>/<see cref="BotState"/>/
/// <see cref="SafetyState"/>/<see cref="Policy"/>/<see cref="Ceilings"/>/<see cref="Parameters"/>
/// is nullable by design: per the master prompt's "missing, stale, conflicting or delayed data
/// must fail closed" rule, each check independently rejects the intent when the specific input it
/// needs is absent, rather than the engine refusing to run at all or silently skipping that
/// check. This is a pure data bundle assembled by the caller (a future Application-layer
/// evaluation service) — <c>TradingBot.Domain</c> has no project references, so nothing here can
/// itself reach out to fetch live data.
/// </summary>
public sealed record PreTradeRiskContext(
    TradeIntent Intent,
    Instant EvaluatedAtUtc,
    BotOperationalState BotState,
    SafetyState SafetyState,
    TradingPolicy Policy,
    SafetyCeilings Ceilings,
    PreTradeRiskParameters Parameters,
    ExchangeSymbolInfo? SymbolInfo = null,
    AccountSnapshot? Account = null,
    IReadOnlyList<OrderBookLevel>? Bids = null,
    IReadOnlyList<OrderBookLevel>? Asks = null,
    IReadOnlyList<Candle>? RecentCandles = null,
    IReadOnlyList<SignalReading>? Signals = null,
    MarketRegimeClassification? Regime = null,
    IReadOnlyList<Position>? OpenPositions = null,
    IReadOnlyList<TradeIntent>? PendingIntents = null,
    TradingSchedule? Schedule = null);
