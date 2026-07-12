using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

/// <summary>
/// Two roughly-parallel trendlines fit through recent swing highs (the upper line) and swing lows
/// (the lower line). Slopes and intercepts are expressed against each swing's position (0-based
/// index) within the candle series passed to <see cref="ChannelDetector.Detect"/>, not against raw
/// timestamps — decimal-precision-friendly and simple to test with hand-computed values.
/// </summary>
public sealed record PriceChannel(
    Instant StartTimestamp,
    Instant EndTimestamp,
    decimal UpperSlope,
    decimal UpperIntercept,
    decimal LowerSlope,
    decimal LowerIntercept,
    ChannelDirection Direction)
{
    public decimal UpperValueAtIndex(int index) => (UpperSlope * index) + UpperIntercept;

    public decimal LowerValueAtIndex(int index) => (LowerSlope * index) + LowerIntercept;
}
