using TradingBot.Domain.Configuration;
using TradingBot.Domain.Exchange;
using TradingBot.Domain.TradeIntents;

namespace TradingBot.Domain.Sizing;

/// <summary>
/// Everything <see cref="PositionSizingEngine"/> needs to size one already-risk-approved
/// <see cref="TradeIntent"/> — the sizing-engine analogue of <c>Risk.PreTradeRiskContext</c>.
/// <see cref="EquityQuoteValue"/> is the account's total equity, pre-converted by the caller into
/// the same reference currency as every <see cref="ExistingExposure.NotionalValue"/> (this stage
/// performs no cross-asset price conversion itself). <see cref="SymbolInfo"/>/
/// <see cref="AtrValue"/>/<see cref="CorrelationGroup"/>/<see cref="OpenPositions"/> are optional:
/// each is required only by the specific method or limit that needs it, and that method or limit
/// fails closed on its own when its input is missing — see
/// <see cref="PositionSizingEngine"/>'s own doc comment.
/// </summary>
public sealed record PositionSizingContext(
    TradeIntent Intent,
    decimal EquityQuoteValue,
    TradingPolicy Policy,
    SafetyCeilings Ceilings,
    PositionSizingParameters Parameters,
    ExchangeSymbolInfo? SymbolInfo = null,
    decimal? AtrValue = null,
    string? CorrelationGroup = null,
    IReadOnlyList<ExistingExposure>? OpenPositions = null);
