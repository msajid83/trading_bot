using TradingBot.Domain.Candles;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.MarketData;

/// <summary>One <see cref="CandleEngine"/> output: which symbol/interval's candle changed, its
/// current state, and whether this update is the moment that candle closed (as opposed to just
/// another trade updating the still-open one).</summary>
public sealed record CandleUpdate(Symbol Symbol, KlineInterval Interval, Candle Candle, bool IsNewlyClosed);
