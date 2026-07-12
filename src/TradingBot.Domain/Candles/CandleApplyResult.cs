namespace TradingBot.Domain.Candles;

/// <summary>The outcome of one <see cref="CandleSeries.ApplyTrade"/> call: the resulting
/// in-progress candle, and — only if this trade's bucket differs from the previous one — the
/// candle that just closed as a result.</summary>
public sealed record CandleApplyResult(Candle Current, Candle? JustClosed);
