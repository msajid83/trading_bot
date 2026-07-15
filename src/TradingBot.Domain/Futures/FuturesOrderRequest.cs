using TradingBot.Domain.Primitives;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Futures;

/// <summary>
/// A proposed futures order, the unit <see cref="FuturesPreTradeRiskEngine"/> evaluates — the
/// futures analog of a spot <c>TradeIntents.TradeIntent</c>. Deliberately a plain immutable
/// record rather than a state-machine aggregate: no futures strategy exists anywhere in this
/// codebase yet to produce one, so there is nothing today for a lifecycle (Proposed →
/// PendingRiskEvaluation → Approved/Rejected) to track. <see cref="ExpectedGrossEdgeBasisPoints"/>
/// is nullable — required only for a non-<see cref="ReduceOnly"/> request, enforced by
/// <see cref="FuturesPreTradeRiskEngine"/>'s funding-aware-edge check, not by this factory,
/// mirroring how <c>TradeIntent</c>'s own optional stop/target fields are validated by the risk
/// engine rather than at construction.
/// </summary>
public sealed record FuturesOrderRequest
{
    private FuturesOrderRequest(
        Symbol symbol, TradeSide side, Quantity quantity, int leverage, MarginType marginType, bool reduceOnly,
        decimal referencePrice, decimal? expectedGrossEdgeBasisPoints, int expectedHoldingPeriods)
    {
        Symbol = symbol;
        Side = side;
        Quantity = quantity;
        Leverage = leverage;
        MarginType = marginType;
        ReduceOnly = reduceOnly;
        ReferencePrice = referencePrice;
        ExpectedGrossEdgeBasisPoints = expectedGrossEdgeBasisPoints;
        ExpectedHoldingPeriods = expectedHoldingPeriods;
    }

    public Symbol Symbol { get; }

    public TradeSide Side { get; }

    public Quantity Quantity { get; }

    public int Leverage { get; }

    public MarginType MarginType { get; }

    /// <summary>When <see langword="true"/>, this order can only decrease existing exposure — it
    /// is exempt from the leverage, liquidation-distance, and funding-aware-edge checks (which
    /// only guard against taking on <em>new</em> risk), and is the one thing
    /// <see cref="FuturesPreTradeRiskEngine"/> still permits when the safety state is degraded or
    /// the account's maintenance margin ratio is elevated.</summary>
    public bool ReduceOnly { get; }

    /// <summary>The price used for the liquidation-distance estimate — typically the current mark
    /// price for a market order, or the limit price for a limit order.</summary>
    public decimal ReferencePrice { get; }

    /// <summary>The strategy's own estimate of gross expected edge, in basis points of
    /// <see cref="ReferencePrice"/>, before funding cost. Required unless <see cref="ReduceOnly"/>.</summary>
    public decimal? ExpectedGrossEdgeBasisPoints { get; }

    /// <summary>How many funding intervals (Binance settles funding every 8 hours) the caller
    /// expects to hold this position for — an explicit input, not a hidden default, since funding
    /// cost scales directly with it.</summary>
    public int ExpectedHoldingPeriods { get; }

    public static FuturesOrderRequest Create(
        Symbol symbol, TradeSide side, Quantity quantity, int leverage, MarginType marginType, bool reduceOnly,
        decimal referencePrice, decimal? expectedGrossEdgeBasisPoints, int expectedHoldingPeriods)
    {
        Guard.AgainstNegativeOrZero(leverage, nameof(leverage));
        Guard.AgainstNegativeOrZero(referencePrice, nameof(referencePrice));
        Guard.AgainstNegativeOrZero(expectedHoldingPeriods, nameof(expectedHoldingPeriods));

        return new FuturesOrderRequest(
            symbol, side, quantity, leverage, marginType, reduceOnly, referencePrice, expectedGrossEdgeBasisPoints, expectedHoldingPeriods);
    }
}
