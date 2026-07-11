namespace TradingBot.Domain.Trading;

/// <summary>Direction of a trade intent or order. Shared by both so a TradeIntent's side and
/// the Order derived from it are guaranteed to use the same vocabulary.</summary>
public enum TradeSide
{
    Buy,
    Sell,
}
