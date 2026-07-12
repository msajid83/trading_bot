using TradingBot.Domain.Primitives;
using TradingBot.Domain.Signals;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Signals;

public sealed class SignalReadingTests
{
    private static readonly SignalSourceId Rsi14 = SignalSourceId.Create("RSI-14");
    private static readonly Instant Now = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Create_ValidValues_PopulatesFields()
    {
        SignalReading reading = SignalReading.Create(Rsi14, 0.6m, Percentage.Create(0.9m), Now, "RSI is elevated.");

        reading.SourceId.Should().Be(Rsi14);
        reading.Score.Should().Be(0.6m);
        reading.Confidence.Value.Should().Be(0.9m);
        reading.ObservedAtUtc.Should().Be(Now);
        reading.Rationale.Should().Be("RSI is elevated.");
        reading.IsInvalidated.Should().BeFalse();
        reading.InvalidationReason.Should().BeNull();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void Create_WithBoundaryScores_Succeeds(decimal score)
    {
        SignalReading reading = SignalReading.Create(Rsi14, score, Percentage.Create(1m), Now, "rationale");

        reading.Score.Should().Be(score);
    }

    [Theory]
    [InlineData(1.0001)]
    [InlineData(-1.0001)]
    public void Create_WithOutOfRangeScore_Throws(double score)
    {
        Action act = () => SignalReading.Create(Rsi14, (decimal)score, Percentage.Create(1m), Now, "rationale");

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithBlankRationale_Throws()
    {
        Action act = () => SignalReading.Create(Rsi14, 0m, Percentage.Create(1m), Now, " ");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void WithInvalidation_SetsFlagAndReasonWhilePreservingOtherFields()
    {
        SignalReading reading = SignalReading.Create(Rsi14, 0.6m, Percentage.Create(0.9m), Now, "RSI is elevated.");

        SignalReading invalidated = reading.WithInvalidation("Swing level broke.");

        invalidated.IsInvalidated.Should().BeTrue();
        invalidated.InvalidationReason.Should().Be("Swing level broke.");
        invalidated.Score.Should().Be(reading.Score);
        invalidated.SourceId.Should().Be(reading.SourceId);
        invalidated.Rationale.Should().Be(reading.Rationale);
    }

    [Fact]
    public void WithInvalidation_WithBlankReason_Throws()
    {
        SignalReading reading = SignalReading.Create(Rsi14, 0m, Percentage.Create(1m), Now, "rationale");

        Action act = () => reading.WithInvalidation(" ");

        act.Should().Throw<ArgumentException>();
    }
}
