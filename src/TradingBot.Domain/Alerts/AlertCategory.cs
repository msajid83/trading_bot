namespace TradingBot.Domain.Alerts;

/// <summary>Which part of the system an <see cref="Alert"/> originated from — lets an operator
/// or a notification channel filter/route without parsing free text.</summary>
public enum AlertCategory
{
    System,
    Risk,
    CircuitBreaker,
    Reconciliation,
    TradeControl,
}
