using TradingBot.Domain.Indicators;
using TradingBot.Domain.PriceAction;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Tests.Indicators;

namespace TradingBot.Domain.Tests.PriceAction;

public sealed class DivergenceDetectorTests
{
    private static Instant At(int minute) => CandleFixture.At(minute);

    [Fact]
    public void Detect_PriceLowerLowWithOscillatorHigherLow_ReportsRegularBullish()
    {
        List<SwingPoint> swings = [new SwingPoint(At(0), 100m, SwingPointType.Low), new SwingPoint(At(1), 90m, SwingPointType.Low)];
        List<IndicatorPoint> oscillator = [new IndicatorPoint(At(0), 30m), new IndicatorPoint(At(1), 40m)];

        IReadOnlyList<DivergenceSignal> result = DivergenceDetector.Detect(swings, oscillator);

        result.Should().ContainSingle();
        result[0].Type.Should().Be(DivergenceType.RegularBullish);
        result[0].Timestamp.Should().Be(At(1));
    }

    [Fact]
    public void Detect_PriceHigherHighWithOscillatorLowerHigh_ReportsRegularBearish()
    {
        List<SwingPoint> swings = [new SwingPoint(At(0), 100m, SwingPointType.High), new SwingPoint(At(1), 110m, SwingPointType.High)];
        List<IndicatorPoint> oscillator = [new IndicatorPoint(At(0), 70m), new IndicatorPoint(At(1), 60m)];

        IReadOnlyList<DivergenceSignal> result = DivergenceDetector.Detect(swings, oscillator);

        result.Should().ContainSingle();
        result[0].Type.Should().Be(DivergenceType.RegularBearish);
    }

    [Fact]
    public void Detect_PriceHigherLowWithOscillatorLowerLow_ReportsHiddenBullish()
    {
        List<SwingPoint> swings = [new SwingPoint(At(0), 90m, SwingPointType.Low), new SwingPoint(At(1), 95m, SwingPointType.Low)];
        List<IndicatorPoint> oscillator = [new IndicatorPoint(At(0), 40m), new IndicatorPoint(At(1), 30m)];

        IReadOnlyList<DivergenceSignal> result = DivergenceDetector.Detect(swings, oscillator);

        result.Should().ContainSingle();
        result[0].Type.Should().Be(DivergenceType.HiddenBullish);
    }

    [Fact]
    public void Detect_PriceLowerHighWithOscillatorHigherHigh_ReportsHiddenBearish()
    {
        List<SwingPoint> swings = [new SwingPoint(At(0), 110m, SwingPointType.High), new SwingPoint(At(1), 105m, SwingPointType.High)];
        List<IndicatorPoint> oscillator = [new IndicatorPoint(At(0), 60m), new IndicatorPoint(At(1), 70m)];

        IReadOnlyList<DivergenceSignal> result = DivergenceDetector.Detect(swings, oscillator);

        result.Should().ContainSingle();
        result[0].Type.Should().Be(DivergenceType.HiddenBearish);
    }

    [Fact]
    public void Detect_SwingWithNoMatchingOscillatorTimestamp_IsSkipped()
    {
        List<SwingPoint> swings = [new SwingPoint(At(0), 100m, SwingPointType.Low), new SwingPoint(At(1), 90m, SwingPointType.Low)];
        List<IndicatorPoint> oscillator = [new IndicatorPoint(At(0), 30m)]; // no entry at At(1)

        IReadOnlyList<DivergenceSignal> result = DivergenceDetector.Detect(swings, oscillator);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Detect_SamePriceAndOscillatorDirection_IsNotDivergence()
    {
        List<SwingPoint> swings = [new SwingPoint(At(0), 100m, SwingPointType.Low), new SwingPoint(At(1), 90m, SwingPointType.Low)];
        List<IndicatorPoint> oscillator = [new IndicatorPoint(At(0), 30m), new IndicatorPoint(At(1), 20m)]; // also lower - confirms, doesn't diverge

        IReadOnlyList<DivergenceSignal> result = DivergenceDetector.Detect(swings, oscillator);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Detect_WithNullSwings_Throws()
    {
        Action act = () => DivergenceDetector.Detect(null!, []);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Detect_WithNullOscillator_Throws()
    {
        Action act = () => DivergenceDetector.Detect([], null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
