using System.Net;
using Microsoft.Extensions.Logging;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Exchange;
using TradingBot.Domain.Primitives;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// Sends an HTTP request with bounded retry/backoff, honoring Binance's rate-limit signals
/// (HTTP 429 "too many requests", HTTP 418 "IP auto-banned") and the standard <c>Retry-After</c>
/// header. Every attempt is bounded by <see cref="BinanceRestClientOptions.MaxAttempts"/> — this
/// never retries forever, so a persistently failing exchange fails closed (a typed exception) for
/// the caller to react to, rather than hanging.
/// </summary>
public sealed partial class ResilientHttpRequestExecutor(
    HttpClient httpClient,
    TimeProvider timeProvider,
    RateLimitUsageTracker rateLimitUsageTracker,
    ILogger<ResilientHttpRequestExecutor> logger,
    BinanceRestClientOptions options)
{
    private const HttpStatusCode TooManyRequests = (HttpStatusCode)429;
    private const HttpStatusCode IpAutoBanned = (HttpStatusCode)418;

    /// <summary><paramref name="requestFactory"/> is invoked once per attempt — an
    /// <see cref="HttpRequestMessage"/> cannot be sent twice, so a fresh one is built for every
    /// retry.</summary>
    public async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> requestFactory, CancellationToken cancellationToken)
    {
        for (int attempt = 1; attempt <= options.MaxAttempts; attempt++)
        {
            using HttpRequestMessage request = requestFactory();
            bool isLastAttempt = attempt == options.MaxAttempts;

            HttpResponseMessage response;

            try
            {
                response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException)
            {
                if (isLastAttempt)
                {
                    throw new ExchangeRequestException($"Request to Binance failed after {attempt} attempt(s).", ex);
                }

                LogTransportRetry(logger, attempt, ex.Message);
                await DelayAsync(ComputeBackoffDelay(attempt), cancellationToken).ConfigureAwait(false);
                continue;
            }

            RecordRateLimitUsage(response);
            int statusCode = (int)response.StatusCode;

            if (response.StatusCode is TooManyRequests or IpAutoBanned)
            {
                bool isBanned = response.StatusCode == IpAutoBanned;
                TimeSpan retryAfter = ExtractRetryAfter(response) ?? ComputeBackoffDelay(attempt);

                if (isLastAttempt)
                {
                    string body = await SafeReadBodyAsync(response, cancellationToken).ConfigureAwait(false);
                    response.Dispose();
                    throw new ExchangeRateLimitExceededException(
                        $"Binance rate limit signal ({statusCode}) persisted after {attempt} attempt(s): {body}", isBanned, retryAfter);
                }

                LogRateLimited(logger, statusCode, attempt, retryAfter);
                response.Dispose();
                await DelayAsync(retryAfter, cancellationToken).ConfigureAwait(false);
                continue;
            }

            if (statusCode >= 500)
            {
                if (isLastAttempt)
                {
                    string body = await SafeReadBodyAsync(response, cancellationToken).ConfigureAwait(false);
                    response.Dispose();
                    throw new ExchangeRequestException($"Binance returned {statusCode} after {attempt} attempt(s): {body}");
                }

                LogServerErrorRetry(logger, statusCode, attempt);
                response.Dispose();
                await DelayAsync(ComputeBackoffDelay(attempt), cancellationToken).ConfigureAwait(false);
                continue;
            }

            return response;
        }

        // Unreachable: MaxAttempts >= 1 guarantees the loop above returns or throws before
        // falling through, but the compiler cannot prove that from an unbounded for-loop shape.
        throw new ExchangeRequestException("Exhausted retry attempts without a result.");
    }

    private TimeSpan? ExtractRetryAfter(HttpResponseMessage response)
    {
        System.Net.Http.Headers.RetryConditionHeaderValue? retryAfter = response.Headers.RetryAfter;

        if (retryAfter is null)
        {
            return null;
        }

        if (retryAfter.Delta is { } delta)
        {
            return delta;
        }

        if (retryAfter.Date is { } date)
        {
            TimeSpan remaining = date - timeProvider.GetUtcNow();
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }

        return null;
    }

    private void RecordRateLimitUsage(HttpResponseMessage response)
    {
        List<RateLimitHeaderReading> readings = [];

        foreach (KeyValuePair<string, IEnumerable<string>> header in response.Headers)
        {
            if (!header.Key.StartsWith("X-MBX-", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string? rawValue = header.Value.FirstOrDefault();

            if (rawValue is not null && int.TryParse(rawValue, out int value))
            {
                readings.Add(RateLimitHeaderReading.Create(header.Key, value));
            }
        }

        if (readings.Count > 0)
        {
            rateLimitUsageTracker.Update(RateLimitUsageSnapshot.Create(readings, Instant.FromUtc(timeProvider.GetUtcNow())));
        }
    }

    private static async Task<string> SafeReadBodyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or ObjectDisposedException)
        {
            return "(unable to read response body)";
        }
    }

    private TimeSpan ComputeBackoffDelay(int attempt)
    {
        double exponential = options.BaseRetryDelay.TotalMilliseconds * Math.Pow(2, attempt - 1);
        double capped = Math.Min(exponential, options.MaxRetryDelay.TotalMilliseconds);

        // +/-20% jitter so many concurrently-throttled callers don't retry in lockstep.
        double jitterFactor = 0.8 + (Random.Shared.NextDouble() * 0.4);
        return TimeSpan.FromMilliseconds(capped * jitterFactor);
    }

    private Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) =>
        Task.Delay(delay, timeProvider, cancellationToken);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Binance rate limit signal ({StatusCode}) on attempt {Attempt}; backing off {RetryAfter} before retrying.")]
    private static partial void LogRateLimited(ILogger logger, int statusCode, int attempt, TimeSpan retryAfter);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Binance returned {StatusCode} on attempt {Attempt}; retrying.")]
    private static partial void LogServerErrorRetry(ILogger logger, int statusCode, int attempt);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Transport error on attempt {Attempt}: {ErrorMessage}; retrying.")]
    private static partial void LogTransportRetry(ILogger logger, int attempt, string errorMessage);
}
