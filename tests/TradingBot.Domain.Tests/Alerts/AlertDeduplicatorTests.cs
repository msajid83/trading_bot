using TradingBot.Domain.Alerts;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Alerts;

public sealed class AlertDeduplicatorTests
{
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static Alert AlertWithKey(string dedupeKey, Instant occurredAtUtc) =>
        Alert.Create(AlertSeverity.Warning, AlertCategory.Risk, dedupeKey, "Title", "Message", occurredAtUtc);

    private static Instant Plus(Instant instant, TimeSpan offset) => Instant.FromUtc(instant.Value + offset);

    // ---- Normal ----

    [Fact]
    public void ShouldSend_FirstOccurrenceOfAKey_ReturnsTrue()
    {
        var sut = new AlertDeduplicator();

        bool result = sut.ShouldSend(AlertWithKey("k1", At), At, TimeSpan.FromMinutes(15));

        result.Should().BeTrue();
    }

    [Fact]
    public void ShouldSend_SameKeyImmediatelyAgain_ReturnsFalse()
    {
        var sut = new AlertDeduplicator();
        sut.ShouldSend(AlertWithKey("k1", At), At, TimeSpan.FromMinutes(15));

        bool result = sut.ShouldSend(AlertWithKey("k1", At), At, TimeSpan.FromMinutes(15));

        result.Should().BeFalse();
    }

    [Fact]
    public void ShouldSend_DifferentKeys_BothReturnTrue()
    {
        var sut = new AlertDeduplicator();
        sut.ShouldSend(AlertWithKey("k1", At), At, TimeSpan.FromMinutes(15));

        bool result = sut.ShouldSend(AlertWithKey("k2", At), At, TimeSpan.FromMinutes(15));

        result.Should().BeTrue();
    }

    // ---- Boundary ----

    [Fact]
    public void ShouldSend_ExactlyAtTheSuppressWindowBoundary_ReturnsTrue()
    {
        var sut = new AlertDeduplicator();
        sut.ShouldSend(AlertWithKey("k1", At), At, TimeSpan.FromMinutes(15));

        bool result = sut.ShouldSend(AlertWithKey("k1", At), Plus(At, TimeSpan.FromMinutes(15)), TimeSpan.FromMinutes(15));

        result.Should().BeTrue("elapsed time meeting the window exactly is not suppressed, only elapsed time strictly less than it");
    }

    [Fact]
    public void ShouldSend_JustPastTheSuppressWindow_ReturnsTrue()
    {
        var sut = new AlertDeduplicator();
        sut.ShouldSend(AlertWithKey("k1", At), At, TimeSpan.FromMinutes(15));

        bool result = sut.ShouldSend(AlertWithKey("k1", At), Plus(At, TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1)), TimeSpan.FromMinutes(15));

        result.Should().BeTrue();
    }

    // ---- Failure ----

    [Fact]
    public void ShouldSend_NullAlert_Throws()
    {
        var sut = new AlertDeduplicator();

        Action act = () => sut.ShouldSend(null!, At, TimeSpan.FromMinutes(15));

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Concurrency ----

    [Fact]
    public void ShouldSend_ManyParallelCallsWithTheSameKey_ExactlyOneReturnsTrue()
    {
        var sut = new AlertDeduplicator();

        bool[] results = new bool[50];
        Parallel.For(0, 50, i => results[i] = sut.ShouldSend(AlertWithKey("k1", At), At, TimeSpan.FromMinutes(15)));

        results.Count(r => r).Should().Be(1);
    }

    // ---- Recovery ----

    [Fact]
    public void ShouldSend_AfterWindowElapses_AllowsTheSameKeyAgain()
    {
        var sut = new AlertDeduplicator();
        sut.ShouldSend(AlertWithKey("k1", At), At, TimeSpan.FromMinutes(15));
        sut.ShouldSend(AlertWithKey("k1", At), Plus(At, TimeSpan.FromMinutes(1)), TimeSpan.FromMinutes(15));

        bool result = sut.ShouldSend(AlertWithKey("k1", At), Plus(At, TimeSpan.FromMinutes(16)), TimeSpan.FromMinutes(15));

        result.Should().BeTrue("the suppression window is measured from the last allowed send, not the first");
    }
}
