namespace TradingBot.Domain.Deployment;

/// <summary>The outcome of <see cref="WindowsSupportValidator.Validate"/>.</summary>
public sealed record WindowsSupportValidationResult(bool Supported, string Explanation);
