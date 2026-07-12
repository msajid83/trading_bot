namespace TradingBot.Domain.MarketData;

/// <summary>
/// The fixed set of public market-data stream types this platform subscribes to. Unlike
/// <c>TradingBot.Domain.Exchange.SymbolTradingStatus</c> (open, exchange-reported vocabulary),
/// this is a closed set — the platform, not the exchange, decides which stream kinds it knows how
/// to parse and consume, so a C# enum is the right shape here.
/// </summary>
public enum MarketDataStreamKind
{
    Trade,
    AggregateTrade,
    Ticker,
    Kline,
    BookTicker,
    Depth,
}
