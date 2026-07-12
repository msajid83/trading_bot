namespace TradingBot.Domain.Microstructure;

/// <summary>The estimated result of walking one side of the book to fill
/// <see cref="RequestedQuantity"/>. <see cref="IsFullyFilled"/> is <see langword="false"/> when
/// the book didn't have enough depth — <see cref="FilledQuantity"/> and
/// <see cref="AverageExecutionPrice"/> then describe only what was actually filled, never an
/// extrapolated price for the unfilled remainder.</summary>
public sealed record SlippageEstimate(
    decimal RequestedQuantity, decimal FilledQuantity, decimal AverageExecutionPrice, decimal SlippageBasisPoints, bool IsFullyFilled);
