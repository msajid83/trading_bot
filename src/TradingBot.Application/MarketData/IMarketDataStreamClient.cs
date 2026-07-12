using TradingBot.Domain.MarketData;

namespace TradingBot.Application.MarketData;

/// <summary>
/// Port over Binance's public combined WebSocket market-data streams. A single call subscribes
/// to every requested stream over one logical connection and yields every parsed event as it
/// arrives; the implementation is responsible for reconnecting (with backoff) and resubscribing
/// transparently on disconnect — callers see one continuous sequence, not per-connection
/// interruptions. Consumers distinguish stream kinds by pattern-matching on the concrete
/// <see cref="MarketDataEvent"/> subtype.
/// </summary>
public interface IMarketDataStreamClient
{
    public IAsyncEnumerable<MarketDataEvent> SubscribeAsync(
        IReadOnlyList<StreamSubscription> subscriptions, CancellationToken cancellationToken);
}
