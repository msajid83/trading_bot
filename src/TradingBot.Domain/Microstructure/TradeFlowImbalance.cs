namespace TradingBot.Domain.Microstructure;

public sealed record TradeFlowImbalance(decimal BuyVolume, decimal SellVolume, decimal ImbalanceRatio);
