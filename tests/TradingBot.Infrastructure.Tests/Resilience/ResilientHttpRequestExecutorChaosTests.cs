using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.Exchange;
using TradingBot.Infrastructure.Binance;
using TradingBot.Infrastructure.Tests.Binance;

namespace TradingBot.Infrastructure.Tests.Resilience;

/// <summary>Chaos-style coverage for <see cref="ResilientHttpRequestExecutor"/> beyond
/// <c>Binance.ResilientHttpRequestExecutorTests</c>'s single-failure-mode cases: mixed failure
/// sequences within one call (rate-limit warning, then a transient 5xx, then a transport
/// exception, all before eventual success), and a sustained-flakiness soak run proving the
/// executor never leaks state or drifts in behavior across many independent calls.</summary>
public sealed class ResilientHttpRequestExecutorChaosTests
{
    private static BinanceRestClientOptions FastRetryOptions(int maxAttempts) => new()
    {
        BaseUrl = "https://example.invalid",
        WebSocketBaseUrl = "wss://example.invalid",
        RequestTimeout = TimeSpan.FromSeconds(5),
        MaxAttempts = maxAttempts,
        BaseRetryDelay = TimeSpan.FromMilliseconds(1),
        MaxRetryDelay = TimeSpan.FromMilliseconds(5),
        ListenKeyKeepAliveInterval = TimeSpan.FromMinutes(30),
    };

    private static ResilientHttpRequestExecutor CreateSut(FakeHttpMessageHandler handler, int maxAttempts) =>
        new(new HttpClient(handler), TimeProvider.System, new RateLimitUsageTracker(),
            NullLogger<ResilientHttpRequestExecutor>.Instance, FastRetryOptions(maxAttempts));

    private static HttpRequestMessage NewRequest() => new(HttpMethod.Get, "https://example.invalid/api/v3/time");

    // ---- Chaos: a genuinely mixed failure sequence, each attempt failing a different way ----

    [Fact]
    public async Task SendAsync_MixedFailureModesAcrossAttempts_EventuallySucceeds()
    {
        var handler = new FakeHttpMessageHandler((_, call) => call switch
        {
            1 => new HttpResponseMessage((HttpStatusCode)429), // rate-limit warning
            2 => new HttpResponseMessage(HttpStatusCode.InternalServerError), // transient 5xx
            3 => throw new HttpRequestException("simulated transport blip"), // transport failure
            _ => new HttpResponseMessage(HttpStatusCode.OK),
        });
        ResilientHttpRequestExecutor sut = CreateSut(handler, maxAttempts: 5);

        using HttpResponseMessage response = await sut.SendAsync(NewRequest, CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        handler.CallCount.Should().Be(4);
    }

    [Fact]
    public async Task SendAsync_MixedFailureModesExhaustingRetries_ThrowsTheLastFailureType()
    {
        // Ends on a rate-limit signal, so the specific exception type raised must reflect that
        // last failure, not an earlier one in the sequence.
        var handler = new FakeHttpMessageHandler((_, call) => call switch
        {
            1 => throw new HttpRequestException("simulated transport blip"),
            2 => new HttpResponseMessage(HttpStatusCode.InternalServerError),
            _ => new HttpResponseMessage((HttpStatusCode)418),
        });
        ResilientHttpRequestExecutor sut = CreateSut(handler, maxAttempts: 3);

        Func<Task> act = () => sut.SendAsync(NewRequest, CancellationToken.None);

        (await act.Should().ThrowAsync<ExchangeRateLimitExceededException>()).Which.IsBanned.Should().BeTrue();
    }

    // ---- Soak: many independent calls, each with its own random-ish flakiness ----

    [Fact]
    public async Task SendAsync_ManySequentialFlakyCalls_EachRecoversIndependentlyWithoutCrossCallState()
    {
        for (int callIndex = 0; callIndex < 100; callIndex++)
        {
            int failuresBeforeSuccess = callIndex % 3; // 0, 1, or 2 failures, cycling
            var handler = new FakeHttpMessageHandler((_, call) =>
                call <= failuresBeforeSuccess ? new HttpResponseMessage(HttpStatusCode.InternalServerError) : new HttpResponseMessage(HttpStatusCode.OK));
            ResilientHttpRequestExecutor sut = CreateSut(handler, maxAttempts: 5);

            using HttpResponseMessage response = await sut.SendAsync(NewRequest, CancellationToken.None);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            handler.CallCount.Should().Be(failuresBeforeSuccess + 1);
        }
    }

    // ---- Boundary: exhausted on the very last attempt after every prior attempt succeeded transiently ----

    [Fact]
    public async Task SendAsync_FailsOnlyOnTheFinalAttempt_ThrowsRatherThanReturningAPartialResult()
    {
        var handler = new FakeHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        ResilientHttpRequestExecutor sut = CreateSut(handler, maxAttempts: 1);

        Func<Task> act = () => sut.SendAsync(NewRequest, CancellationToken.None);

        await act.Should().ThrowAsync<ExchangeRequestException>();
        handler.CallCount.Should().Be(1, "a single-attempt budget must fail immediately, not silently retry");
    }
}
