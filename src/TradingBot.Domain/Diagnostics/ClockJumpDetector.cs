using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Diagnostics;

/// <summary>
/// Detects the system clock itself jumping — not drift against the exchange's clock (that is
/// <c>ExchangeClockDriftReadinessCheck</c>'s job, comparing to a remote reference), but the local
/// wall clock moving in a way two consecutive <see cref="Observe"/> calls should never see: any
/// backward movement at all (this system assumes <see cref="Instant"/> readings are
/// monotonically non-decreasing — every log line, candle timestamp, and audit entry implicitly
/// relies on that), or a forward jump larger than <paramref name="maxForwardJump"/> (a resumed VM,
/// a large NTP correction, or a manual clock change — legitimate causes exist, but the platform
/// should know it happened rather than silently treating a five-minute gap as a normal one-second
/// heartbeat tick). Stateful and thread-safe so a single instance can be shared by one periodic
/// caller; the first <see cref="Observe"/> call establishes a baseline and never reports a jump.
/// </summary>
public sealed class ClockJumpDetector(TimeSpan maxForwardJump)
{
    private readonly Lock _lock = new();
    private Instant? _lastObserved;

    public ClockJumpFinding? Observe(Instant now)
    {
        lock (_lock)
        {
            ClockJumpFinding? finding = null;

            if (_lastObserved is { } last)
            {
                TimeSpan delta = now.Value - last.Value;

                if (delta < TimeSpan.Zero)
                {
                    finding = new ClockJumpFinding(ClockJumpDirection.Backward, last, now, delta);
                }
                else if (delta > maxForwardJump)
                {
                    finding = new ClockJumpFinding(ClockJumpDirection.Forward, last, now, delta);
                }
            }

            _lastObserved = now;
            return finding;
        }
    }
}
