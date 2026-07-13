namespace TradingBot.Contracts.Ipc;

/// <summary>The result of any <see cref="PolicyRequest"/> — an invalid override or a rollback
/// target that doesn't exist reports <see cref="Success"/> = <see langword="false"/> with
/// <see cref="ErrorMessage"/> rather than the connection failing outright.</summary>
public sealed record PolicyResponse
{
    public required bool Success { get; init; }

    public string? ErrorMessage { get; init; }

    /// <summary><see langword="null"/> only when <see cref="Success"/> is <see langword="false"/>.</summary>
    public PolicySnapshotDto? Snapshot { get; init; }
}
