using TradingBot.Domain.MarketData;
using TradingBot.Domain.ValueObjects;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>
/// Tests the reconnect-loop behavior against a deliberately unreachable endpoint (an unbound
/// loopback port) rather than a fake server — this reliably and deterministically triggers a
/// real <see cref="System.Net.WebSockets.WebSocketException"/> from the real
/// <see cref="System.Net.WebSockets.ClientWebSocket"/>, without needing to stand up a WebSocket
/// server for tests that are only exercising the retry/backoff/cancellation machinery (message
/// parsing itself is covered independently and deterministically by
/// <see cref="BinanceMarketDataMessageParserTests"/>).
/// </summary>
public sealed class BinanceMarketDataWebSocketClientTests
{
    private static BinanceRestClientOptions UnreachableFastRetryOptions() => new()
    {
        BaseUrl = "https://example.invalid",
        WebSocketBaseUrl = "ws://127.0.0.1:1",
        RequestTimeout = TimeSpan.FromSeconds(5),
        MaxAttempts = 4,
        BaseRetryDelay = TimeSpan.FromMilliseconds(1),
        MaxRetryDelay = TimeSpan.FromMilliseconds(5),
        ListenKeyKeepAliveInterval = TimeSpan.FromMinutes(30),
    };

    [Fact]
    public async Task SubscribeAsync_AgainstAnUnreachableEndpoint_RetriesAtLeastOnce()
    {
        var logger = new CapturingLogger<BinanceMarketDataWebSocketClient>();
        var sut = new BinanceMarketDataWebSocketClient(TimeProvider.System, logger, UnreachableFastRetryOptions());
        // A refused-connection attempt itself takes several seconds to fail in this environment
        // (observed ~2s per attempt, likely a fixed OS/runtime connect-timeout floor rather than
        // an instant RST), so the window has to be generous enough for more than one attempt to
        // complete, not just BaseRetryDelay-sized.
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(7));

        StreamSubscription subscription = StreamSubscription.Create(Symbol.Create("BTCUSDT"), MarketDataStreamKind.Trade);

        try
        {
            await foreach (MarketDataEvent _ in sut.SubscribeAsync([subscription], cts.Token))
            {
                // An unreachable endpoint never yields an event.
            }
        }
        catch (OperationCanceledException)
        {
            // Expected once the CancellationTokenSource fires.
        }

        logger.Messages.Should().Contain(m => m.Contains("reconnecting", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SubscribeAsync_CancelledImmediately_CompletesWithoutYieldingAnyEvent()
    {
        var logger = new CapturingLogger<BinanceMarketDataWebSocketClient>();
        var sut = new BinanceMarketDataWebSocketClient(TimeProvider.System, logger, UnreachableFastRetryOptions());
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        StreamSubscription subscription = StreamSubscription.Create(Symbol.Create("BTCUSDT"), MarketDataStreamKind.Trade);
        var received = new List<MarketDataEvent>();

        Func<Task> act = async () =>
        {
            await foreach (MarketDataEvent evt in sut.SubscribeAsync([subscription], cts.Token))
            {
                received.Add(evt);
            }
        };

        await act.Should().ThrowAsync<OperationCanceledException>();
        received.Should().BeEmpty();
    }

    [Fact]
    public void SubscribeAsync_WithNoSubscriptions_Throws()
    {
        var logger = new CapturingLogger<BinanceMarketDataWebSocketClient>();
        var sut = new BinanceMarketDataWebSocketClient(TimeProvider.System, logger, UnreachableFastRetryOptions());

        Action act = () => sut.SubscribeAsync([], CancellationToken.None);

        act.Should().Throw<ArgumentException>();
    }
}
