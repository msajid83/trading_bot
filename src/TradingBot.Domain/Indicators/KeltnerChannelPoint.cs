using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>One Keltner Channel reading: an EMA middle line and bands offset by a configured
/// multiple of the Average True Range.</summary>
public sealed record KeltnerChannelPoint(Instant Timestamp, decimal UpperBand, decimal MiddleLine, decimal LowerBand);
