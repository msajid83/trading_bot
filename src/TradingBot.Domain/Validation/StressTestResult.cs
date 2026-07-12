using TradingBot.Domain.Backtesting;

namespace TradingBot.Domain.Validation;

/// <summary>One <see cref="StressScenario"/>'s backtest outcome, paired with the scenario's name for reporting.</summary>
public sealed record StressTestResult(string ScenarioName, BacktestResult Result);
