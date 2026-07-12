using TradingBot.Domain.PriceAction;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.PriceAction;

public sealed class SupportResistanceDetectorTests
{
    private static Instant At(int minute) => TradingBot.Domain.Tests.Indicators.CandleFixture.At(minute);

    [Fact]
    public void Detect_NearbyLows_ClusterIntoOneSupportLevel()
    {
        List<SwingPoint> swings =
        [
            new SwingPoint(At(0), 100m, SwingPointType.Low),
            new SwingPoint(At(1), 100.5m, SwingPointType.Low),
        ];

        IReadOnlyList<SupportResistanceLevel> result = SupportResistanceDetector.Detect(swings, tolerancePercent: 1m);

        result.Should().ContainSingle();
        result[0].Kind.Should().Be(SupportResistanceKind.Support);
        result[0].Price.Should().Be(100.25m);
        result[0].TouchCount.Should().Be(2);
    }

    [Fact]
    public void Detect_PriceGapBeyondTolerance_CreatesSeparateLevels()
    {
        List<SwingPoint> swings =
        [
            new SwingPoint(At(0), 100m, SwingPointType.Low),
            new SwingPoint(At(1), 100.5m, SwingPointType.Low),
            new SwingPoint(At(2), 105m, SwingPointType.Low),
        ];

        IReadOnlyList<SupportResistanceLevel> result = SupportResistanceDetector.Detect(swings, tolerancePercent: 1m);

        result.Should().HaveCount(2);
        result[0].Price.Should().Be(100.25m);
        result[0].TouchCount.Should().Be(2);
        result[1].Price.Should().Be(105m);
        result[1].TouchCount.Should().Be(1);
    }

    [Fact]
    public void Detect_SeparatesSupportFromResistance()
    {
        List<SwingPoint> swings =
        [
            new SwingPoint(At(0), 50m, SwingPointType.Low),
            new SwingPoint(At(1), 150m, SwingPointType.High),
        ];

        IReadOnlyList<SupportResistanceLevel> result = SupportResistanceDetector.Detect(swings, tolerancePercent: 1m);

        result.Should().HaveCount(2);
        result.Should().ContainSingle(l => l.Kind == SupportResistanceKind.Support && l.Price == 50m);
        result.Should().ContainSingle(l => l.Kind == SupportResistanceKind.Resistance && l.Price == 150m);
    }

    [Fact]
    public void Detect_WithEmptySwings_ReturnsEmpty()
    {
        IReadOnlyList<SupportResistanceLevel> result = SupportResistanceDetector.Detect([]);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Detect_WithNullSwings_Throws()
    {
        Action act = () => SupportResistanceDetector.Detect(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Detect_WithNonPositiveTolerance_Throws()
    {
        Action act = () => SupportResistanceDetector.Detect([], tolerancePercent: 0m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
