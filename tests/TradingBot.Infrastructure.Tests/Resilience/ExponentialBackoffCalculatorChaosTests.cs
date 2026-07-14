using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Resilience;

public sealed class ExponentialBackoffCalculatorChaosTests
{
    // ---- Normal ----

    [Fact]
    public void ComputeDelay_FirstAttempt_IsRoughlyTheBaseDelay()
    {
        TimeSpan delay = ExponentialBackoffCalculator.ComputeDelay(TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(30), attempt: 1);

        delay.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(400)).And.BeLessThanOrEqualTo(TimeSpan.FromMilliseconds(600));
    }

    // ---- Boundary/failure: sustained-outage chaos — attempt counts far beyond any real retry budget ----

    [Theory]
    [InlineData(50)]
    [InlineData(1000)]
    [InlineData(int.MaxValue)]
    public void ComputeDelay_ExtremeAttemptCounts_NeverExceedsMaxDelayAndNeverThrows(int attempt)
    {
        TimeSpan maxDelay = TimeSpan.FromSeconds(10);

        TimeSpan delay = ExponentialBackoffCalculator.ComputeDelay(TimeSpan.FromMilliseconds(500), maxDelay, attempt);

        // Math.Pow(2, attempt-1) overflows to double.PositiveInfinity well before attempt reaches
        // int.MaxValue; Math.Min against a finite maxDelay must still produce a sane, capped,
        // non-negative result rather than propagating NaN/Infinity into a Task.Delay call.
        delay.Should().BeGreaterThanOrEqualTo(TimeSpan.Zero);
        delay.Should().BeLessThanOrEqualTo(maxDelay * 1.2);
    }

    [Fact]
    public void ComputeDelay_ZeroBaseDelay_NeverThrows()
    {
        TimeSpan delay = ExponentialBackoffCalculator.ComputeDelay(TimeSpan.Zero, TimeSpan.FromSeconds(10), attempt: 5);

        delay.Should().Be(TimeSpan.Zero);
    }

    // ---- Soak: repeated calls stay within the jitter envelope every time ----

    [Fact]
    public void ComputeDelay_ManyRepeatedCallsAtTheSameAttempt_AlwaysStaysWithinTheDocumentedJitterEnvelope()
    {
        TimeSpan baseDelay = TimeSpan.FromSeconds(1);
        TimeSpan maxDelay = TimeSpan.FromSeconds(30);

        for (int i = 0; i < 2000; i++)
        {
            TimeSpan delay = ExponentialBackoffCalculator.ComputeDelay(baseDelay, maxDelay, attempt: 2);

            // attempt 2 → uncapped exponential is 2x base (2s); +/-20% jitter bounds it to [1.6s, 2.4s].
            delay.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(1590)).And.BeLessThanOrEqualTo(TimeSpan.FromMilliseconds(2410));
        }
    }
}
