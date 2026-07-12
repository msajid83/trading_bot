using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Account;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>
/// Tests <see cref="BinanceUserDataStreamClient"/>'s reconnect/credential-handling behavior — see
/// <see cref="BinanceMarketDataWebSocketClientTests"/> for why an intentionally unreachable
/// endpoint, not a fake server, is this project's approach to testing WebSocket resilience
/// machinery deterministically. Message parsing itself is covered independently by
/// <see cref="BinanceUserDataMessageParserTests"/>.
/// </summary>
public sealed class BinanceUserDataStreamClientTests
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

    private static BinanceUserDataStreamClient CreateSut(InMemorySecretVault vault, CapturingLogger<BinanceUserDataStreamClient> logger)
    {
        var handler = new FakeHttpMessageHandler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"listenKey":"fakeListenKey123"}"""),
            };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return response;
        });
        var httpClient = new HttpClient(handler);
        BinanceRestClientOptions options = UnreachableFastRetryOptions();
        var executor = new ResilientHttpRequestExecutor(
            httpClient, TimeProvider.System, new RateLimitUsageTracker(), NullLogger<ResilientHttpRequestExecutor>.Instance, options);

        return new BinanceUserDataStreamClient(executor, vault, TimeProvider.System, logger, options);
    }

    [Fact]
    public async Task SubscribeAsync_WithNoCredentialsConfigured_RetriesRatherThanCrashing()
    {
        var vault = new InMemorySecretVault();
        var logger = new CapturingLogger<BinanceUserDataStreamClient>();
        BinanceUserDataStreamClient sut = CreateSut(vault, logger);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1));

        try
        {
            await foreach (UserDataEvent _ in sut.SubscribeAsync(cts.Token))
            {
                // No credentials means no event is ever produced.
            }
        }
        catch (OperationCanceledException)
        {
            // Expected once the CancellationTokenSource fires.
        }

        logger.Messages.Should().Contain(m => m.Contains("reconnecting", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SubscribeAsync_WithCredentialsButUnreachableWebSocket_RetriesAtLeastOnce()
    {
        var vault = new InMemorySecretVault();
        await vault.StoreAsync(BinanceApiCredentialReader.ApiKeyVaultKey, Encoding.UTF8.GetBytes("key"), CancellationToken.None);
        await vault.StoreAsync(BinanceApiCredentialReader.ApiSecretVaultKey, Encoding.UTF8.GetBytes("secret"), CancellationToken.None);
        var logger = new CapturingLogger<BinanceUserDataStreamClient>();
        BinanceUserDataStreamClient sut = CreateSut(vault, logger);
        // Mirrors ADR 0010's finding: a refused connection takes ~2s to fail in this environment.
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(7));

        try
        {
            await foreach (UserDataEvent _ in sut.SubscribeAsync(cts.Token))
            {
                // An unreachable WebSocket endpoint never yields an event.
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
        var vault = new InMemorySecretVault();
        var logger = new CapturingLogger<BinanceUserDataStreamClient>();
        BinanceUserDataStreamClient sut = CreateSut(vault, logger);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var received = new List<UserDataEvent>();

        Func<Task> act = async () =>
        {
            await foreach (UserDataEvent evt in sut.SubscribeAsync(cts.Token))
            {
                received.Add(evt);
            }
        };

        await act.Should().ThrowAsync<OperationCanceledException>();
        received.Should().BeEmpty();
    }
}
