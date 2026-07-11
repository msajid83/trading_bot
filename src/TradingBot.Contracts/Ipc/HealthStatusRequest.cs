namespace TradingBot.Contracts.Ipc;

/// <summary>Empty request: "what is your current health?" Carries no fields today, but is a
/// real message type (not just a signal byte) so future stages can add filtering/options
/// without changing the wire shape from a bare marker to a structured message.</summary>
public sealed record HealthStatusRequest;
