namespace TradingBot.Contracts.Ipc;

/// <summary>One named readiness check's outcome, as reported over IPC. <see cref="Status"/> is
/// the check's <c>ReadinessStatus</c> enum rendered as a string (Contracts cannot reference the
/// Domain enum directly — see ADR 0001/0006) rather than an int, so the wire value is legible
/// without cross-referencing the Domain source.</summary>
public sealed record ReadinessCheckDto
{
    public required string Name { get; init; }

    public required string Status { get; init; }

    public required string Detail { get; init; }
}
