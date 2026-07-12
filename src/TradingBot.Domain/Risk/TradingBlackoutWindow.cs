using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Risk;

/// <summary>
/// A recurring weekly window, in UTC, during which new trades must not be initiated (e.g. around
/// scheduled exchange maintenance, illiquid low-volume hours, or a known high-impact news
/// release). <see cref="StartUtc"/>/<see cref="EndUtc"/> are times-of-day within
/// <see cref="Day"/>; a window does not span midnight — an operator wanting to block, say,
/// 23:00-02:00 UTC configures two windows.
/// </summary>
public readonly record struct TradingBlackoutWindow
{
    private TradingBlackoutWindow(DayOfWeek day, TimeSpan startUtc, TimeSpan endUtc)
    {
        Day = day;
        StartUtc = startUtc;
        EndUtc = endUtc;
    }

    public DayOfWeek Day { get; }

    public TimeSpan StartUtc { get; }

    public TimeSpan EndUtc { get; }

    public static TradingBlackoutWindow Create(DayOfWeek day, TimeSpan startUtc, TimeSpan endUtc)
    {
        if (startUtc < TimeSpan.Zero || startUtc >= TimeSpan.FromHours(24))
        {
            throw new ArgumentOutOfRangeException(nameof(startUtc), startUtc, "Value must be within a single day.");
        }

        if (endUtc <= TimeSpan.Zero || endUtc > TimeSpan.FromHours(24))
        {
            throw new ArgumentOutOfRangeException(nameof(endUtc), endUtc, "Value must be within a single day.");
        }

        if (endUtc <= startUtc)
        {
            throw new ArgumentException(
                $"endUtc ({endUtc}) must be after startUtc ({startUtc}); windows do not span midnight.",
                nameof(endUtc));
        }

        return new TradingBlackoutWindow(day, startUtc, endUtc);
    }

    public bool Contains(Instant instant)
    {
        DateTimeOffset value = instant.Value;
        if (value.DayOfWeek != Day)
        {
            return false;
        }

        TimeSpan timeOfDay = value.TimeOfDay;
        return timeOfDay >= StartUtc && timeOfDay < EndUtc;
    }
}
