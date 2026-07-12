namespace TradingBot.Domain.Microstructure;

/// <summary>Trade-count-based buy/sell aggression, distinct from <see cref="TradeFlowImbalance"/>'s
/// volume-weighted view — a market with many small buy-initiated trades and one huge sell-initiated
/// trade can show a high <see cref="BuyerInitiatedFraction"/> here while
/// <see cref="TradeFlowImbalance.ImbalanceRatio"/> is deeply negative, and that divergence is
/// itself a useful signal.</summary>
public sealed record AggressorRatio(int BuyerInitiatedCount, int SellerInitiatedCount, decimal BuyerInitiatedFraction);
