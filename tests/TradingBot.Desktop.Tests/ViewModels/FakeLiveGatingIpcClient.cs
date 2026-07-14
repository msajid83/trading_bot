using TradingBot.Contracts.Ipc;

namespace TradingBot.Desktop.Tests.ViewModels;

internal sealed class FakeLiveGatingIpcClient : ILiveGatingIpcClient
{
    public LiveGatingResponse? ResponseToReturn { get; set; }

    public Exception? ExceptionToThrow { get; set; }

    public LiveGatingRequest? LastRequest { get; private set; }

    public int CallCount { get; private set; }

    public Task<LiveGatingResponse> SendAsync(LiveGatingRequest request, TimeSpan timeout, CancellationToken cancellationToken)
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
