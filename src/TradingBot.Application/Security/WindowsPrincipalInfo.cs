namespace TradingBot.Application.Security;

/// <summary>Raw identity facts read from the OS — no role, since role assignment is
/// application-level state (<see cref="UserDirectory"/>), not something Windows knows about.</summary>
public sealed record WindowsPrincipalInfo(string SecurityIdentifier, string AccountName);
