using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.Exchange;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

public sealed class ResilientHttpRequestExecutorTests
{
    private static BinanceRestClientOptions FastRetryOptions(int maxAttempts = 3) => new()
    {
        BaseUrl = "https://example.invalid",
        WebSocketBaseUrl = "wss://example.invalid",
        RequestTimeout = TimeSpan.FromSeconds(5),
        MaxAttempts = maxAttempts,
        BaseRetryDelay = TimeSpan.FromMilliseconds(1),
        MaxRetryDelay = TimeSpan.FromMilliseconds(5),
        ListenKeyKeepAliveInterval = TimeSpan.FromMinutes(30),
    };

    private static ResilientHttpRequestExecutor CreateSut(
        FakeHttpMessageHandler handler, RateLimitUsageTracker? tracker = null, BinanceRestClientOptions? options = null)
    {
        var httpClient = new HttpClient(handler);
        return new ResilientHttpRequestExecutor(
            httpClient, TimeProvider.System, tracker ?? new RateLimitUsageTracker(),
            NullLogger<ResilientHttpRequestExecutor>.Instance, options ?? FastRetryOptions());
    }

    private static HttpRequestMessage NewRequest() => new(HttpMethod.Get, "https://example.invalid/api/v3/time");

    [Fact]
    public async Task SendAsync_OnFirstTrySuccess_ReturnsResponseWithoutRetrying()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK));
        ResilientHttpRequestExecutor sut = CreateSut(handler);

        using HttpResponseMessage response = await sut.SendAsync(NewRequest, CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        handler.CallCount.Should().Be(1);
    }

    [Fact]
    public async Task SendAsync_TransientServerError_RetriesThenSucceeds()
    {
        var handler = new FakeHttpMessageHandler((_, call) =>
            call < 2 ? new HttpResponseMessage(HttpStatusCode.InternalServerError) : new HttpResponseMessage(HttpStatusCode.OK));
        ResilientHttpRequestExecutor sut = CreateSut(handler);

        using HttpResponseMessage response = await sut.SendAsync(NewRequest, CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        handler.CallCount.Should().Be(2);
    }

    [Fact]
    public async Task SendAsync_PersistentServerError_ExhaustsRetriesAndThrows()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        ResilientHttpRequestExecutor sut = CreateSut(handler, options: FastRetryOptions(maxAttempts: 3));

        Func<Task> act = () => sut.SendAsync(NewRequest, CancellationToken.None);

        await act.Should().ThrowAsync<ExchangeRequestException>();
        handler.CallCount.Should().Be(3);
    }

    [Fact]
    public async Task SendAsync_RateLimitWarning_RetriesThenSucceeds()
    {
        var handler = new FakeHttpMessageHandler((_, call) =>
            call < 2 ? new HttpResponseMessage((HttpStatusCode)429) : new HttpResponseMessage(HttpStatusCode.OK));
        ResilientHttpRequestExecutor sut = CreateSut(handler);

        using HttpResponseMessage response = await sut.SendAsync(NewRequest, CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SendAsync_RateLimitExhausted_ThrowsWithIsBannedFalse()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage((HttpStatusCode)429));
        ResilientHttpRequestExecutor sut = CreateSut(handler, options: FastRetryOptions(maxAttempts: 2));

        Func<Task> act = () => sut.SendAsync(NewRequest, CancellationToken.None);

        (await act.Should().ThrowAsync<ExchangeRateLimitExceededException>()).Which.IsBanned.Should().BeFalse();
    }

    [Fact]
    public async Task SendAsync_IpBanExhausted_ThrowsWithIsBannedTrue()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage((HttpStatusCode)418));
        ResilientHttpRequestExecutor sut = CreateSut(handler, options: FastRetryOptions(maxAttempts: 2));

        Func<Task> act = () => sut.SendAsync(NewRequest, CancellationToken.None);

        (await act.Should().ThrowAsync<ExchangeRateLimitExceededException>()).Which.IsBanned.Should().BeTrue();
    }

    [Fact]
    public async Task SendAsync_HonorsRetryAfterHeader()
    {
        var handler = new FakeHttpMessageHandler((_, call) =>
        {
            if (call < 2)
            {
                var response = new HttpResponseMessage((HttpStatusCode)429);
                response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromMilliseconds(1));
                return response;
            }

            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        ResilientHttpRequestExecutor sut = CreateSut(handler);

        using HttpResponseMessage response = await sut.SendAsync(NewRequest, CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        handler.CallCount.Should().Be(2);
    }

    [Fact]
    public async Task SendAsync_TransportException_RetriesThenSucceeds()
    {
        var handler = new FakeHttpMessageHandler((_, call) =>
            call < 2 ? throw new HttpRequestException("simulated network failure") : new HttpResponseMessage(HttpStatusCode.OK));
        ResilientHttpRequestExecutor sut = CreateSut(handler);

        using HttpResponseMessage response = await sut.SendAsync(NewRequest, CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SendAsync_PersistentTransportException_ExhaustsRetriesAndThrows()
    {
        var handler = new FakeHttpMessageHandler((_, _) => throw new HttpRequestException("simulated network failure"));
        ResilientHttpRequestExecutor sut = CreateSut(handler, options: FastRetryOptions(maxAttempts: 2));

        Func<Task> act = () => sut.SendAsync(NewRequest, CancellationToken.None);

        await act.Should().ThrowAsync<ExchangeRequestException>();
        handler.CallCount.Should().Be(2);
    }

    [Fact]
    public async Task SendAsync_WithAlreadyCancelledToken_DoesNotRetryAndPropagatesCancellation()
    {
        var handler = new FakeHttpMessageHandler((_, _) => throw new HttpRequestException("should not be reached this many times"));
        ResilientHttpRequestExecutor sut = CreateSut(handler, options: FastRetryOptions(maxAttempts: 5));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        Func<Task> act = () => sut.SendAsync(() => new HttpRequestMessage(HttpMethod.Get, "https://example.invalid/api/v3/time"), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task SendAsync_OnSuccessWithMbxHeaders_UpdatesRateLimitUsageTracker()
    {
        var handler = new FakeHttpMessageHandler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK);
            response.Headers.Add("X-MBX-USED-WEIGHT-1M", "17");
            return response;
        });
        var tracker = new RateLimitUsageTracker();
        ResilientHttpRequestExecutor sut = CreateSut(handler, tracker);

        using HttpResponseMessage response = await sut.SendAsync(NewRequest, CancellationToken.None);

        tracker.Latest.Should().NotBeNull();
        tracker.Latest!.Readings.Should().ContainSingle(r => r.HeaderName == "X-MBX-USED-WEIGHT-1M" && r.Value == 17);
    }

    [Fact]
    public async Task SendAsync_WithoutMbxHeaders_DoesNotUpdateTracker()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK));
        var tracker = new RateLimitUsageTracker();
        ResilientHttpRequestExecutor sut = CreateSut(handler, tracker);

        using HttpResponseMessage response = await sut.SendAsync(NewRequest, CancellationToken.None);

        tracker.Latest.Should().BeNull();
    }

    [Fact]
    public async Task SendAsync_BuildsAFreshRequestPerAttempt()
    {
        // An HttpRequestMessage cannot be sent twice; if the executor reused one across retries
        // this would throw InvalidOperationException from HttpClient itself.
        int factoryCalls = 0;
        var handler = new FakeHttpMessageHandler((_, call) =>
            call < 2 ? new HttpResponseMessage(HttpStatusCode.InternalServerError) : new HttpResponseMessage(HttpStatusCode.OK));
        ResilientHttpRequestExecutor sut = CreateSut(handler);

        using HttpResponseMessage response = await sut.SendAsync(() =>
        {
            factoryCalls++;
            return new HttpRequestMessage(HttpMethod.Get, "https://example.invalid/api/v3/time");
        }, CancellationToken.None);

        factoryCalls.Should().Be(2);
    }
}
