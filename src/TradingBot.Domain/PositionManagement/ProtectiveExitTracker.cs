using System.Threading;
using TradingBot.Domain.Exchange;
using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.PositionManagement;

/// <summary>
/// Manages one open <see cref="Position"/>'s protective exit plan over its lifetime: stops,
/// targets, a favorable-only trailing stop, a one-time break-even move, partial exits, a time
/// stop, and dust handling — every mechanism stage 26's objective names except protective
/// coverage verification, which is a cross-position concern
/// (<see cref="ProtectiveCoverageVerifier"/>) rather than something one tracker can answer about
/// itself. Mutable and lock-protected, the same pattern <c>Regime.MarketRegimeTracker</c> and
/// <c>Candles.CandleSeries</c> already use for a per-entity running state that must be updated
/// under concurrent access — a price tick handler and a periodic re-evaluation timer can both
/// legitimately call <see cref="Evaluate"/> for the same position.
/// </summary>
/// <remarks>
/// <b>Single-owner exits</b> has two guarantees here. First, <see cref="Evaluate"/> always
/// returns at most one <see cref="ExitDecision"/> — stop-loss/trailing/break-even outranks
/// take-profit, which outranks the time stop, so a single big price move can never be reported as
/// two simultaneous, possibly conflicting reasons to exit. Second, <see cref="TryClaimExit"/>
/// gives at most one caller exclusive rights to act on a decision at a time: once claimed,
/// <see cref="Evaluate"/> returns <see cref="ExitActionKind.None"/> until
/// <see cref="ReleaseExit"/> is called, so two concurrent evaluators (or a retry racing the
/// original attempt) can never both submit an exit order for the same position.
/// </remarks>
public sealed class ProtectiveExitTracker
{
    private readonly Lock _lock = new();
    private readonly HashSet<int> _takenLevelIndices = [];
    private Price? _currentStopPrice;
    private Price _extremeFavorablePrice;
    private bool _breakEvenTriggered;
    private bool _trailingActivated;
    private bool _exitClaimed;

    private ProtectiveExitTracker(PositionId positionId, PositionSide side, Price entryPrice, ProtectiveExitPlan plan, Instant openedAtUtc)
    {
        PositionId = positionId;
        Side = side;
        EntryPrice = entryPrice;
        Plan = plan;
        OpenedAtUtc = openedAtUtc;
        _currentStopPrice = plan.InitialStopLossPrice;
        _extremeFavorablePrice = entryPrice;
    }

    public static ProtectiveExitTracker Create(PositionId positionId, PositionSide side, Price entryPrice, ProtectiveExitPlan plan, Instant openedAtUtc)
    {
        Guard.AgainstNull(plan, nameof(plan));
        return new ProtectiveExitTracker(positionId, side, entryPrice, plan, openedAtUtc);
    }

    public PositionId PositionId { get; }

    public PositionSide Side { get; }

    public Price EntryPrice { get; }

    public ProtectiveExitPlan Plan { get; }

    public Instant OpenedAtUtc { get; }

    /// <summary>The stop currently in force — the plan's original stop, or a tighter one
    /// trailing/break-even has since moved it to. <see langword="null"/> means this position has
    /// no active protective stop at all.</summary>
    public Price? CurrentStopPrice
    {
        get
        {
            lock (_lock)
            {
                return _currentStopPrice;
            }
        }
    }

    /// <summary>Whether this tracker currently protects its position with an active stop — the
    /// per-tracker half of <see cref="ProtectiveCoverageVerifier"/>'s check.</summary>
    public bool HasActiveProtection => CurrentStopPrice is not null;

    /// <summary>
    /// Advances trailing/break-even state against <paramref name="currentPrice"/>, then evaluates,
    /// in priority order, whether the (possibly just-moved) stop has been breached, whether an
    /// untaken take-profit level has been reached, or whether the time stop has elapsed.
    /// <paramref name="remainingQuantity"/>/<paramref name="lotSizeFilter"/> drive dust handling:
    /// a take-profit level that would leave a sub-minimum remainder is exited in full instead.
    /// Returns <see cref="ExitDecision.NoAction"/> immediately, without evaluating anything, if an
    /// exit is currently claimed via <see cref="TryClaimExit"/>.
    /// </summary>
    public ExitDecision Evaluate(Price currentPrice, Quantity remainingQuantity, LotSizeFilter? lotSizeFilter, Instant nowUtc)
    {
        lock (_lock)
        {
            if (_exitClaimed)
            {
                return ExitDecision.NoAction("An exit is already claimed and in progress for this position.");
            }

            UpdateExtreme(currentPrice);
            UpdateTrailingStop();
            UpdateBreakEven();

            if (IsStopBreached(currentPrice))
            {
                ExitActionKind action = _breakEvenTriggered
                    ? ExitActionKind.BreakEven
                    : _trailingActivated ? ExitActionKind.TrailingStop : ExitActionKind.StopLoss;

                return ExitDecision.Exit(
                    action, Percentage.Create(1m), _currentStopPrice!.Value, dustAdjusted: false,
                    $"Price {currentPrice} breached the protective stop at {_currentStopPrice}.");
            }

            for (int i = 0; i < Plan.TakeProfitLevels.Count; i++)
            {
                if (_takenLevelIndices.Contains(i))
                {
                    continue;
                }

                ExitLevel level = Plan.TakeProfitLevels[i];
                if (!IsLevelReached(currentPrice, level))
                {
                    continue;
                }

                (Percentage fraction, bool dustAdjusted) = AdjustForDust(level.ExitFraction, remainingQuantity, lotSizeFilter);
                _takenLevelIndices.Add(i);

                string explanation = dustAdjusted
                    ? $"Price {currentPrice} reached take-profit level '{level.Label}' at {level.TriggerPrice}; " +
                      "exiting in full because the remaining quantity would fall below the exchange's minimum tradable size."
                    : $"Price {currentPrice} reached take-profit level '{level.Label}' at {level.TriggerPrice}.";

                return ExitDecision.Exit(ExitActionKind.TakeProfit, fraction, level.TriggerPrice, dustAdjusted, explanation);
            }

            if (Plan.TimeStop is { } timeStop)
            {
                TimeSpan elapsed = nowUtc.Value - OpenedAtUtc.Value;
                if (elapsed >= timeStop.MaxDuration)
                {
                    return ExitDecision.Exit(
                        ExitActionKind.TimeStop, Percentage.Create(1m), currentPrice, dustAdjusted: false,
                        $"Position has been open for {elapsed}, at or beyond the time stop of {timeStop.MaxDuration}.");
                }
            }

            return ExitDecision.NoAction("No exit condition met.");
        }
    }

    /// <summary>Claims exclusive rights to act on this tracker's current decision. Returns
    /// <see langword="false"/> if another caller already holds the claim.</summary>
    public bool TryClaimExit()
    {
        lock (_lock)
        {
            if (_exitClaimed)
            {
                return false;
            }

            _exitClaimed = true;
            return true;
        }
    }

    /// <summary>Releases a claim taken by <see cref="TryClaimExit"/> — e.g. the exit order failed
    /// and a fresh evaluation should be allowed, or the position is now fully closed and the
    /// tracker is being retired.</summary>
    public void ReleaseExit()
    {
        lock (_lock)
        {
            _exitClaimed = false;
        }
    }

    private void UpdateExtreme(Price currentPrice)
    {
        bool improved = Side == PositionSide.Long
            ? currentPrice.Value > _extremeFavorablePrice.Value
            : currentPrice.Value < _extremeFavorablePrice.Value;

        if (improved)
        {
            _extremeFavorablePrice = currentPrice;
        }
    }

    private void UpdateTrailingStop()
    {
        if (Plan.Trailing is not { } trailing)
        {
            return;
        }

        bool activated = Side == PositionSide.Long
            ? _extremeFavorablePrice.Value >= EntryPrice.Value * (1m + trailing.ActivationThreshold.Value)
            : _extremeFavorablePrice.Value <= EntryPrice.Value * (1m - trailing.ActivationThreshold.Value);

        if (!activated)
        {
            return;
        }

        decimal candidate = Side == PositionSide.Long
            ? _extremeFavorablePrice.Value * (1m - trailing.TrailDistance.Value)
            : _extremeFavorablePrice.Value * (1m + trailing.TrailDistance.Value);

        if (ApplyIfMoreFavorable(candidate))
        {
            _trailingActivated = true;
        }
    }

    private void UpdateBreakEven()
    {
        if (_breakEvenTriggered || Plan.BreakEven is not { } breakEven)
        {
            return;
        }

        bool activated = Side == PositionSide.Long
            ? _extremeFavorablePrice.Value >= EntryPrice.Value * (1m + breakEven.ActivationThreshold.Value)
            : _extremeFavorablePrice.Value <= EntryPrice.Value * (1m - breakEven.ActivationThreshold.Value);

        if (!activated)
        {
            return;
        }

        decimal candidate = Side == PositionSide.Long
            ? EntryPrice.Value * (1m + breakEven.Offset.Value)
            : EntryPrice.Value * (1m - breakEven.Offset.Value);

        if (ApplyIfMoreFavorable(candidate))
        {
            _breakEvenTriggered = true;
        }
    }

    /// <summary>Moves the stop to <paramref name="candidate"/> only if doing so tightens
    /// protection — the structural guarantee that a stop, once set, never moves against the
    /// position.</summary>
    private bool ApplyIfMoreFavorable(decimal candidate)
    {
        if (candidate <= 0m)
        {
            return false;
        }

        bool moreFavorable = _currentStopPrice is not { } current
            || (Side == PositionSide.Long ? candidate > current.Value : candidate < current.Value);

        if (!moreFavorable)
        {
            return false;
        }

        _currentStopPrice = Price.Create(candidate);
        return true;
    }

    private bool IsStopBreached(Price currentPrice) =>
        _currentStopPrice is { } stop
        && (Side == PositionSide.Long ? currentPrice.Value <= stop.Value : currentPrice.Value >= stop.Value);

    private bool IsLevelReached(Price currentPrice, ExitLevel level) =>
        Side == PositionSide.Long ? currentPrice.Value >= level.TriggerPrice.Value : currentPrice.Value <= level.TriggerPrice.Value;

    private static (Percentage Fraction, bool DustAdjusted) AdjustForDust(
        Percentage requestedFraction, Quantity remainingQuantity, LotSizeFilter? lotSizeFilter)
    {
        if (lotSizeFilter is not { } filter)
        {
            return (requestedFraction, false);
        }

        decimal exitQuantity = remainingQuantity.Value * requestedFraction.Value;
        decimal leftover = remainingQuantity.Value - exitQuantity;

        if (leftover > 0m && leftover < filter.MinQty)
        {
            return (Percentage.Create(1m), true);
        }

        return (requestedFraction, false);
    }
}
