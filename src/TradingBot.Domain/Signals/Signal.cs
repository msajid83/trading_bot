using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Signals;

/// <summary>
/// A single reading produced by a signal family (technical indicator, price-action pattern,
/// order-book microstructure, etc. — the specific families arrive in later stages). Signals are
/// pure information: they carry no execution authority. A strategy reads one or more active
/// signals to propose a <c>TradeIntent</c>; the risk engine, not the signal, decides whether any
/// trading happens.
/// </summary>
public sealed class Signal : StateMachineEntity<SignalLifecycleState>
{
    private static readonly IReadOnlyDictionary<SignalLifecycleState, IReadOnlySet<SignalLifecycleState>> Transitions =
        new Dictionary<SignalLifecycleState, IReadOnlySet<SignalLifecycleState>>
        {
            [SignalLifecycleState.Active] = new HashSet<SignalLifecycleState>
            {
                SignalLifecycleState.Expired,
                SignalLifecycleState.Superseded,
                SignalLifecycleState.Consumed,
            },
        };

    private Signal(
        SignalId id,
        Symbol symbol,
        string sourceName,
        SignalDirection direction,
        Percentage strength,
        Instant generatedAtUtc,
        Instant? expiresAtUtc)
        : base(SignalLifecycleState.Active, Transitions)
    {
        Id = id;
        Symbol = symbol;
        SourceName = sourceName;
        Direction = direction;
        Strength = strength;
        GeneratedAtUtc = generatedAtUtc;
        ExpiresAtUtc = expiresAtUtc;
    }

    public SignalId Id { get; }

    public Symbol Symbol { get; }

    /// <summary>Identifies the producing signal family, e.g. "RSI-14" or "OrderBookImbalance".
    /// Kept as a free-form name in this stage; a typed catalog arrives with the signal registry
    /// (stage 15).</summary>
    public string SourceName { get; }

    public SignalDirection Direction { get; }

    /// <summary>Confidence/strength of the reading, 0 (no confidence) to 1 (maximum).</summary>
    public Percentage Strength { get; }

    public Instant GeneratedAtUtc { get; }

    public Instant? ExpiresAtUtc { get; }

    public static Signal Create(
        Symbol symbol,
        string sourceName,
        SignalDirection direction,
        Percentage strength,
        Instant generatedAtUtc,
        Instant? expiresAtUtc = null)
    {
        Guard.AgainstNullOrWhiteSpace(sourceName, nameof(sourceName));

        if (expiresAtUtc is { } expiry && expiry <= generatedAtUtc)
        {
            throw new ArgumentException("Expiry must be after the generation time.", nameof(expiresAtUtc));
        }

        return new Signal(SignalId.NewId(), symbol, sourceName, direction, strength, generatedAtUtc, expiresAtUtc);
    }

    /// <summary>
    /// Fails the signal closed once it has aged past <see cref="ExpiresAtUtc"/>. Per the
    /// "missing, stale, conflicting or delayed data must fail closed" rule, a strategy must
    /// never act on an expired signal; calling this transitions it out of <see cref="SignalLifecycleState.Active"/>
    /// so any code still holding a reference to it can observe that it is no longer usable.
    /// </summary>
    public void Expire(Instant occurredAtUtc)
    {
        if (ExpiresAtUtc is null || occurredAtUtc < ExpiresAtUtc.Value)
        {
            throw new InvalidOperationException("Signal has no expiry, or has not reached it yet.");
        }

        TransitionTo(SignalLifecycleState.Expired, occurredAtUtc, "Signal reached its expiry time.");
    }

    /// <summary>A newer reading for the same symbol/source superseded this one before it was
    /// acted on.</summary>
    public void Supersede(Instant occurredAtUtc) =>
        TransitionTo(SignalLifecycleState.Superseded, occurredAtUtc, "Superseded by a newer signal.");

    /// <summary>A strategy consumed this signal to build a TradeIntent.</summary>
    public void Consume(Instant occurredAtUtc) =>
        TransitionTo(SignalLifecycleState.Consumed, occurredAtUtc, "Consumed by a strategy.");
}
