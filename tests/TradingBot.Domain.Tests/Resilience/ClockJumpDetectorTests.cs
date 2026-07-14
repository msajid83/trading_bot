using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Resilience;

public sealed class ClockJumpDetectorTests
{
    private static readonly Instant Baseline = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static Instant Plus(Instant instant, TimeSpan offset) => Instant.FromUtc(instant.Value + offset);

    // ---- Normal ----

    [Fact]
    public void Observe_FirstCall_NeverReportsAJump()
    {
        var sut = new ClockJumpDetector(maxForwardJump: TimeSpan.FromMinutes(5));

        ClockJumpFinding? finding = sut.Observe(Baseline);

        finding.Should().BeNull();
    }

    [Fact]
    public void Observe_NormalOneSecondCadence_NeverReportsAJump()
    {
        var sut = new ClockJumpDetector(maxForwardJump: TimeSpan.FromMinutes(5));
        sut.Observe(Baseline);

        ClockJumpFinding? finding = sut.Observe(Plus(Baseline, TimeSpan.FromSeconds(1)));

        finding.Should().BeNull();
    }

    // ---- Failure: backward jump ----

    [Fact]
    public void Observe_AnyBackwardMovement_ReportsABackwardJump()
    {
        var sut = new ClockJumpDetector(maxForwardJump: TimeSpan.FromMinutes(5));
        sut.Observe(Baseline);

        ClockJumpFinding? finding = sut.Observe(Plus(Baseline, TimeSpan.FromMilliseconds(-1)));

        finding.Should().NotBeNull();
        finding!.Direction.Should().Be(ClockJumpDirection.Backward);
        finding.Delta.Should().BeLessThan(TimeSpan.Zero);
    }

    [Fact]
    public void Observe_LargeBackwardJump_ReportsItWithTheFullMagnitude()
    {
        var sut = new ClockJumpDetector(maxForwardJump: TimeSpan.FromMinutes(5));
        sut.Observe(Baseline);

        ClockJumpFinding? finding = sut.Observe(Plus(Baseline, TimeSpan.FromHours(-1)));

        finding!.Delta.Should().Be(TimeSpan.FromHours(-1));
    }

    // ---- Boundary: forward jump ----

    [Fact]
    public void Observe_ExactlyAtMaxForwardJump_DoesNotReport()
    {
        var sut = new ClockJumpDetector(maxForwardJump: TimeSpan.FromMinutes(5));
        sut.Observe(Baseline);

        ClockJumpFinding? finding = sut.Observe(Plus(Baseline, TimeSpan.FromMinutes(5)));

        finding.Should().BeNull("only a delta strictly greater than the tolerance is a jump");
    }

    [Fact]
    public void Observe_JustPastMaxForwardJump_ReportsAForwardJump()
    {
        var sut = new ClockJumpDetector(maxForwardJump: TimeSpan.FromMinutes(5));
        sut.Observe(Baseline);

        ClockJumpFinding? finding = sut.Observe(Plus(Baseline, TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1)));

        finding.Should().NotBeNull();
        finding!.Direction.Should().Be(ClockJumpDirection.Forward);
    }

    // ---- Recovery: a jump doesn't taint future observations ----

    [Fact]
    public void Observe_AfterAJump_SubsequentNormalCadenceReportsNothing()
    {
        var sut = new ClockJumpDetector(maxForwardJump: TimeSpan.FromMinutes(5));
        sut.Observe(Baseline);
        Instant jumped = Plus(Baseline, TimeSpan.FromHours(2));
        sut.Observe(jumped);

        ClockJumpFinding? finding = sut.Observe(Plus(jumped, TimeSpan.FromSeconds(1)));

        finding.Should().BeNull();
    }

    // ---- Concurrency ----

    [Fact]
    public void Observe_ManyParallelCallsAtTheSameInstant_NeverThrowsAndReportsAtMostOnePerPair()
    {
        var sut = new ClockJumpDetector(maxForwardJump: TimeSpan.FromMinutes(5));
        sut.Observe(Baseline);

        // All observers report roughly "now" concurrently — none should be more than a normal
        // tick apart, so no finding is expected, and no exception should surface from the shared
        // lock-protected state under contention.
        Instant now = Plus(Baseline, TimeSpan.FromMilliseconds(500));
        ClockJumpFinding?[] results = new ClockJumpFinding?[50];

        Parallel.For(0, 50, i => results[i] = sut.Observe(now));

        results.Should().OnlyContain(f => f == null, "every concurrent call observes the same instant, so no pair can differ enough to be a jump");
    }
}
