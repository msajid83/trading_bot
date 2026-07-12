using TradingBot.Domain.Backtesting;
using TradingBot.Domain.Candles;
using TradingBot.Domain.CircuitBreakers;
using TradingBot.Domain.Configuration;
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

namespace TradingBot.Domain.PaperTrading;

/// <summary>
/// Live-data simulated execution: processes exactly one newly-closed candle at a time, as it
/// would arrive from a real market-data stream, rather than replaying a whole historical array
/// like <c>Backtesting.BacktestEngine.Run</c> does. Every fill/fee/cost calculation is delegated
/// to the exact same <c>Backtesting.ExecutionSimulator</c>, <c>Sizing.PositionSizingEngine</c>,
/// <c>CircuitBreakers.CircuitBreakerEngine</c>, and <c>PositionManagement.ProtectiveExitTracker</c>
/// stage 28/23/24/26 already built and tested — this stage only supplies the incremental,
/// stateful orchestration loop those engines are called from, never a second copy of their
/// formulas. Results accumulate into a <see cref="SimulatedLedger"/> that is structurally
/// separate from any real account/balance type. No <c>Application.Execution.IOrderGatewayClient</c>
/// or any other exchange-facing type is referenced anywhere in this class — it cannot place a
/// live order even if misused, the same "no-live-order guarantee" stage 28 relies on for
/// backtesting.
/// </summary>
public sealed class PaperTradingEngine
{
    private readonly Lock _lock = new();

    private readonly Symbol _symbol;
    private readonly Asset _quoteAsset;
    private readonly IStrategy _strategy;
    private readonly IReadOnlyDictionary<string, string> _strategyParameterValues;
    private readonly TradingPolicy _policy;
    private readonly SafetyCeilings _ceilings;
    private readonly PositionSizingParameters _sizingParameters;
    private readonly CircuitBreakerParameters _circuitBreakerParameters;
    private readonly SimulatedExecutionConfig _executionConfig;
    private readonly SimulatedLedger _ledger;
    private readonly SafetyStateMachine _safetyMachine;

    private readonly List<Candle> _observedCandles = [];
    private readonly List<ClosedTradeOutcome> _closedTradeOutcomes = [];
    private readonly List<ActiveCooldown> _activeCooldowns = [];

    private Position? _position;
    private ProtectiveExitTracker? _tracker;
    private PendingEntry? _pending;
    private decimal _peakEquity;
    private int _barIndex = -1;

    private PaperTradingEngine(
        Symbol symbol, Asset quoteAsset, IStrategy strategy, IReadOnlyDictionary<string, string> strategyParameterValues,
        decimal initialEquity, TradingPolicy policy, SafetyCeilings ceilings, PositionSizingParameters sizingParameters,
        CircuitBreakerParameters circuitBreakerParameters, SimulatedExecutionConfig executionConfig, Instant startedAtUtc)
    {
        _symbol = symbol;
        _quoteAsset = quoteAsset;
        _strategy = strategy;
        _strategyParameterValues = strategyParameterValues;
        _policy = policy;
        _ceilings = ceilings;
        _sizingParameters = sizingParameters;
        _circuitBreakerParameters = circuitBreakerParameters;
        _executionConfig = executionConfig;
        _ledger = SimulatedLedger.Create(initialEquity);
        _peakEquity = initialEquity;
        _safetyMachine = SafetyStateMachine.CreateNormal(startedAtUtc);
    }

    public static PaperTradingEngine Create(
        Symbol symbol, Asset quoteAsset, IStrategy strategy, IReadOnlyDictionary<string, string> strategyParameterValues,
        decimal initialEquity, TradingPolicy policy, SafetyCeilings ceilings, PositionSizingParameters sizingParameters,
        CircuitBreakerParameters circuitBreakerParameters, SimulatedExecutionConfig executionConfig, Instant startedAtUtc)
    {
        Guard.AgainstNull(strategy, nameof(strategy));
        Guard.AgainstNull(strategyParameterValues, nameof(strategyParameterValues));
        Guard.AgainstNegativeOrZero(initialEquity, nameof(initialEquity));

        return new PaperTradingEngine(
            symbol, quoteAsset, strategy, strategyParameterValues, initialEquity, policy, ceilings, sizingParameters,
            circuitBreakerParameters, executionConfig, startedAtUtc);
    }

    /// <summary>Current ledger state — safe to call from a different thread than <see cref="ProcessBar"/>.</summary>
    public SimulatedLedgerSnapshot Ledger
    {
        get
        {
            lock (_lock)
            {
                decimal unrealized = _position is { } p ? UnrealizedPnl(p, LastClose()) : 0m;
                return _ledger.Snapshot(unrealized);
            }
        }
    }

    /// <summary>Feeds one newly-closed candle into the engine, mirroring exactly one iteration of
    /// <c>BacktestEngine.Run</c>'s per-bar loop: fill any pending entry, evaluate protective
    /// exits, propose a new entry only while flat and not halted, run circuit breakers, then
    /// record an equity sample. Every previously-observed candle stays in memory so the strategy
    /// always sees its full history-to-date, matching <c>BacktestEngine</c>'s own no-look-ahead
    /// guarantee applied incrementally instead of by slicing a pre-loaded array.</summary>
    public SimulatedLedgerSnapshot ProcessBar(Candle bar)
    {
        Guard.AgainstNull(bar, nameof(bar));

        lock (_lock)
        {
            _barIndex++;
            _observedCandles.Add(bar);
            Instant now = bar.CloseTimeUtc;

            TryFillPendingEntry(bar);
            TryEvaluateProtectiveExit(bar, now);

            if (_position is null && _pending is null && _safetyMachine.State == SafetyState.Normal)
            {
                TryProposeEntry(now);
            }

            RunCircuitBreakers(now);

            decimal unrealized = _position is { } p ? UnrealizedPnl(p, bar.Close) : 0m;
            _peakEquity = Math.Max(_peakEquity, _ledger.CashEquity + unrealized);
            _ledger.RecordEquitySample(now, unrealized);

            return _ledger.Snapshot(unrealized);
        }
    }

    private decimal LastClose() => _observedCandles.Count == 0 ? 0m : _observedCandles[^1].Close;

    private void TryFillPendingEntry(Candle bar)
    {
        if (_pending is not { } p || _barIndex < p.DecisionBarIndex + _executionConfig.LatencyBars)
        {
            return;
        }

        decimal remaining = p.Order.Quantity.Value - p.Order.FilledQuantity;
        decimal fillableQuantity = ExecutionSimulator.ComputeFillableQuantity(remaining, bar.Volume, _executionConfig.MaxFillFractionOfBarVolume);

        if (fillableQuantity <= 0m)
        {
            return;
        }

        if (p.Order.State == OrderState.Submitted)
        {
            p.Order.Accept(bar.CloseTimeUtc, "Simulated paper-trading acceptance.");
        }

        decimal fillPrice = ExecutionSimulator.SimulateFillPrice(bar.Open, p.Order.Side, _executionConfig);
        decimal fee = ExecutionSimulator.ComputeFee(fillPrice * fillableQuantity, _executionConfig.FeeRateBasisPoints);

        Fill fill = Fill.Create(p.Order.Id, Price.Create(fillPrice), Quantity.Create(fillableQuantity), fee, _quoteAsset, isMaker: false, bar.CloseTimeUtc);
        p.Order.RecordFill(fill, bar.CloseTimeUtc);
        _ledger.RecordEntryFee(fee);

        PositionSide side = p.Order.Side == TradeSide.Buy ? PositionSide.Long : PositionSide.Short;

        if (_position is null)
        {
            _position = Position.Open(_symbol, side, Quantity.Create(fillableQuantity), Price.Create(fillPrice), bar.CloseTimeUtc);
            _tracker = ProtectiveExitTracker.Create(_position.Id, side, _position.AverageEntryPrice, BuildPlan(p.Intent), bar.CloseTimeUtc);
        }
        else
        {
            _position.Increase(Quantity.Create(fillableQuantity), Price.Create(fillPrice), bar.CloseTimeUtc);
        }

        _pending = p.Order.State == OrderState.Filled ? null : p;
    }

    private void TryEvaluateProtectiveExit(Candle bar, Instant now)
    {
        if (_position is not { } pos || _tracker is not { } trk)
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
        decimal exitPrice = ExecutionSimulator.SimulateFillPrice(bar.Close, exitSide, _executionConfig);
        decimal fee = ExecutionSimulator.ComputeFee(exitPrice * exitQuantity, _executionConfig.FeeRateBasisPoints);
        decimal realizedPnlBefore = pos.RealizedPnl;

        pos.Reduce(Quantity.Create(exitQuantity), Price.Create(exitPrice), now);
        decimal realizedPnlDelta = pos.RealizedPnl - realizedPnlBefore;

        _ledger.RecordExit(new BacktestTrade(
            now, exitSide, Price.Create(exitPrice), Quantity.Create(exitQuantity), fee, realizedPnlDelta, MapExitReason(decision.Action)));

        if (pos.State is PositionState.Closed)
        {
            _closedTradeOutcomes.Add(ClosedTradeOutcome.Create(_symbol, _strategy.Manifest.Name, pos.RealizedPnl, now));
            _position = null;
            _tracker = null;
        }
        else
        {
            trk.ReleaseExit();
        }
    }

    private void TryProposeEntry(Instant now)
    {
        var context = new StrategyContext(_symbol, [.. _observedCandles], [], null, null, _strategyParameterValues, now);
        IReadOnlyList<TradeIntent> intents = _strategy.Evaluate(context);

        if (intents.Count == 0)
        {
            return;
        }

        TradeIntent intent = intents[0];
        intent.SubmitForRiskEvaluation(now);
        intent.Approve(
            now,
            "Paper trading: pre-trade risk engine is not part of this pipeline (mirrors BacktestEngine — see PaperTradingEngine's own doc comment); the strategy's own proposal is trusted directly since no real capital is at risk.");

        var sizingContext = new PositionSizingContext(intent, _ledger.CashEquity, _policy, _ceilings, _sizingParameters);
        PositionSizingResult sizingResult = PositionSizingEngine.Determine(sizingContext);

        if (sizingResult.IsRejected || sizingResult.ApprovedQuantity is not { } approvedQuantity)
        {
            return;
        }

        ClientOrderId clientOrderId = ClientOrderId.FromTradeIntent(intent.Id);
        Order order = Order.Create(clientOrderId, intent.Id, _symbol, intent.Side, OrderType.Market, TimeInForce.GoodTilCanceled, approvedQuantity, now);
        order.MarkSubmitted(now);

        _pending = new PendingEntry(order, intent, _barIndex);
    }

    private void RunCircuitBreakers(Instant now)
    {
        decimal unrealized = _position is { } p ? UnrealizedPnl(p, LastClose()) : 0m;
        var context = new CircuitBreakerContext(
            _closedTradeOutcomes, _ledger.CashEquity + unrealized, _peakEquity, now, _policy, _circuitBreakerParameters, _activeCooldowns,
            _safetyMachine);
        CircuitBreakerEvaluation evaluation = CircuitBreakerEngine.Evaluate(context);

        _activeCooldowns.RemoveAll(c => !c.IsActive(now));
        _activeCooldowns.AddRange(evaluation.NewCooldowns);
    }

    private static ProtectiveExitPlan BuildPlan(TradeIntent intent) =>
        ProtectiveExitPlan.Create(
            initialStopLossPrice: intent.StopLossPrice,
            takeProfitLevels: intent.TakeProfitPrice is { } takeProfit
                ? [ExitLevel.Create(takeProfit, Percentage.Create(1m), "TP")]
                : null);

    private static ExitReason MapExitReason(ExitActionKind action) => action switch
    {
        ExitActionKind.StopLoss => ExitReason.StopLoss,
        ExitActionKind.TrailingStop => ExitReason.TrailingStop,
        ExitActionKind.BreakEven => ExitReason.BreakEven,
        ExitActionKind.TakeProfit => ExitReason.TakeProfit,
        ExitActionKind.TimeStop => ExitReason.TimeStop,
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown exit action."),
    };

    private static decimal UnrealizedPnl(Position position, decimal currentPrice) =>
        (position.Side == PositionSide.Long ? currentPrice - position.AverageEntryPrice.Value : position.AverageEntryPrice.Value - currentPrice)
        * position.Quantity.Value;

    private sealed record PendingEntry(Order Order, TradeIntent Intent, int DecisionBarIndex);
}
