namespace TradingBot.Domain.Microstructure;

/// <summary>Herfindahl-Hirschman Index per side — the sum of squared level market shares, in
/// (0,1]. A value near <c>1/levelCount</c> means volume is spread evenly; a value near 1 means
/// nearly all volume sits in a single level. <see langword="null"/> for a side with zero total
/// volume, where concentration is undefined.</summary>
public sealed record LiquidityConcentration(decimal? BidHhi, decimal? AskHhi);
