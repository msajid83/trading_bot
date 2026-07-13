namespace TradingBot.Contracts.Ipc;

/// <summary>"Give me a chart for this symbol."</summary>
public sealed record ChartRequest
{
    public Guid CorrelationId { get; init; } = Guid.NewGuid();

    public required string Symbol { get; init; }

    /// <summary>Zero or negative defers to the Service's own default.</summary>
    public int CandleCount { get; init; }
}
