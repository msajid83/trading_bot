namespace TradingBot.Contracts.Ipc;

/// <summary>One asset's free/locked balance, as reported by the exchange account snapshot.</summary>
public sealed record BalanceDto
{
    public required string Asset { get; init; }

    public required decimal Free { get; init; }

    public required decimal Locked { get; init; }
}
