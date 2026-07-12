using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Signals;

/// <summary>
/// A validated identifier for a signal-producing source (e.g. "RSI-14", "BullishEngulfing",
/// "DepthImbalance") — the typed catalog key <see cref="Signal.SourceName"/>'s doc comment
/// anticipated back in stage 02. Open vocabulary by design (any non-blank string), the same
/// pattern as <c>Exchange.SymbolTradingStatus</c>: new signal families register their own IDs
/// here without this codebase needing to touch a central closed enum every time one is added.
/// <see cref="Signal"/> itself is unchanged by this stage — a caller that wants to construct a
/// <see cref="Signal"/> from a registered source simply passes <see cref="Value"/> as its
/// <c>sourceName</c> argument.
/// </summary>
public readonly record struct SignalSourceId
{
    private SignalSourceId(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static SignalSourceId Create(string value)
    {
        Guard.AgainstNullOrWhiteSpace(value, nameof(value));
        return new SignalSourceId(value.Trim());
    }

    public override string ToString() => Value;
}
