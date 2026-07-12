namespace TradingBot.Domain.Microstructure;

public sealed record DataQualityAssessment(DataQualityLevel Level, IReadOnlyList<string> Issues);
