namespace TradingBot.Domain.Orders;

/// <summary>Standard exchange time-in-force instructions.</summary>
public enum TimeInForce
{
    GoodTilCanceled,
    ImmediateOrCancel,
    FillOrKill,
}
