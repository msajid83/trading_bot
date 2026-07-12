using TradingBot.Domain.Backtesting;
using TradingBot.Domain.PaperTrading;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.PaperTrading;

/// <summary>Coverage for <see cref="SimulatedLedger"/>.</summary>
public sealed class SimulatedLedgerTests
{
    private static Instant At(int minute) => Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    // ---- Normal ----

    [Fact]
    public void RecordEntryFee_DeductsFromCashEquity_WithoutAffectingTrades()
    {
        SimulatedLedger ledger = SimulatedLedger.Create(1000m);

        ledger.RecordEntryFee(5m);

        ledger.CashEquity.Should().Be(995m);
        ledger.TotalFees.Should().Be(5m);
        ledger.Snapshot(unrealizedPnl: 0m).Trades.Should().BeEmpty();
    }

    [Fact]
    public void RecordExit_AppliesRealizedPnlAndDeductsFee()
    {
        SimulatedLedger ledger = SimulatedLedger.Create(1000m);
        var trade = new BacktestTrade(At(1), TradeSide.Sell, Price.Create(110m), Quantity.Create(1m), Fee: 1m, RealizedPnlDelta: 10m, ExitReason.TakeProfit);

        ledger.RecordExit(trade);

        ledger.CashEquity.Should().Be(1009m, "gain of 10 minus a fee of 1");
        ledger.TotalFees.Should().Be(1m);
        ledger.Snapshot(unrealizedPnl: 0m).Trades.Should().ContainSingle().Which.Should().Be(trade);
    }

    [Fact]
    public void Snapshot_ReflectsUnrealizedPnlInTotalEquity()
    {
        SimulatedLedger ledger = SimulatedLedger.Create(1000m);

        SimulatedLedgerSnapshot snapshot = ledger.Snapshot(unrealizedPnl: 25m);

        snapshot.CashEquity.Should().Be(1000m);
        snapshot.UnrealizedPnl.Should().Be(25m);
        snapshot.TotalEquity.Should().Be(1025m);
    }

    // ---- Boundary ----

    [Fact]
    public void RecordEntryFee_ZeroFee_LeavesCashEquityUnchanged()
    {
        SimulatedLedger ledger = SimulatedLedger.Create(1000m);

        ledger.RecordEntryFee(0m);

        ledger.CashEquity.Should().Be(1000m);
    }

    [Fact]
    public void RecordEquitySample_AddsOnePointPerCall()
    {
        SimulatedLedger ledger = SimulatedLedger.Create(1000m);

        ledger.RecordEquitySample(At(0), unrealizedPnl: 0m);
        ledger.RecordEquitySample(At(1), unrealizedPnl: 5m);

        ledger.Snapshot(0m).EquityCurve.Should().HaveCount(2);
        ledger.Snapshot(0m).EquityCurve[1].Equity.Should().Be(1005m);
    }

    // ---- Failure ----

    [Fact]
    public void Create_NonPositiveInitialEquity_Throws()
    {
        Action act = () => SimulatedLedger.Create(0m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void RecordEntryFee_NegativeFee_Throws()
    {
        SimulatedLedger ledger = SimulatedLedger.Create(1000m);

        Action act = () => ledger.RecordEntryFee(-1m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void RecordExit_NullTrade_Throws()
    {
        SimulatedLedger ledger = SimulatedLedger.Create(1000m);

        Action act = () => ledger.RecordExit(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Recovery: cumulative state across multiple entries/exits ----

    [Fact]
    public void MultipleEntriesAndExits_AccumulateCorrectly()
    {
        SimulatedLedger ledger = SimulatedLedger.Create(1000m);

        ledger.RecordEntryFee(1m);
        ledger.RecordExit(new BacktestTrade(At(1), TradeSide.Sell, Price.Create(110m), Quantity.Create(1m), 1m, 10m, ExitReason.TakeProfit));
        ledger.RecordEntryFee(1m);
        ledger.RecordExit(new BacktestTrade(At(2), TradeSide.Buy, Price.Create(90m), Quantity.Create(1m), 1m, -5m, ExitReason.StopLoss));

        // 1000 - 1 (fee) + 10 - 1 (fee) - 1 (fee) - 5 - 1 (fee) = 1001
        ledger.CashEquity.Should().Be(1001m);
        ledger.TotalFees.Should().Be(4m);
        ledger.Snapshot(0m).Trades.Should().HaveCount(2);
    }
}
