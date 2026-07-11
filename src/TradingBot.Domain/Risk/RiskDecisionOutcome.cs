namespace TradingBot.Domain.Risk;

/// <summary>
/// Verdict the risk engine reaches for a TradeIntent. <see cref="RequiresManualApproval"/>
/// supports the UI/UX standard's "require confirmation and owner re-authentication for
/// dangerous actions" — some decisions are conditionally approved pending an explicit human
/// confirmation rather than being fully automatic.
/// </summary>
public enum RiskDecisionOutcome
{
    Approved,
    Rejected,
    RequiresManualApproval,
}
