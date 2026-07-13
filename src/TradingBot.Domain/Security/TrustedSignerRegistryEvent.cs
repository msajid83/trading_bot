using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Security;

/// <summary>One append-only entry in <see cref="TrustedSignerRegistry.History"/> — every add or
/// revoke is recorded permanently, mirroring <c>Configuration.ConfigurationChangeRecord</c>'s
/// "history is never truncated or rewritten" convention.</summary>
public sealed record TrustedSignerRegistryEvent(string SignerId, TrustedSignerEventType EventType, string Reason, Instant OccurredAtUtc);
