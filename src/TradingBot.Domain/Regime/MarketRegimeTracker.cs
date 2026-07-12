using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Regime;

/// <summary>
/// Applies hysteresis on top of <see cref="MarketRegimeClassifier"/>'s stateless, per-call
/// verdict: a candidate regime that disagrees with the currently held one is only adopted once it
/// has agreed for <c>confirmationCount</c> consecutive evaluations in a row, resetting that count
/// the instant a disagreeing candidate reverts back to agreeing with the current regime. Without
/// this, a metric hovering exactly at a threshold (e.g. ADX oscillating around 25) would flip the
/// reported regime back and forth on every single evaluation — useless for anything downstream
/// that reacts to regime *changes*, like a strategy switching its playbook. The very first
/// evaluation has no prior regime to compare against, so it is adopted immediately with no
/// hysteresis delay. A per-instance lock protects concurrent evaluation and reads, the same
/// pattern as <c>Candles.CandleSeries</c> and <c>Signals.SignalRegistry</c>.
/// </summary>
public sealed class MarketRegimeTracker
{
    private readonly Lock _lock = new();
    private readonly int _confirmationCount;
    private MarketRegimeClassification? _current;
    private MarketRegime? _pendingRegime;
    private int _pendingConsecutiveCount;

    private MarketRegimeTracker(int confirmationCount)
    {
        _confirmationCount = confirmationCount;
    }

    public static MarketRegimeTracker Create(int confirmationCount = 3)
    {
        Guard.AgainstNegativeOrZero(confirmationCount, nameof(confirmationCount));
        return new MarketRegimeTracker(confirmationCount);
    }

    /// <summary>The most recently confirmed classification, or <see langword="null"/> if
    /// <see cref="Evaluate"/> has never been called.</summary>
    public MarketRegimeClassification? Current
    {
        get
        {
            lock (_lock)
            {
                return _current;
            }
        }
    }

    /// <summary>Classifies the given evidence and applies hysteresis against the currently held
    /// regime, returning whichever classification is now current (the new candidate if it just
    /// got adopted or already matched, or the still-held prior one if the candidate hasn't yet
    /// accumulated enough consecutive agreement to displace it).</summary>
    public MarketRegimeClassification Evaluate(MarketRegimeEvidence evidence, Instant occurredAtUtc)
    {
        MarketRegimeClassification candidate = MarketRegimeClassifier.Classify(evidence, occurredAtUtc);

        lock (_lock)
        {
            if (_current is null || candidate.Regime == _current.Regime)
            {
                _current = candidate;
                _pendingRegime = null;
                _pendingConsecutiveCount = 0;
                return _current;
            }

            if (_pendingRegime == candidate.Regime)
            {
                _pendingConsecutiveCount++;
            }
            else
            {
                _pendingRegime = candidate.Regime;
                _pendingConsecutiveCount = 1;
            }

            if (_pendingConsecutiveCount >= _confirmationCount)
            {
                _current = candidate;
                _pendingRegime = null;
                _pendingConsecutiveCount = 0;
            }

            return _current;
        }
    }
}
