namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>Test double standing in for the real network: each call to <c>SendAsync</c> invokes
/// <see cref="Responder"/>, letting a test script a sequence of responses/exceptions without any
/// actual HTTP traffic.</summary>
internal sealed class FakeHttpMessageHandler(Func<HttpRequestMessage, int, HttpResponseMessage> responder) : HttpMessageHandler
{
    private int _callCount;

    public int CallCount => _callCount;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        int callNumber = Interlocked.Increment(ref _callCount);

        try
        {
            return Task.FromResult(responder(request, callNumber));
        }
#pragma warning disable CA1031 // Intentionally forwards whatever the test's responder throws (transport
                               // exceptions of any type), matching real HttpClient exception semantics.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return Task.FromException<HttpResponseMessage>(ex);
        }
    }
}
