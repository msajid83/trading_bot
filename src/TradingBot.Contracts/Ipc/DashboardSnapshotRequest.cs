namespace TradingBot.Contracts.Ipc;

/// <summary>"What is your current dashboard state?" — same correlation-id-echo shape as
/// <see cref="HealthStatusRequest"/>, for the same reason.</summary>
public sealed record DashboardSnapshotRequest
{
    public Guid CorrelationId { get; init; } = Guid.NewGuid();
}
