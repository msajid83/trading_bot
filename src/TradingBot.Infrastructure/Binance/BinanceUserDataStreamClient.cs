using System.Net.WebSockets;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using TradingBot.Application.Account;
using TradingBot.Application.Exchange;
using TradingBot.Application.Security;
using TradingBot.Domain.Account;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// Connects to Binance's user-data WebSocket stream and yields every parsed
/// <see cref="UserDataEvent"/> as one continuous sequence. Manages the full listen-key lifecycle
/// Binance requires: obtain one via <c>POST /api/v3/userDataStream</c>, refresh it every
/// <see cref="BinanceRestClientOptions.ListenKeyKeepAliveInterval"/> via <c>PUT</c> (it expires
/// after 60 minutes unrefreshed), and obtain a brand new one on every reconnect — an old listen
/// key is not resumable the way the public market-data connection's subscriptions are.
/// Reconnects with the same shared <see cref="ExponentialBackoffCalculator"/> as the public
/// market-data client, unbounded until the caller cancels.
/// </summary>
public sealed partial class BinanceUserDataStreamClient(
    ResilientHttpRequestExecutor executor,
    ISecretVault secretVault,
    TimeProvider timeProvider,
    ILogger<BinanceUserDataStreamClient> logger,
    BinanceRestClientOptions options)
    : IUserDataStreamClient
{
    private const int MaxMessageBytes = 5 * 1024 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public IAsyncEnumerable<UserDataEvent> SubscribeAsync(CancellationToken cancellationToken)
    {
        Channel<UserDataEvent> channel = Channel.CreateUnbounded<UserDataEvent>(
            new UnboundedChannelOptions { SingleReader = true, SingleWriter = true });

        _ = RunConnectionLoopAsync(channel.Writer, cancellationToken);

        return channel.Reader.ReadAllAsync(cancellationToken);
    }

    private async Task RunConnectionLoopAsync(ChannelWriter<UserDataEvent> writer, CancellationToken cancellationToken)
    {
        int attempt = 0;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                attempt++;

                try
                {
                    await RunOneConnectionAsync(writer, cancellationToken).ConfigureAwait(false);
                    attempt = 0;
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested
                    && ex is WebSocketException or IOException or ExchangeRequestException or AccountCredentialsNotConfiguredException)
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

    private async Task RunOneConnectionAsync(ChannelWriter<UserDataEvent> writer, CancellationToken cancellationToken)
    {
        // Listen-key endpoints require only the API key header, never a signature — the secret is
        // still read here so "not configured" is reported consistently regardless of which
        // Binance capability a caller happens to use first.
        (string apiKey, _) = await BinanceApiCredentialReader.ReadAsync(secretVault, cancellationToken).ConfigureAwait(false);

        string listenKey = await CreateListenKeyAsync(apiKey, cancellationToken).ConfigureAwait(false);

        using var socket = new ClientWebSocket();
        await socket.ConnectAsync(new Uri($"{options.WebSocketBaseUrl}/ws/{listenKey}"), cancellationToken).ConfigureAwait(false);
        LogConnected(logger);

        using var connectionCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task keepAliveTask = RunKeepAliveLoopAsync(apiKey, listenKey, connectionCts.Token);

        try
        {
            await ReceiveLoopAsync(socket, writer, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await connectionCts.CancelAsync().ConfigureAwait(false);
            await keepAliveTask.ConfigureAwait(false);
        }
    }

    private async Task RunKeepAliveLoopAsync(string apiKey, string listenKey, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(options.ListenKeyKeepAliveInterval, timeProvider, cancellationToken).ConfigureAwait(false);
                await SendKeepAliveAsync(apiKey, listenKey, cancellationToken).ConfigureAwait(false);
                LogKeepAliveSent(logger);
            }
        }
        catch (OperationCanceledException)
        {
            // The connection this keepalive belonged to ended; nothing more to keep alive.
        }
    }

    private async Task ReceiveLoopAsync(ClientWebSocket socket, ChannelWriter<UserDataEvent> writer, CancellationToken cancellationToken)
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
            UserDataEvent? parsed = TryParseSafely(rawMessage);

            if (parsed is not null)
            {
                await writer.WriteAsync(parsed, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private UserDataEvent? TryParseSafely(string rawMessage)
    {
        try
        {
            return BinanceUserDataMessageParser.TryParse(rawMessage);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or FormatException or ArgumentException or InvalidOperationException)
        {
            LogUnparsableMessage(logger, ex.Message);
            return null;
        }
    }

    private async Task<string> CreateListenKeyAsync(string apiKey, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await executor
            .SendAsync(() => BuildListenKeyRequest(HttpMethod.Post, apiKey, null), cancellationToken)
            .ConfigureAwait(false);

        BinanceListenKeyDto dto = await response.Content
            .ReadFromJsonAsync<BinanceListenKeyDto>(JsonOptions, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ExchangeRequestException("Binance listen key response deserialized to null.");

        return dto.ListenKey;
    }

    private async Task SendKeepAliveAsync(string apiKey, string listenKey, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await executor
            .SendAsync(() => BuildListenKeyRequest(HttpMethod.Put, apiKey, listenKey), cancellationToken)
            .ConfigureAwait(false);
    }

    private HttpRequestMessage BuildListenKeyRequest(HttpMethod method, string apiKey, string? listenKey)
    {
        string url = listenKey is null
            ? $"{options.BaseUrl}/api/v3/userDataStream"
            : $"{options.BaseUrl}/api/v3/userDataStream?listenKey={Uri.EscapeDataString(listenKey)}";

        var request = new HttpRequestMessage(method, url);
        request.Headers.Add("X-MBX-APIKEY", apiKey);
        return request;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Connected to Binance user-data stream.")]
    private static partial void LogConnected(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "User-data connection lost (attempt {Attempt}): {ErrorMessage}; reconnecting in {Delay}.")]
    private static partial void LogReconnecting(ILogger logger, int attempt, TimeSpan delay, string errorMessage);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sent user-data listen-key keepalive.")]
    private static partial void LogKeepAliveSent(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipping an unparsable user-data message: {ErrorMessage}")]
    private static partial void LogUnparsableMessage(ILogger logger, string errorMessage);

    private sealed record BinanceListenKeyDto([property: JsonPropertyName("listenKey")] string ListenKey);
}
