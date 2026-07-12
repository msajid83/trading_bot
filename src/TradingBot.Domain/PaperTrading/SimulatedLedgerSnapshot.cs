using TradingBot.Domain.Backtesting;

namespace TradingBot.Domain.PaperTrading;

/// <summary>
/// An immutable, point-in-time view of a <see cref="SimulatedLedger"/>. Reuses
/// <c>Backtesting.BacktestTrade</c> and <c>Backtesting.EquityCurvePoint</c> directly — both are
/// already generic "one exit event" / "one equity observation" shapes with nothing backtest-
/// specific baked in, so duplicating equivalent paper-trading-only types would add nothing but
/// upkeep. Structurally distinct from every real-money type in this codebase (<c>Account.*</c>,
/// <c>Positions.Position</c> held by a live coordinator): nothing here is ever written to or read
/// from a real broker balance.
/// </summary>
public sealed record SimulatedLedgerSnapshot(
    decimal InitialEquity,
    decimal CashEquity,
    decimal UnrealizedPnl,
    decimal TotalFees,
    IReadOnlyList<BacktestTrade> Trades,
    IReadOnlyList<EquityCurvePoint> EquityCurve)
{
    public decimal TotalEquity => CashEquity + UnrealizedPnl;
}
