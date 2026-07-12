using TradingBot.Domain.Primitives;
using TradingBot.Domain.Risk;
using TradingBot.Domain.Sizing;
using TradingBot.Domain.TradeIntents;

namespace TradingBot.Domain.PaperTrading;

/// <summary>
/// What <see cref="ShadowDecisionEngine.Evaluate"/> recorded for one <see cref="TradeIntent"/> —
/// purely observational. <see cref="SizingResult"/> is <see langword="null"/> whenever
/// <see cref="RiskEvaluation"/> did not approve (or require manual approval for) the intent: sizing
/// a trade the risk engine would have rejected has nothing meaningful to report.
/// <see cref="HypotheticalFillPrice"/> is likewise <see langword="null"/> unless sizing also
/// approved a quantity. No field here is ever submitted anywhere — this record exists to be read,
/// not acted on.
/// </summary>
public sealed record ShadowDecisionRecord(
    Instant EvaluatedAtUtc,
    TradeIntent Intent,
    PreTradeRiskEvaluation RiskEvaluation,
    PositionSizingResult? SizingResult,
    decimal? HypotheticalFillPrice);
