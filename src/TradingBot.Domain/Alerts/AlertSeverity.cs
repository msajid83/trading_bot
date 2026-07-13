namespace TradingBot.Domain.Alerts;

/// <summary>How urgently an operator needs to see an <see cref="Alert"/>.</summary>
public enum AlertSeverity
{
    Info,
    Warning,
    Critical,
}
