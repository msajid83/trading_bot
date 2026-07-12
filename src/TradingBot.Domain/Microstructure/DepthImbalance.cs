namespace TradingBot.Domain.Microstructure;

public sealed record DepthImbalance(decimal BidVolume, decimal AskVolume, decimal ImbalanceRatio);
