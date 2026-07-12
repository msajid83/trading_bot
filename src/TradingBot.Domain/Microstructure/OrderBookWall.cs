namespace TradingBot.Domain.Microstructure;

/// <summary>A price level whose quantity is a size outlier relative to its neighbors on the same
/// side of the book — a potential support/resistance signal from resting size rather than trade
/// history.</summary>
public sealed record OrderBookWall(decimal Price, decimal Quantity, OrderBookSide Side, decimal DistanceFromBestPrice);
