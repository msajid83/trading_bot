using TradingBot.Domain.MarketData;

namespace TradingBot.Domain.Microstructure;

/// <summary>The best-bid/best-ask spread, in both absolute price terms and basis points of the mid
/// price. Returns <see langword="null"/> if either side of the book is empty — a spread is
/// undefined without both a best bid and a best ask.</summary>
public static class SpreadCalculator
{
    public static BidAskSpread? Calculate(OrderBookLevel? bestBid, OrderBookLevel? bestAsk)
    {
        if (bestBid is not { } bid || bestAsk is not { } ask)
        {
            return null;
        }

        decimal midPrice = (bid.Price + ask.Price) / 2m;
        decimal absoluteSpread = ask.Price - bid.Price;
        decimal spreadBasisPoints = absoluteSpread / midPrice * 10000m;

        return new BidAskSpread(bid.Price, ask.Price, absoluteSpread, spreadBasisPoints);
    }
}
