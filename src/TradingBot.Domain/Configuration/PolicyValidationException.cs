using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Configuration;

/// <summary>
/// Thrown when a <see cref="TradingPolicy"/> would violate a <see cref="SafetyCeilings"/> bound
/// or a cross-field safety rule (e.g. live trading enabled outside a live operating mode).
/// Carries every violation found, not just the first, so a caller — typically the Application
/// layer's policy engine — can report a complete picture rather than a fix-one-fail-the-next
/// loop.
/// </summary>
public sealed class PolicyValidationException : DomainException
{
    public PolicyValidationException(IReadOnlyList<string> violations)
        : base("Trading policy violates one or more safety rules: " + string.Join("; ", violations))
    {
        Violations = violations;
    }

    public IReadOnlyList<string> Violations { get; }
}
