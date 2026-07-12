using TradingBot.Domain.Strategies;

namespace TradingBot.Domain.Tests.Strategies;

internal static class StrategyManifestFixture
{
    public static StrategyManifest Unsigned(string name = "MeanReversionRsi") =>
        StrategyManifest.CreateUnsigned(
            name,
            new Version(1, 0),
            "Test Author",
            "A test strategy.",
            [StrategyParameterDefinition.Create("Period", StrategyParameterType.WholeNumber, required: false, defaultValue: "14")],
            StrategyCompatibility.Create(new Version(1, 0)));
}
