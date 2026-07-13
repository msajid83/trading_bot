namespace TradingBot.Contracts.Ipc;

/// <summary>The result of any <see cref="TradeControlRequest"/> — an unauthorized subject, an
/// invalid input, or an execution failure all report <see cref="Success"/> = <see langword="false"/>
/// with <see cref="ErrorMessage"/> rather than the connection failing outright.</summary>
public sealed record TradeControlResponse
{
    public required bool Success { get; init; }

    public string? ErrorMessage { get; init; }

    /// <summary>Set after Pause/Resume/EmergencyStop.</summary>
    public string? BotState { get; init; }

    /// <summary>Set after GetPendingApprovals.</summary>
    public IReadOnlyList<PendingApprovalDto>? PendingApprovals { get; init; }

    /// <summary>Set after RequestReauthChallenge.</summary>
    public Guid? ChallengeId { get; init; }

    /// <summary>Set after VerifyReauthChallenge: whether the supplied secret was accepted.</summary>
    public bool? ChallengeVerified { get; init; }
}
