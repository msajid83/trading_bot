using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Exchange;

/// <summary>
/// A single server-time observation, paired with the local request/response timestamps needed to
/// estimate clock drift the same way NTP does: the server's reported instant is compared against
/// the midpoint of when the request was sent and the response was received, which cancels out
/// most of the one-way network latency rather than comparing against either endpoint alone.
/// docs_governance/09_Operational_Safety_Policy.md lists clock drift as an explicit pause/halt
/// trigger; this is the first stage with a real exchange time source to measure it against.
/// </summary>
public sealed record ExchangeTimeSample
{
    private ExchangeTimeSample(Instant localRequestSentAtUtc, Instant localResponseReceivedAtUtc, Instant serverTimeUtc)
    {
        LocalRequestSentAtUtc = localRequestSentAtUtc;
        LocalResponseReceivedAtUtc = localResponseReceivedAtUtc;
        ServerTimeUtc = serverTimeUtc;
    }

    public Instant LocalRequestSentAtUtc { get; }

    public Instant LocalResponseReceivedAtUtc { get; }

    public Instant ServerTimeUtc { get; }

    /// <summary>Positive means the server clock is ahead of the local clock.</summary>
    public double EstimatedDriftMilliseconds
    {
        get
        {
            DateTimeOffset midpoint = LocalRequestSentAtUtc.Value
                + TimeSpan.FromTicks((LocalResponseReceivedAtUtc.Value - LocalRequestSentAtUtc.Value).Ticks / 2);
            return (ServerTimeUtc.Value - midpoint).TotalMilliseconds;
        }
    }

    public static ExchangeTimeSample Create(Instant localRequestSentAtUtc, Instant localResponseReceivedAtUtc, Instant serverTimeUtc)
    {
        if (localResponseReceivedAtUtc.Value < localRequestSentAtUtc.Value)
        {
            throw new ArgumentException(
                "The response cannot have been received before the request was sent.", nameof(localResponseReceivedAtUtc));
        }

        return new ExchangeTimeSample(localRequestSentAtUtc, localResponseReceivedAtUtc, serverTimeUtc);
    }
}
