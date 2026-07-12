using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using TradingBot.Application.MarketData;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// Connects to Binance's public combined WebSocket endpoint
/// (<c>wss://stream.binance.com:9443/stream?streams=...</c>) and yields every parsed event as one
/// continuous <see cref="IAsyncEnumerable{T}"/>. On disconnect (any error other than caller
/// cancellation) it reconnects with exponential backoff and resubscribes to the same stream list
/// automatically — the caller never sees per-connection interruptions, only a continuous
/// sequence, which is what lets <see cref="OrderBookSynchronizer"/> treat "the connection dropped
/// and came back" as just another instance of the sequence gap it already detects and recovers
/// from.
/// </summary>
public sealed partial class BinanceMarketDataWebSocketClient(
    TimeProvider timeProvider, ILogger<BinanceMarketDataWebSocketClient> logger, BinanceRestClientOptions options)
    : IMarketDataStreamClient
{
    /// <summary>A single WebSocket text frame from Binance is at most a few KB; this is a sanity
    /// ceiling against an unbounded read loop, not a value ever expected to bind in practice.</summary>
    private const int MaxMessageBytes = 5 * 1024 * 1024;

    public IAsyncEnumerable<MarketDataEvent> SubscribeAsync(IReadOnlyList<StreamSubscription> subscriptions, CancellationToken cancellationToken)
    {
        if (subscriptions.Count == 0)
        {
            throw new ArgumentException("At least one subscription is required.", nameof(subscriptions));
        }

        Channel<MarketDataEvent> channel = Channel.CreateUnbounded<MarketDataEvent>(
            new UnboundedChannelOptions { SingleReader = true, SingleWriter = true });

        _ = RunConnectionLoopAsync(subscriptions, channel.Writer, cancellationToken);

        return channel.Reader.ReadAllAsync(cancellationToken);
    }

    private async Task RunConnectionLoopAsync(
        IReadOnlyList<StreamSubscription> subscriptions, ChannelWriter<MarketDataEvent> writer, CancellationToken cancellationToken)
    {
        string url = BuildCombinedStreamUrl(subscriptions);
        int attempt = 0;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                attempt++;

                try
                {
                    using var socket = new ClientWebSocket();
                    await socket.ConnectAsync(new Uri(url), cancellationToken).ConfigureAwait(false);
                    LogConnected(logger, subscriptions.Count);
                    attempt = 0;

                    await ReceiveLoopAsync(socket, writer, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is WebSocketException or IOException)
                {
                    TimeSpan delay = ExponentialBackoffCalculator.ComputeDelay(options.BaseRetryDelay, options.MaxRetryDelay, Math.Max(attempt, 1));
                    LogReconnecting(logger, attempt, delay, ex.Message);
                    await Task.Delay(delay, timeProvider, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        finally
        {
            writer.TryComplete();
        }
    }

    private async Task ReceiveLoopAsync(ClientWebSocket socket, ChannelWriter<MarketDataEvent> writer, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[16 * 1024];

        while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
        {
            using var messageStream = new MemoryStream();
            WebSocketReceiveResult result;

            do
            {
                result = await socket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "closing", cancellationToken).ConfigureAwait(false);
                    return;
                }

                messageStream.Write(buffer, 0, result.Count);

                if (messageStream.Length > MaxMessageBytes)
                {
                    throw new WebSocketException("Message exceeded the maximum allowed size; treating as a transport failure.");
                }
            }
            while (!result.EndOfMessage);

            string rawMessage = Encoding.UTF8.GetString(messageStream.ToArray());
            MarketDataEvent? parsed = TryParseSafely(rawMessage);

            if (parsed is not null)
            {
                await writer.WriteAsync(parsed, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private MarketDataEvent? TryParseSafely(string rawMessage)
    {
        try
        {
            return BinanceMarketDataMessageParser.TryParse(rawMessage, Instant.FromUtc(timeProvider.GetUtcNow()));
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or KeyNotFoundException or FormatException or ArgumentException or InvalidOperationException)
        {
            // One unparsable message (a field shape this parser doesn't expect) must not tear
            // down the whole connection — log and keep reading.
            LogUnparsableMessage(logger, ex.Message);
            return null;
        }
    }

    private string BuildCombinedStreamUrl(IReadOnlyList<StreamSubscription> subscriptions)
    {
        string streams = string.Join('/', subscriptions.Select(BuildStreamName));
        return $"{options.WebSocketBaseUrl}/stream?streams={streams}";
    }

    private static string BuildStreamName(StreamSubscription subscription)
    {
        string symbol = subscription.Symbol.Value.ToLowerInvariant();

        return subscription.Kind switch
        {
            MarketDataStreamKind.Trade => $"{symbol}@trade",
            MarketDataStreamKind.AggregateTrade => $"{symbol}@aggTrade",
            MarketDataStreamKind.Ticker => $"{symbol}@ticker",
            MarketDataStreamKind.BookTicker => $"{symbol}@bookTicker",
            // 100ms (Binance's fastest) rather than the 1000ms default: fewer updates to buffer
            // per snapshot-recovery cycle and a tighter window in which a gap can occur.
            MarketDataStreamKind.Depth => $"{symbol}@depth@100ms",
            MarketDataStreamKind.Kline => $"{symbol}@kline_{subscription.KlineInterval!.Value.Value}",
            _ => throw new ArgumentOutOfRangeException(nameof(subscription), subscription.Kind, "Unhandled stream kind."),
        };
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Connected to Binance market data stream ({StreamCount} subscription(s)).")]
    private static partial void LogConnected(ILogger logger, int streamCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Market data connection lost (attempt {Attempt}): {ErrorMessage}; reconnecting in {Delay}.")]
    private static partial void LogReconnecting(ILogger logger, int attempt, TimeSpan delay, string errorMessage);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipping an unparsable market data message: {ErrorMessage}")]
    private static partial void LogUnparsableMessage(ILogger logger, string errorMessage);
}
