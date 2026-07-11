using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Configuration;

/// <summary>
/// One entry in the append-only history of applied trading policies. Every important state
/// transition must be audited (master prompt), and a configuration change that alters risk
/// limits or the live/futures toggles is exactly that kind of transition. A rollback does not
/// delete or rewrite history — it appends a new record whose <see cref="Policy"/> matches an
/// earlier version, so the timeline always shows what was in effect and why, in order.
/// </summary>
public sealed record ConfigurationChangeRecord
{
    private ConfigurationChangeRecord(
        ConfigurationVersion version,
        TradingPolicy policy,
        string changedBy,
        string reason,
        Instant changedAtUtc,
        ConfigurationVersion? rolledBackFromVersion)
    {
        Version = version;
        Policy = policy;
        ChangedBy = changedBy;
        Reason = reason;
        ChangedAtUtc = changedAtUtc;
        RolledBackFromVersion = rolledBackFromVersion;
    }

    public ConfigurationVersion Version { get; }

    public TradingPolicy Policy { get; }

    /// <summary>Identity of the operator or system component that made this change, for audit
    /// (e.g. "owner:jdoe" or "system:startup-defaults").</summary>
    public string ChangedBy { get; }

    public string Reason { get; }

    public Instant ChangedAtUtc { get; }

    /// <summary>Set when this record was produced by rolling back to an earlier version;
    /// <see langword="null"/> for an ordinary forward change.</summary>
    public ConfigurationVersion? RolledBackFromVersion { get; }

    public static ConfigurationChangeRecord Create(
        ConfigurationVersion version,
        TradingPolicy policy,
        string changedBy,
        string reason,
        Instant changedAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(changedBy, nameof(changedBy));
        Guard.AgainstNullOrWhiteSpace(reason, nameof(reason));

        return new ConfigurationChangeRecord(version, policy, changedBy, reason, changedAtUtc, rolledBackFromVersion: null);
    }

    public static ConfigurationChangeRecord CreateRollback(
        ConfigurationVersion newVersion,
        ConfigurationVersion rolledBackFromVersion,
        TradingPolicy policy,
        string changedBy,
        string reason,
        Instant changedAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(changedBy, nameof(changedBy));
        Guard.AgainstNullOrWhiteSpace(reason, nameof(reason));

        return new ConfigurationChangeRecord(newVersion, policy, changedBy, reason, changedAtUtc, rolledBackFromVersion);
    }
}
