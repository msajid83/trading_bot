using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PriceAction;

public sealed record CandlestickPatternMatch(Instant Timestamp, CandlestickPatternKind Kind, PatternBias Bias);
