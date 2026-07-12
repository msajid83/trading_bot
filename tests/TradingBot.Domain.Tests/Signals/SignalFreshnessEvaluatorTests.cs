using TradingBot.Domain.Primitives;
using TradingBot.Domain.Signals;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Signals;

public sealed class SignalFreshnessEvaluatorTests
{
    private static readonly SignalSourceId Rsi14 = SignalSourceId.Create("RSI-14");

    private static Instant At(int seconds) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(seconds));

    private static SignalReading Reading(int observedAtSeconds) =>
        SignalReading.Create(Rsi14, 0m, Percentage.Create(1m), At(observedAtSeconds), "rationale");

    [Fact]
    public void IsFresh_WithinMaxAge_ReturnsTrue()
    {
        SignalReading reading = Reading(0);

        SignalFreshnessEvaluator.IsFresh(reading, At(3), TimeSpan.FromSeconds(5)).Should().BeTrue();
    }

    [Fact]
    public void IsFresh_ExactlyAtMaxAge_ReturnsTrue()
    {
        SignalReading reading = Reading(0);

        SignalFreshnessEvaluator.IsFresh(reading, At(5), TimeSpan.FromSeconds(5)).Should().BeTrue();
    }

    [Fact]
    public void IsFresh_BeyondMaxAge_ReturnsFalse()
    {
        SignalReading reading = Reading(0);

        SignalFreshnessEvaluator.IsFresh(reading, At(6), TimeSpan.FromSeconds(5)).Should().BeFalse();
    }

    [Fact]
    public void IsFresh_InvalidatedReading_ReturnsFalseEvenIfRecent()
    {
        SignalReading reading = Reading(0).WithInvalidation("reason");

        SignalFreshnessEvaluator.IsFresh(reading, At(0), TimeSpan.FromSeconds(5)).Should().BeFalse();
    }

    [Fact]
    public void IsFresh_WithNullReading_Throws()
    {
        Action act = () => SignalFreshnessEvaluator.IsFresh(null!, At(0), TimeSpan.FromSeconds(5));

        act.Should().Throw<ArgumentNullException>();
    }
}
