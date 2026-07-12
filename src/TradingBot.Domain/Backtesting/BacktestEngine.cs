using TradingBot.Domain.Candles;
using TradingBot.Domain.CircuitBreakers;
using TradingBot.Domain.Orders;
using TradingBot.Domain.PositionManagement;
using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;
using TradingBot.Domain.Sizing;
using TradingBot.Domain.Strategies;
using TradingBot.Domain.TradeIntents;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Backtesting;

/// <summary>
/// Deterministic, event-driven replay of one strategy against one symbol's historical candle
/// series — stage 28's objective in full: fees, spread, slippage, latency, and partial fills are
/// all applied by <see cref="ExecutionSimulator"/>'s fixed formulas (no randomness anywhere, so
/// reproducibility is automatic, not merely tested); "no look-ahead" is structural, not a
/// convention — see the remarks below. One position is open at a time; a new entry is only
/// evaluated while flat, matching the same discipline every strategy since stage 18 already
/// applies to itself ("at most one <c>TradeIntent</c> per evaluation").
/// </summary>
/// <remarks>
/// <b>No look-ahead</b>: at bar index <c>i</c>, the strategy is given
/// <c>candles[0..i]</c> inclusive — never <c>candles[i+1]</c> or beyond — via a freshly-sliced
/// list built each bar. There is no code path through which a later candle could reach
/// <c>IStrategy.Evaluate</c> before its own bar is processed, which is a stronger guarantee than
/// "the test suite didn't catch it": the data literally does not exist in scope yet.
/// <br/><br/>
/// <b>Position sizing, circuit breakers, and protective exits are integrated directly</b>
/// (<c>Sizing.PositionSizingEngine</c>, <c>CircuitBreakers.CircuitBreakerEngine</c>,
/// <c>PositionManagement.ProtectiveExitTracker</c>) because each needs only data a backtest
/// naturally produces (equity, closed-trade history, the intent's own stop/target).
/// <b>Pre-trade risk (stage 22) is deliberately not integrated</b>: most of its twelve checks fail
/// closed without exchange/account/order-book/regime data this stage has no faithful way to
/// synthesize, and approving nothing by default would make the check present but useless. A
/// strategy-proposed <c>TradeIntent</c> is instead accepted directly — safe specifically because
/// backtesting has no real capital at risk, the same reasoning <c>Configuration.ModeProfiles</c>
/// already applies to every no-capital-at-risk operating mode.
/// </remarks>
public static class BacktestEngine
{
    public static BacktestResult Run(BacktestConfig config)
    {
        Guard.AgainstNull(config, nameof(config));

        IReadOnlyList<Candle> candles = config.Candles;
        decimal equity = config.InitialEquity;
        decimal peakEquity = config.InitialEquity;
        decimal totalFees = 0m;

        Position? position = null;
        ProtectiveExitTracker? tracker = null;
        PendingEntry? pending = null;

        List<BacktestTrade> trades = [];
        List<EquityCurvePoint> equityCurve = [];
        List<ClosedTradeOutcome> closedTradeOutcomes = [];
        List<ActiveCooldown> activeCooldowns = [];
        SafetyStateMachine safetyMachine = SafetyStateMachine.CreateNormal(candles[0].OpenTimeUtc);

        for (int i = 0; i < candles.Count; i++)
        {
            Candle bar = candles[i];
            Instant now = bar.CloseTimeUtc;
            List<Candle> visibleCandles = candles.Take(i + 1).ToList();

            TryFillPendingEntry(config, bar, i, ref pending, ref position, ref tracker, ref equity, ref totalFees);
            TryEvaluateProtectiveExit(config, bar, now, ref position, ref tracker, ref equity, ref totalFees, trades, closedTradeOutcomes);

            if (position is null && pending is null && safetyMachine.State == SafetyState.Normal)
            {
                pending = TryProposeEntry(config, visibleCandles, now, equity, i);
            }

            RunCircuitBreakers(config, closedTradeOutcomes, equity, peakEquity, now, activeCooldowns, safetyMachine);

            peakEquity = Math.Max(peakEquity, equity);
            decimal unrealized = position is { } openPosition ? UnrealizedPnl(openPosition, bar.Close) : 0m;
            equityCurve.Add(new EquityCurvePoint(now, equity + unrealized));
        }

        if (position is { } finalPosition && tracker is { } finalTracker)
        {
            ForceCloseAtEnd(config, candles[^1], finalPosition, finalTracker, ref equity, ref totalFees, trades, closedTradeOutcomes);
        }

        return BacktestResult.Create(trades, equityCurve, config.InitialEquity, equity, totalFees);
    }

    private static void TryFillPendingEntry(
        BacktestConfig config, Candle bar, int barIndex, ref PendingEntry? pending, ref Position? position, ref ProtectiveExitTracker? tracker,
        ref decimal equity, ref decimal totalFees)
    {
        if (pending is not { } p || barIndex < p.DecisionBarIndex + config.ExecutionConfig.LatencyBars)
        {
            return;
        }

        decimal remaining = p.Order.Quantity.Value - p.Order.FilledQuantity;
        decimal fillableQuantity = ExecutionSimulator.ComputeFillableQuantity(remaining, bar.Volume, config.ExecutionConfig.MaxFillFractionOfBarVolume);

        if (fillableQuantity <= 0m)
        {
            return;
        }

        if (p.Order.State == OrderState.Submitted)
        {
            p.Order.Accept(bar.CloseTimeUtc, "Simulated exchange acceptance.");
        }

        decimal fillPrice = ExecutionSimulator.SimulateFillPrice(bar.Open, p.Order.Side, config.ExecutionConfig);
        decimal fee = ExecutionSimulator.ComputeFee(fillPrice * fillableQuantity, config.ExecutionConfig.FeeRateBasisPoints);

        Fill fill = Fill.Create(p.Order.Id, Price.Create(fillPrice), Quantity.Create(fillableQuantity), fee, config.QuoteAsset, isMaker: false, bar.CloseTimeUtc);
        p.Order.RecordFill(fill, bar.CloseTimeUtc);
        equity -= fee;
        totalFees += fee;

        PositionSide side = p.Order.Side == TradeSide.Buy ? PositionSide.Long : PositionSide.Short;

        if (position is null)
        {
            position = Position.Open(config.Symbol, side, Quantity.Create(fillableQuantity), Price.Create(fillPrice), bar.CloseTimeUtc);
            tracker = ProtectiveExitTracker.Create(position.Id, side, position.AverageEntryPrice, BuildPlan(p.Intent), bar.CloseTimeUtc);
        }
        else
        {
            position.Increase(Quantity.Create(fillableQuantity), Price.Create(fillPrice), bar.CloseTimeUtc);
        }

        pending = p.Order.State == OrderState.Filled ? null : p;
    }

    private static void TryEvaluateProtectiveExit(
        BacktestConfig config, Candle bar, Instant now, ref Position? position, ref ProtectiveExitTracker? tracker, ref decimal equity,
        ref decimal totalFees, List<BacktestTrade> trades, List<ClosedTradeOutcome> closedTradeOutcomes)
    {
        if (position is not { } pos || tracker is not { } trk)
        {
            return;
        }

        ExitDecision decision = trk.Evaluate(Price.Create(bar.Close), pos.Quantity, null, now);
        if (decision.Action == ExitActionKind.None || !trk.TryClaimExit())
        {
            return;
        }

        TradeSide exitSide = pos.Side == PositionSide.Long ? TradeSide.Sell : TradeSide.Buy;
        decimal exitQuantity = pos.Quantity.Value * decision.ExitFraction.Value;
        decimal exitPrice = ExecutionSimulator.SimulateFillPrice(bar.Close, exitSide, config.ExecutionConfig);
        decimal fee = ExecutionSimulator.ComputeFee(exitPrice * exitQuantity, config.ExecutionConfig.FeeRateBasisPoints);
        decimal realizedPnlBefore = pos.RealizedPnl;

        pos.Reduce(Quantity.Create(exitQuantity), Price.Create(exitPrice), now);
        decimal realizedPnlDelta = pos.RealizedPnl - realizedPnlBefore;
        equity += realizedPnlDelta - fee;
        totalFees += fee;

        trades.Add(new BacktestTrade(now, exitSide, Price.Create(exitPrice), Quantity.Create(exitQuantity), fee, realizedPnlDelta, MapExitReason(decision.Action)));

        if (pos.State is PositionState.Closed)
        {
            closedTradeOutcomes.Add(ClosedTradeOutcome.Create(config.Symbol, config.Strategy.Manifest.Name, pos.RealizedPnl, now));
            position = null;
            tracker = null;
        }
        else
        {
            trk.ReleaseExit();
        }
    }

    private static PendingEntry? TryProposeEntry(
        BacktestConfig config, IReadOnlyList<Candle> visibleCandles, Instant now, decimal equity, int decisionBarIndex)
    {
        var context = new StrategyContext(config.Symbol, visibleCandles, [], null, null, config.StrategyParameterValues, now);
        IReadOnlyList<TradeIntent> intents = config.Strategy.Evaluate(context);

        if (intents.Count == 0)
        {
            return null;
        }

        TradeIntent intent = intents[0];
        intent.SubmitForRiskEvaluation(now);
        intent.Approve(now, "Backtest: pre-trade risk engine is not part of this pipeline (see BacktestEngine's own doc comment); the strategy's own proposal is trusted directly since no real capital is at risk.");

        var sizingContext = new PositionSizingContext(intent, equity, config.Policy, config.Ceilings, config.SizingParameters);
        PositionSizingResult sizingResult = PositionSizingEngine.Determine(sizingContext);

        if (sizingResult.IsRejected || sizingResult.ApprovedQuantity is not { } approvedQuantity)
        {
            return null;
        }

        ClientOrderId clientOrderId = ClientOrderId.FromTradeIntent(intent.Id);
        Order order = Order.Create(clientOrderId, intent.Id, config.Symbol, intent.Side, OrderType.Market, TimeInForce.GoodTilCanceled, approvedQuantity, now);
        order.MarkSubmitted(now);

        return new PendingEntry(order, intent, decisionBarIndex);
    }

    private static void RunCircuitBreakers(
        BacktestConfig config, List<ClosedTradeOutcome> closedTradeOutcomes, decimal equity, decimal peakEquity, Instant now,
        List<ActiveCooldown> activeCooldowns, SafetyStateMachine safetyMachine)
    {
        var context = new CircuitBreakerContext(
            closedTradeOutcomes, equity, peakEquity, now, config.Policy, config.CircuitBreakerParameters, activeCooldowns, safetyMachine);
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(context);

        activeCooldowns.RemoveAll(c => !c.IsActive(now));
        activeCooldowns.AddRange(evaluation.NewCooldowns);
    }

    private static void ForceCloseAtEnd(
        BacktestConfig config, Candle lastBar, Position position, ProtectiveExitTracker tracker, ref decimal equity, ref decimal totalFees,
        List<BacktestTrade> trades, List<ClosedTradeOutcome> closedTradeOutcomes)
    {
        if (!tracker.TryClaimExit())
        {
            return;
        }

        TradeSide exitSide = position.Side == PositionSide.Long ? TradeSide.Sell : TradeSide.Buy;
        decimal exitPrice = ExecutionSimulator.SimulateFillPrice(lastBar.Close, exitSide, config.ExecutionConfig);
        decimal exitQuantity = position.Quantity.Value;
        decimal fee = ExecutionSimulator.ComputeFee(exitPrice * exitQuantity, config.ExecutionConfig.FeeRateBasisPoints);
        decimal realizedPnlBefore = position.RealizedPnl;

        position.Reduce(Quantity.Create(exitQuantity), Price.Create(exitPrice), lastBar.CloseTimeUtc);
        decimal realizedPnlDelta = position.RealizedPnl - realizedPnlBefore;
        equity += realizedPnlDelta - fee;
        totalFees += fee;

        trades.Add(new BacktestTrade(
            lastBar.CloseTimeUtc, exitSide, Price.Create(exitPrice), Quantity.Create(exitQuantity), fee, realizedPnlDelta, ExitReason.EndOfBacktest));
        closedTradeOutcomes.Add(ClosedTradeOutcome.Create(config.Symbol, config.Strategy.Manifest.Name, position.RealizedPnl, lastBar.CloseTimeUtc));
    }

    private static ProtectiveExitPlan BuildPlan(TradeIntent intent) =>
        ProtectiveExitPlan.Create(
            initialStopLossPrice: intent.StopLossPrice,
            takeProfitLevels: intent.TakeProfitPrice is { } takeProfit
                ? [ExitLevel.Create(takeProfit, Percentage.Create(1m), "TP")]
                : null);

    private static decimal UnrealizedPnl(Position position, decimal currentPrice) =>
        (position.Side == PositionSide.Long ? currentPrice - position.AverageEntryPrice.Value : position.AverageEntryPrice.Value - currentPrice)
        * position.Quantity.Value;

    private static ExitReason MapExitReason(ExitActionKind action) => action switch
    {
        ExitActionKind.StopLoss => ExitReason.StopLoss,
        ExitActionKind.TrailingStop => ExitReason.TrailingStop,
        ExitActionKind.BreakEven => ExitReason.BreakEven,
        ExitActionKind.TakeProfit => ExitReason.TakeProfit,
        ExitActionKind.TimeStop => ExitReason.TimeStop,
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown exit action."),
    };

    private sealed record PendingEntry(Order Order, TradeIntent Intent, int DecisionBarIndex);
}
