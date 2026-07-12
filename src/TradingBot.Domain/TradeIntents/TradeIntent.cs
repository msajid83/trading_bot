using TradingBot.Domain.Primitives;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.TradeIntents;

/// <summary>
/// A strategy's proposal to trade. Per the non-negotiable rule "strategies generate TradeIntent
/// objects only; they never call Binance or place orders", this type carries no execution
/// capability whatsoever — it is inert data until the risk engine (stage 22) evaluates it and
/// an approved intent is turned into an <c>Order</c> by the execution layer (stage 25).
/// </summary>
public sealed class TradeIntent : StateMachineEntity<TradeIntentState>
{
    private static readonly IReadOnlyDictionary<TradeIntentState, IReadOnlySet<TradeIntentState>> Transitions =
        new Dictionary<TradeIntentState, IReadOnlySet<TradeIntentState>>
        {
            [TradeIntentState.Proposed] = new HashSet<TradeIntentState>
            {
                TradeIntentState.PendingRiskEvaluation,
                TradeIntentState.Expired,
            },
            [TradeIntentState.PendingRiskEvaluation] = new HashSet<TradeIntentState>
            {
                TradeIntentState.Approved,
                TradeIntentState.Rejected,
                TradeIntentState.Expired,
            },
            [TradeIntentState.Approved] = new HashSet<TradeIntentState>
            {
                TradeIntentState.Discarded,
            },
        };

    private TradeIntent(
        TradeIntentId id,
        string strategyName,
        Symbol symbol,
        TradeSide side,
        Quantity requestedQuantity,
        Price? referencePrice,
        string rationale,
        Instant createdAtUtc,
        Price? stopLossPrice,
        Price? takeProfitPrice)
        : base(TradeIntentState.Proposed, Transitions)
    {
        Id = id;
        StrategyName = strategyName;
        Symbol = symbol;
        Side = side;
        RequestedQuantity = requestedQuantity;
        ReferencePrice = referencePrice;
        Rationale = rationale;
        CreatedAtUtc = createdAtUtc;
        StopLossPrice = stopLossPrice;
        TakeProfitPrice = takeProfitPrice;
    }

    public TradeIntentId Id { get; }

    /// <summary>Name of the strategy that proposed this intent, for explainability/audit.</summary>
    public string StrategyName { get; }

    public Symbol Symbol { get; }

    public TradeSide Side { get; }

    /// <summary>The strategy's requested size. Final executable size is subject to
    /// re-evaluation by the position sizing engine (stage 23); this is not necessarily what
    /// gets submitted.</summary>
    public Quantity RequestedQuantity { get; }

    /// <summary>Market price observed when the intent was proposed, used downstream for
    /// staleness checks against the current price.</summary>
    public Price? ReferencePrice { get; }

    /// <summary>Human-readable explanation of why the strategy proposed this trade, satisfying
    /// the "explainable trades" success criterion from the product vision.</summary>
    public string Rationale { get; }

    public Instant CreatedAtUtc { get; }

    /// <summary>The strategy's proposed protective stop, if it computed one. Populated by every
    /// directional strategy that has a defined risk boundary; the pre-trade risk engine (stage 22)
    /// requires this (alongside <see cref="TakeProfitPrice"/>) to evaluate its reward-to-risk and
    /// expected net edge checks — a <see langword="null"/> value fails those checks closed rather
    /// than being silently skipped.</summary>
    public Price? StopLossPrice { get; }

    /// <summary>The strategy's proposed profit target, if it computed one. See
    /// <see cref="StopLossPrice"/>.</summary>
    public Price? TakeProfitPrice { get; }

    public static TradeIntent Create(
        string strategyName,
        Symbol symbol,
        TradeSide side,
        Quantity requestedQuantity,
        string rationale,
        Instant createdAtUtc,
        Price? referencePrice = null,
        Price? stopLossPrice = null,
        Price? takeProfitPrice = null)
    {
        Guard.AgainstNullOrWhiteSpace(strategyName, nameof(strategyName));
        Guard.AgainstNullOrWhiteSpace(rationale, nameof(rationale));

        return new TradeIntent(
            TradeIntentId.NewId(),
            strategyName,
            symbol,
            side,
            requestedQuantity,
            referencePrice,
            rationale,
            createdAtUtc,
            stopLossPrice,
            takeProfitPrice);
    }

    public void SubmitForRiskEvaluation(Instant occurredAtUtc) =>
        TransitionTo(TradeIntentState.PendingRiskEvaluation, occurredAtUtc, "Submitted to risk engine.");

    public void Approve(Instant occurredAtUtc, string reason) =>
        TransitionTo(TradeIntentState.Approved, occurredAtUtc, reason);

    public void Reject(Instant occurredAtUtc, string reason) =>
        TransitionTo(TradeIntentState.Rejected, occurredAtUtc, reason);

    public void Expire(Instant occurredAtUtc) =>
        TransitionTo(TradeIntentState.Expired, occurredAtUtc, "Intent expired before evaluation/execution.");

    public void Discard(Instant occurredAtUtc, string reason) =>
        TransitionTo(TradeIntentState.Discarded, occurredAtUtc, reason);
}
