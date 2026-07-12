namespace TradingBot.Contracts.Ipc;

/// <summary>"What is your current health?" Carries a client-generated correlation ID (echoed
/// back verbatim on <see cref="HealthStatusResponse.CorrelationId"/>) so the caller can tie its
/// own log lines to the exact server-side log lines produced while answering this specific
/// request — a plain <see cref="Guid"/>, not the Domain <c>CorrelationId</c> value object, since
/// Contracts must stay free of any Domain/Application dependency (see ADR 0001/0006).</summary>
public sealed record HealthStatusRequest
{
    public Guid CorrelationId { get; init; } = Guid.NewGuid();
}
