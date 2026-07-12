namespace TradingBot.Domain.Strategies;

public sealed record StrategyParameterValidationResult(bool IsValid, IReadOnlyList<string> Errors);
