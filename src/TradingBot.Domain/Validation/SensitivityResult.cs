namespace TradingBot.Domain.Validation;

/// <summary>
/// The effect of perturbing one numeric strategy parameter on a backtest's final equity.
/// <see cref="PerturbationFraction"/> and <see cref="PercentChange"/> are plain fractional
/// <c>decimal</c>s, not <see cref="ValueObjects.Percentage"/>, because both can be negative or
/// exceed 1 (a parameter can be perturbed downward, and equity can more than double) — outside
/// <see cref="ValueObjects.Percentage"/>'s deliberately bounded [0, 1] range.
/// </summary>
public sealed record SensitivityResult(
    string ParameterName,
    decimal PerturbationFraction,
    decimal BaseFinalEquity,
    decimal PerturbedFinalEquity,
    decimal PercentChange);
