using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.PaperTrading;

/// <summary>
/// A standalone simulated cash/trade/equity ledger, deliberately kept as its own type rather than
/// folded into <see cref="PaperTradingEngine"/>'s own fields — the "separate simulated ledger"
/// stage 30 asks for is a structural guarantee, not just a naming convention: this type has no
/// reference anywhere to <c>Account.AccountSnapshot</c>, <c>Persistence</c>, or any other
/// real-money balance, and nothing outside <see cref="PaperTradingEngine"/> ever mutates it. Not
/// thread-safe on its own — <see cref="PaperTradingEngine"/> is the sole mutator and does so under
/// its own lock; <see cref="Snapshot"/> is what a concurrent reader should use instead.
/// </summary>
public sealed class SimulatedLedger
{
    private readonly List<BacktestTrade> _trades = [];
    private readonly List<EquityCurvePoint> _equityCurve = [];

    private SimulatedLedger(decimal initialEquity)
    {
        InitialEquity = initialEquity;
        CashEquity = initialEquity;
    }

    public decimal InitialEquity { get; }

    public decimal CashEquity { get; private set; }

    public decimal TotalFees { get; private set; }

    public static SimulatedLedger Create(decimal initialEquity)
    {
        Guard.AgainstNegativeOrZero(initialEquity, nameof(initialEquity));
        return new SimulatedLedger(initialEquity);
    }

    /// <summary>Deducts a fee paid on an entry fill — realized PnL is not affected (no trade has closed yet).</summary>
    public void RecordEntryFee(decimal fee)
    {
        Guard.AgainstNegative(fee, nameof(fee));
        CashEquity -= fee;
        TotalFees += fee;
    }

    /// <summary>Records one exit event — a full close or one partial take-profit rung — deducting its fee and applying its realized PnL delta.</summary>
    public void RecordExit(BacktestTrade trade)
    {
        Guard.AgainstNull(trade, nameof(trade));
        CashEquity += trade.RealizedPnlDelta - trade.Fee;
        TotalFees += trade.Fee;
        _trades.Add(trade);
    }

    public void RecordEquitySample(Instant timestampUtc, decimal unrealizedPnl) =>
        _equityCurve.Add(new EquityCurvePoint(timestampUtc, CashEquity + unrealizedPnl));

    public SimulatedLedgerSnapshot Snapshot(decimal unrealizedPnl) =>
        new(InitialEquity, CashEquity, unrealizedPnl, TotalFees, [.. _trades], [.. _equityCurve]);
}
