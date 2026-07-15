namespace TradingBot.Domain.Futures;

/// <summary>The full result of <see cref="FuturesPreTradeRiskEngine.Evaluate"/>: the final
/// <see cref="Decision"/> plus every individual check's <see cref="Outcomes"/>, passed or not, so
/// an operator-facing explanation can name exactly which categories passed.</summary>
public sealed record FuturesPreTradeRiskEvaluation(FuturesRiskDecision Decision, IReadOnlyList<FuturesRiskCheckOutcome> Outcomes);
