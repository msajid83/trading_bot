using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>One Bollinger Bands reading: a simple-moving-average basis line and bands offset by a
/// configured multiple of the rolling standard deviation.</summary>
public sealed record BollingerBandsPoint(Instant Timestamp, decimal UpperBand, decimal MiddleBand, decimal LowerBand);
