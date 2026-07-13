namespace TradingBot.Contracts.Ipc;

/// <summary>One recorded alert — mirrors <c>Domain.Alerts.Alert</c>.</summary>
public sealed record AlertDto
{
    public required Guid Id { get; init; }

    public required string Severity { get; init; }

    public required string Category { get; init; }

    public required string Title { get; init; }

    public required string Message { get; init; }

    public required DateTimeOffset OccurredAtUtc { get; init; }
}
