using TradingBot.Contracts.Ipc;

namespace TradingBot.Desktop.Tests.ViewModels;

internal sealed class FakeAlertsIpcClient : IAlertsIpcClient
{
    public AlertsResponse? ResponseToReturn { get; set; }

    public Exception? ExceptionToThrow { get; set; }

    public AlertsRequest? LastRequest { get; private set; }

    public int CallCount { get; private set; }

    public Task<AlertsResponse> SendAsync(AlertsRequest request, TimeSpan timeout, CancellationToken cancellationToken)
    {
        CallCount++;
        LastRequest = request;

        if (ExceptionToThrow is not null)
        {
            throw ExceptionToThrow;
        }

        return Task.FromResult(ResponseToReturn ?? throw new InvalidOperationException("No response configured."));
    }
}
