using TradingBot.Domain.Bot;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Bot;

public sealed class StartupMarkerTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void CreateForStartup_StartsUnclean()
    {
        StartupMarker marker = StartupMarker.CreateForStartup(Now(), "1.0.0");

        marker.IsCleanShutdown.Should().BeFalse();
        marker.CleanShutdownAtUtc.Should().BeNull();
    }

    [Fact]
    public void CreateForStartup_WithBlankVersion_Throws()
    {
        Action act = () => StartupMarker.CreateForStartup(Now(), " ");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void WithCleanShutdown_DoesNotMutateOriginal()
    {
        StartupMarker original = StartupMarker.CreateForStartup(Now(), "1.0.0");

        StartupMarker updated = original.WithCleanShutdown(Now());

        original.IsCleanShutdown.Should().BeFalse();
        updated.IsCleanShutdown.Should().BeTrue();
    }

    [Fact]
    public void WithCleanShutdown_PreservesStartedAtUtc()
    {
        Instant startedAt = Now();
        StartupMarker original = StartupMarker.CreateForStartup(startedAt, "1.0.0");

        StartupMarker updated = original.WithCleanShutdown(Now());

        updated.StartedAtUtc.Should().Be(startedAt);
    }

    [Fact]
    public void DetermineIfPreviousShutdownWasUnclean_NoPreviousMarker_IsFalse()
    {
        // First run ever is not a crash.
        StartupMarker.DetermineIfPreviousShutdownWasUnclean(null).Should().BeFalse();
    }

    [Fact]
    public void DetermineIfPreviousShutdownWasUnclean_PreviousMarkerCleanlyShutDown_IsFalse()
    {
        StartupMarker previous = StartupMarker.CreateForStartup(Now(), "1.0.0").WithCleanShutdown(Now());

        StartupMarker.DetermineIfPreviousShutdownWasUnclean(previous).Should().BeFalse();
    }

    [Fact]
    public void DetermineIfPreviousShutdownWasUnclean_PreviousMarkerStillDirty_IsTrue()
    {
        StartupMarker previous = StartupMarker.CreateForStartup(Now(), "1.0.0");

        StartupMarker.DetermineIfPreviousShutdownWasUnclean(previous).Should().BeTrue();
    }

    [Fact]
    public void CreateForStartup_AssignsAUniqueId()
    {
        StartupMarker first = StartupMarker.CreateForStartup(Now(), "1.0.0");
        StartupMarker second = StartupMarker.CreateForStartup(Now(), "1.0.0");

        first.Id.Should().NotBe(second.Id);
        first.Id.Should().NotBeEmpty();
    }

    [Fact]
    public void WithCleanShutdown_PreservesId()
    {
        StartupMarker original = StartupMarker.CreateForStartup(Now(), "1.0.0");

        StartupMarker updated = original.WithCleanShutdown(Now());

        updated.Id.Should().Be(original.Id);
    }

    [Fact]
    public void Reconstitute_RoundTripsAllFields()
    {
        Guid id = Guid.NewGuid();
        Instant startedAt = Now();
        Instant cleanAt = Now();

        StartupMarker marker = StartupMarker.Reconstitute(id, startedAt, isCleanShutdown: true, cleanAt, "2.0.0");

        marker.Id.Should().Be(id);
        marker.StartedAtUtc.Should().Be(startedAt);
        marker.IsCleanShutdown.Should().BeTrue();
        marker.CleanShutdownAtUtc.Should().Be(cleanAt);
        marker.ProcessVersion.Should().Be("2.0.0");
    }
}
