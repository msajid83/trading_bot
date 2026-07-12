using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>One Donchian Channel reading: the highest high and lowest low over the lookback
/// window, with the midpoint between them.</summary>
public sealed record DonchianChannelPoint(Instant Timestamp, decimal UpperChannel, decimal MiddleChannel, decimal LowerChannel);
