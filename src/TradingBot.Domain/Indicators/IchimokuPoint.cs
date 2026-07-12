using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Indicators;

/// <summary>
/// One Ichimoku Kinko Hyo reading, computed at its natural (unshifted) index. Traditional Ichimoku
/// charting displaces <see cref="SenkouSpanA"/>/<see cref="SenkouSpanB"/> forward (conventionally
/// 26 periods) and <see cref="ChikouSpan"/> backward by the same amount. This type deliberately
/// does not perform that shift itself — doing so would require inventing timestamps for candles
/// that don't exist yet (for the forward-shifted spans) or discarding the most recent bars' worth
/// of otherwise-valid data (for the backward-shifted span). Every value here is computed exactly
/// as of <see cref="Timestamp"/>; a consuming chart or strategy applies the conventional
/// 26-period displacement itself at render/decision time.
/// </summary>
public sealed record IchimokuPoint(
    Instant Timestamp, decimal TenkanSen, decimal KijunSen, decimal SenkouSpanA, decimal SenkouSpanB, decimal ChikouSpan);
