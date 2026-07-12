using TradingBot.Domain.Primitives;
using TradingBot.Domain.Risk;

namespace TradingBot.Domain.Tests.Risk;

public sealed class TradingScheduleTests
{
    private static Instant At(DayOfWeek day, int hour, int minute)
    {
        // 2026-01-05 is a Monday, so DayOfWeek + offset gives a deterministic date for any day.
        var monday = new DateTimeOffset(2026, 1, 5, 0, 0, 0, TimeSpan.Zero);
        int offset = ((int)day - (int)DayOfWeek.Monday + 7) % 7;
        return Instant.FromUtc(monday.AddDays(offset).AddHours(hour).AddMinutes(minute));
    }

    [Fact]
    public void Unrestricted_HasNoBlackoutWindows_AlwaysWithinSchedule()
    {
        TradingSchedule.Unrestricted.IsWithinSchedule(At(DayOfWeek.Sunday, 3, 0)).Should().BeTrue();
    }

    [Fact]
    public void IsWithinSchedule_TimeInsideWindow_ReturnsFalse()
    {
        TradingSchedule schedule = TradingSchedule.Create(
            [TradingBlackoutWindow.Create(DayOfWeek.Friday, TimeSpan.FromHours(21), TimeSpan.FromHours(23))]);

        schedule.IsWithinSchedule(At(DayOfWeek.Friday, 22, 0)).Should().BeFalse();
    }

    [Fact]
    public void IsWithinSchedule_AtWindowStart_ReturnsFalse_InclusiveLowerBound()
    {
        TradingSchedule schedule = TradingSchedule.Create(
            [TradingBlackoutWindow.Create(DayOfWeek.Friday, TimeSpan.FromHours(21), TimeSpan.FromHours(23))]);

        schedule.IsWithinSchedule(At(DayOfWeek.Friday, 21, 0)).Should().BeFalse();
    }

    [Fact]
    public void IsWithinSchedule_AtWindowEnd_ReturnsTrue_ExclusiveUpperBound()
    {
        TradingSchedule schedule = TradingSchedule.Create(
            [TradingBlackoutWindow.Create(DayOfWeek.Friday, TimeSpan.FromHours(21), TimeSpan.FromHours(23))]);

        schedule.IsWithinSchedule(At(DayOfWeek.Friday, 23, 0)).Should().BeTrue();
    }

    [Fact]
    public void IsWithinSchedule_SameTimeDifferentDay_ReturnsTrue()
    {
        TradingSchedule schedule = TradingSchedule.Create(
            [TradingBlackoutWindow.Create(DayOfWeek.Friday, TimeSpan.FromHours(21), TimeSpan.FromHours(23))]);

        schedule.IsWithinSchedule(At(DayOfWeek.Saturday, 22, 0)).Should().BeTrue();
    }

    [Fact]
    public void Create_EndAtOrBeforeStart_Throws()
    {
        Action act = () => TradingBlackoutWindow.Create(DayOfWeek.Monday, TimeSpan.FromHours(10), TimeSpan.FromHours(10));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_MultipleWindows_AnyMatchBlocks()
    {
        TradingSchedule schedule = TradingSchedule.Create(
        [
            TradingBlackoutWindow.Create(DayOfWeek.Saturday, TimeSpan.Zero, TimeSpan.FromHours(24)),
            TradingBlackoutWindow.Create(DayOfWeek.Sunday, TimeSpan.Zero, TimeSpan.FromHours(24)),
        ]);

        schedule.IsWithinSchedule(At(DayOfWeek.Saturday, 12, 0)).Should().BeFalse();
        schedule.IsWithinSchedule(At(DayOfWeek.Sunday, 12, 0)).Should().BeFalse();
        schedule.IsWithinSchedule(At(DayOfWeek.Monday, 12, 0)).Should().BeTrue();
    }
}
