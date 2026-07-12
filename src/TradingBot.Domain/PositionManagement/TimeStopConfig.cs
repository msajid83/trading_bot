namespace TradingBot.Domain.PositionManagement;

/// <summary>Configuration for a time-based exit: close the position once it has been open at
/// least <see cref="MaxDuration"/>, regardless of price, if no stop or take-profit fired
/// first.</summary>
public sealed record TimeStopConfig
{
    private TimeStopConfig(TimeSpan maxDuration)
    {
        MaxDuration = maxDuration;
    }

    public TimeSpan MaxDuration { get; }

    public static TimeStopConfig Create(TimeSpan maxDuration)
    {
        if (maxDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDuration), maxDuration, "Value must be strictly positive.");
        }

        return new TimeStopConfig(maxDuration);
    }
}
