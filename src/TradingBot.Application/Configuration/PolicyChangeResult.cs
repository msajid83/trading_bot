namespace TradingBot.Application.Configuration;

/// <summary>The outcome of applying an override or rolling back, keeping a failure (invalid
/// operator input, or a rollback target that doesn't exist in history) from propagating as an
/// exception across the IPC boundary — mirrors <c>Sizing.PositionSizingResult</c>'s
/// reject-with-reason shape rather than throwing for an expected, actionable input error.</summary>
public sealed record PolicyChangeResult
{
    private PolicyChangeResult(bool succeeded, string? errorMessage, EffectivePolicy? policy)
    {
        Succeeded = succeeded;
        ErrorMessage = errorMessage;
        Policy = policy;
    }

    public bool Succeeded { get; }

    /// <summary><see langword="null"/> when <see cref="Succeeded"/> is <see langword="true"/>.</summary>
    public string? ErrorMessage { get; }

    /// <summary><see langword="null"/> when <see cref="Succeeded"/> is <see langword="false"/>.</summary>
    public EffectivePolicy? Policy { get; }

    public static PolicyChangeResult Success(EffectivePolicy policy) => new(true, null, policy);

    public static PolicyChangeResult Failure(string errorMessage) => new(false, errorMessage, null);
}
