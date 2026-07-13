namespace TradingBot.Contracts.Ipc;

/// <summary>One entry in the policy change history panel — mirrors
/// <c>Domain.Configuration.ConfigurationChangeRecord</c>.</summary>
public sealed record PolicyChangeRecordDto
{
    public required int Version { get; init; }

    public required string ChangedBy { get; init; }

    public required string Reason { get; init; }

    public required DateTimeOffset ChangedAtUtc { get; init; }

    /// <summary>Set only when this entry was produced by a rollback.</summary>
    public int? RolledBackFromVersion { get; init; }
}
