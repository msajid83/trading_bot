using TradingBot.Domain.Signals;

namespace TradingBot.Domain.Tests.Signals;

public sealed class SignalNormalizationTests
{
    [Theory]
    [InlineData(0, -1)]
    [InlineData(50, 0)]
    [InlineData(100, 1)]
    [InlineData(70, 0.4)]
    public void NormalizeFromRange_KnownValues_ComputesExpectedScore(double value, double expected)
    {
        decimal result = SignalNormalization.NormalizeFromRange((decimal)value, 0m, 100m);

        result.Should().Be((decimal)expected);
    }

    [Theory]
    [InlineData(150, 1)]
    [InlineData(-50, -1)]
    public void NormalizeFromRange_ValueBeyondBounds_Clamps(double value, double expected)
    {
        decimal result = SignalNormalization.NormalizeFromRange((decimal)value, 0m, 100m);

        result.Should().Be((decimal)expected);
    }

    [Fact]
    public void NormalizeFromRange_MaxLessThanOrEqualToMin_Throws()
    {
        Action act = () => SignalNormalization.NormalizeFromRange(50m, 100m, 100m);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(50, 0.5)]
    [InlineData(-50, -0.5)]
    [InlineData(200, 1)]
    [InlineData(-200, -1)]
    public void NormalizeSigned_KnownValues_ComputesExpectedScore(double value, double expected)
    {
        decimal result = SignalNormalization.NormalizeSigned((decimal)value, 100m);

        result.Should().Be((decimal)expected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NormalizeSigned_WithNonPositiveSaturationPoint_Throws(decimal saturationPoint)
    {
        Action act = () => SignalNormalization.NormalizeSigned(10m, saturationPoint);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
