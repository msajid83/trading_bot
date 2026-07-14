namespace TradingBot.Contracts.Ipc;

/// <summary>The result of any <see cref="LiveGatingRequest"/>.</summary>
public sealed record LiveGatingResponse
{
    public required bool Success { get; init; }

    public string? ErrorMessage { get; init; }

    /// <summary>Set after RequestUnlock/GetUnlockStatus when a currently-valid unlock exists.</summary>
    public bool IsUnlocked { get; init; }

    public DateTimeOffset? UnlockExpiresAtUtc { get; init; }

    public string? UnlockIssuedToDisplayName { get; init; }

    /// <summary>Set after GetRolloutReadiness — this build always reports unavailable (no live
    /// walk-forward/paper-trading/Testnet-soak/shadow-mode history exists to evaluate yet), the
    /// same honest-minimal-contract convention every other panel in this codebase already
    /// follows.</summary>
    public bool? ReadinessReportAvailable { get; init; }

    public string? ReadinessReportUnavailableReason { get; init; }
}
