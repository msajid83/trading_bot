namespace TradingBot.Domain.Microstructure;

public sealed record BidAskSpread(decimal BestBidPrice, decimal BestAskPrice, decimal AbsoluteSpread, decimal SpreadBasisPoints);
