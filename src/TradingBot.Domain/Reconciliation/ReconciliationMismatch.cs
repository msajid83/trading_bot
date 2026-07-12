using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Reconciliation;

/// <summary>One discrepancy <see cref="ReconciliationEngine"/> found between local and
/// exchange-reported state.</summary>
public sealed record ReconciliationMismatch
{
    private ReconciliationMismatch(
        MismatchKind kind,
        Symbol? symbol,
        Asset? asset,
        string? clientOrderId,
        long? exchangeOrderId,
        TradeSource? source,
        ReconciliationAction action,
        bool autoResolvable,
        string explanation,
        PositionCostBasisAdjustment? positionAdjustment)
    {
        Kind = kind;
        Symbol = symbol;
        Asset = asset;
        ClientOrderId = clientOrderId;
        ExchangeOrderId = exchangeOrderId;
        Source = source;
        Action = action;
        AutoResolvable = autoResolvable;
        Explanation = explanation;
        PositionAdjustment = positionAdjustment;
    }

    public MismatchKind Kind { get; }

    /// <summary>Populated for every order/position-related mismatch; <see langword="null"/> for
    /// <see cref="MismatchKind.BalanceMismatch"/>, which concerns a single asset, not a trading
    /// pair — see <see cref="Asset"/>.</summary>
    public Symbol? Symbol { get; }

    /// <summary>Populated only for <see cref="MismatchKind.BalanceMismatch"/>.</summary>
    public Asset? Asset { get; }

    public string? ClientOrderId { get; }

    public long? ExchangeOrderId { get; }

    /// <summary>Populated only for <see cref="MismatchKind.MissingLocalOrder"/>.</summary>
    public TradeSource? Source { get; }

    public ReconciliationAction Action { get; }

    /// <summary><see langword="false"/> means this mismatch requires operator review before
    /// trading may safely resume — see <see cref="ReconciliationReport.SystemHaltRequired"/>.</summary>
    public bool AutoResolvable { get; }

    public string Explanation { get; }

    /// <summary>Populated when this mismatch concerns an external fill affecting a tracked
    /// position — see <see cref="CostBasisReconciler"/>.</summary>
    public PositionCostBasisAdjustment? PositionAdjustment { get; }

    public static ReconciliationMismatch ForOrder(
        MismatchKind kind,
        Symbol symbol,
        ReconciliationAction action,
        bool autoResolvable,
        string explanation,
        string? clientOrderId = null,
        long? exchangeOrderId = null,
        TradeSource? source = null,
        PositionCostBasisAdjustment? positionAdjustment = null)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));

        return new ReconciliationMismatch(
            kind, symbol, null, clientOrderId, exchangeOrderId, source, action, autoResolvable, explanation, positionAdjustment);
    }

    public static ReconciliationMismatch ForBalance(Asset asset, ReconciliationAction action, bool autoResolvable, string explanation)
    {
        Guard.AgainstNullOrWhiteSpace(explanation, nameof(explanation));

        return new ReconciliationMismatch(
            MismatchKind.BalanceMismatch, null, asset, null, null, null, action, autoResolvable, explanation, null);
    }
}
