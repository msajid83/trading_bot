using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

/// <summary>A price level formed by clustering nearby swing points of the same type —
/// <see cref="TouchCount"/> is the cluster size, a simple strength proxy (more touches, more
/// significant).</summary>
public sealed record SupportResistanceLevel(
    decimal Price, SupportResistanceKind Kind, int TouchCount, Instant FirstTouchUtc, Instant LastTouchUtc);
