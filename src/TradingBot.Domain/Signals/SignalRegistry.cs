using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Signals;

/// <summary>
/// The extensible catalog of known signal sources: any future indicator, price-action pattern, or
/// microstructure metric family registers its own <see cref="SignalSourceDefinition"/> here once,
/// after which <see cref="CompositeScoreCalculator"/> can look it up by <see cref="SignalSourceId"/>
/// to resolve its category and default weight. A <see cref="SignalReading"/> from a source that was
/// never registered is treated as untrusted (excluded) by the composite scorer — the registry is
/// the single authoritative list of what is allowed to influence a composite score, not merely a
/// display-name lookup. A per-instance lock protects concurrent registration and reads, the same
/// pattern as <c>Candles.CandleSeries</c> and <c>MarketData.OrderBook</c>.
/// </summary>
public sealed class SignalRegistry
{
    private readonly Lock _lock = new();
    private readonly Dictionary<SignalSourceId, SignalSourceDefinition> _definitions = [];

    /// <summary>Registers a new signal source. Throws if a source with the same
    /// <see cref="SignalSourceId"/> is already registered — re-registration is a programming
    /// error (a duplicate startup registration, or two families accidentally sharing an ID), not
    /// a normal runtime event to silently overwrite.</summary>
    public void Register(SignalSourceDefinition definition)
    {
        Guard.AgainstNull(definition, nameof(definition));

        lock (_lock)
        {
            if (!_definitions.TryAdd(definition.Id, definition))
            {
                throw new ArgumentException($"Signal source '{definition.Id}' is already registered.", nameof(definition));
            }
        }
    }

    public SignalSourceDefinition? TryGetDefinition(SignalSourceId id)
    {
        lock (_lock)
        {
            return _definitions.TryGetValue(id, out SignalSourceDefinition? definition) ? definition : null;
        }
    }

    public IReadOnlyList<SignalSourceDefinition> Definitions
    {
        get
        {
            lock (_lock)
            {
                return [.. _definitions.Values];
            }
        }
    }

    /// <summary>A point-in-time copy of every registered definition, keyed by ID — the plain input
    /// <see cref="CompositeScoreCalculator.Calculate"/> takes, so that pure calculator never needs
    /// to hold a reference to (or take the lock on) this mutable registry itself.</summary>
    public IReadOnlyDictionary<SignalSourceId, SignalSourceDefinition> Snapshot()
    {
        lock (_lock)
        {
            return new Dictionary<SignalSourceId, SignalSourceDefinition>(_definitions);
        }
    }
}
