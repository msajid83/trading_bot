namespace TradingBot.Domain.Validation;

/// <summary>Percentile summary of <see cref="MonteCarloEngine.Simulate"/>'s resampled equity paths.</summary>
public sealed record MonteCarloResult(
    int SimulationCount,
    decimal FinalEquityP5,
    decimal FinalEquityP50,
    decimal FinalEquityP95,
    decimal MaxDrawdownP5,
    decimal MaxDrawdownP50,
    decimal MaxDrawdownP95);
