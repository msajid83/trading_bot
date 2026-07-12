using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Candles;

/// <summary>
/// Tracks one symbol's data-quality failures (an out-of-order trade, a rejected candle update, a
/// validation failure) and quarantines the symbol — the candle engine stops applying further
/// trades for it — once the configured consecutive-failure threshold is reached. The same
/// "throttle after repeated failures" shape as <c>Security.OwnerReauthenticationChallenge</c>
/// (stage 04), applied to market-data quality instead of authentication attempts. Quarantine
/// never clears itself on a single subsequent success — un-quarantining is an explicit
/// <see cref="Reset"/>, not an automatic side effect of one good data point, matching "missing,
/// stale, conflicting or delayed data must fail closed": a symbol judged untrustworthy stays that
/// way until something (an operator, or a future stage's supervisor policy) deliberately decides
/// otherwise.
/// </summary>
public sealed class SymbolQuarantineState
{
    private readonly Lock _lock = new();
    private readonly int _maxConsecutiveFailures;

    private SymbolQuarantineState(Symbol symbol, int maxConsecutiveFailures)
    {
        Symbol = symbol;
        _maxConsecutiveFailures = maxConsecutiveFailures;
    }

    public Symbol Symbol { get; }

    public int ConsecutiveFailureCount { get; private set; }

    public bool IsQuarantined { get; private set; }

    public Instant? QuarantinedAtUtc { get; private set; }

    public string? QuarantineReason { get; private set; }

    public int MaxConsecutiveFailures => _maxConsecutiveFailures;

    public static SymbolQuarantineState Create(Symbol symbol, int maxConsecutiveFailures)
    {
        if (maxConsecutiveFailures <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxConsecutiveFailures), maxConsecutiveFailures, "Value must be strictly positive.");
        }

        return new SymbolQuarantineState(symbol, maxConsecutiveFailures);
    }

    /// <summary>Records a data-quality failure. Quarantines the symbol once
    /// <see cref="MaxConsecutiveFailures"/> consecutive failures have accumulated; a call
    /// arriving after quarantine already applied only keeps incrementing the count (useful for
    /// diagnosing how bad the feed got) without re-triggering quarantine logic.</summary>
    public void RecordFailure(string reason, Instant occurredAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(reason, nameof(reason));

        lock (_lock)
        {
            ConsecutiveFailureCount++;

            if (!IsQuarantined && ConsecutiveFailureCount >= _maxConsecutiveFailures)
            {
                IsQuarantined = true;
                QuarantinedAtUtc = occurredAtUtc;
                QuarantineReason = $"{ConsecutiveFailureCount} consecutive failures; latest: {reason}";
            }
        }
    }

    /// <summary>Records a successful update, resetting the consecutive-failure count. Does not
    /// un-quarantine an already-quarantined symbol — see the type-level remarks.</summary>
    public void RecordSuccess()
    {
        lock (_lock)
        {
            ConsecutiveFailureCount = 0;
        }
    }

    /// <summary>Explicitly clears quarantine and the failure count — the only way a quarantined
    /// symbol resumes being processed.</summary>
    public void Reset()
    {
        lock (_lock)
        {
            IsQuarantined = false;
            QuarantinedAtUtc = null;
            QuarantineReason = null;
            ConsecutiveFailureCount = 0;
        }
    }
}
