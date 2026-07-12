namespace TradingBot.Domain.Microstructure;

/// <summary>How quickly cumulative depth grows as price moves away from the best price on each
/// side — a least-squares fit of cumulative volume against price distance from best. A steep
/// slope means liquidity is concentrated close to the touch (thin beyond it); a shallow slope
/// means depth builds gradually further from the best price.</summary>
public sealed record OrderBookSlope(decimal BidSlope, decimal AskSlope);
