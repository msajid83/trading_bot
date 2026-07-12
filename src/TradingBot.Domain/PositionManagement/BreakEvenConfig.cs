using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.PositionManagement;

/// <summary>
/// Configuration for the break-even move: once price has moved favorably from entry by at least
/// <see cref="ActivationThreshold"/>, the protective stop moves to entry price adjusted by
/// <see cref="Offset"/> (positive covers costs like commission rather than a literal
/// break-even) — but only once, and only if that is actually more favorable than wherever the
/// stop already is (e.g. a trailing stop that has already moved past break-even is never pulled
/// back to it).
/// </summary>
public sealed record BreakEvenConfig
{
    private BreakEvenConfig(Percentage activationThreshold, Percentage offset)
    {
        ActivationThreshold = activationThreshold;
        Offset = offset;
    }

    public Percentage ActivationThreshold { get; }

    /// <summary>Zero means a literal break-even at entry price; a small positive value covers
    /// round-trip cost so the "break-even" exit is not itself a guaranteed small loss.</summary>
    public Percentage Offset { get; }

    public static BreakEvenConfig Create(Percentage activationThreshold, Percentage offset) => new(activationThreshold, offset);
}
