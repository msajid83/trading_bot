using System.Runtime.CompilerServices;
using TradingBot.Application.MarketData;
using TradingBot.Domain.MarketData;

namespace TradingBot.Application.Tests.MarketData;

/// <summary>Yields a fixed, pre-scripted sequence of events and then completes — standing in for
/// the real WebSocket client so <see cref="CandleEngine"/> tests don't depend on a live
/// connection. Completing (rather than running forever) lets <c>CandleEngine.RunAsync</c>'s
/// internal channel drain and its <c>await foreach</c> end gracefully without the test needing to
/// cancel a token mid-stream.</summary>
internal sealed class FakeMarketDataStreamClient(IReadOnlyList<MarketDataEvent> events) : IMarketDataStreamClient
{
    public async IAsyncEnumerable<MarketDataEvent> SubscribeAsync(
        IReadOnlyList<StreamSubscription> subscriptions, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (MarketDataEvent marketDataEvent in events)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return marketDataEvent;
            await Task.Yield();
        }
    }
}
