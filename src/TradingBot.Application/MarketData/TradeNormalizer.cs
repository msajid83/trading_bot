using TradingBot.Domain.MarketData;

namespace TradingBot.Application.MarketData;

/// <summary>Converts either raw trade-shaped stream event (<see cref="TradeEvent"/> or
/// <see cref="AggregateTradeEvent"/>) into the single canonical <see cref="NormalizedTrade"/>
/// shape the candle engine consumes. Every other <see cref="MarketDataEvent"/> subtype normalizes
/// to <see langword="null"/> — this is deliberately a filter as well as a mapper.</summary>
public static class TradeNormalizer
{
    public static NormalizedTrade? Normalize(MarketDataEvent marketDataEvent) => marketDataEvent switch
    {
        TradeEvent trade => NormalizedTrade.Create(
            trade.Symbol, trade.TradeId, trade.Price, trade.Quantity, trade.TradeTimeUtc, trade.IsBuyerMarketMaker),
        AggregateTradeEvent aggTrade => NormalizedTrade.Create(
            aggTrade.Symbol, aggTrade.AggregateTradeId, aggTrade.Price, aggTrade.Quantity, aggTrade.TradeTimeUtc, aggTrade.IsBuyerMarketMaker),
        _ => null,
    };
}
