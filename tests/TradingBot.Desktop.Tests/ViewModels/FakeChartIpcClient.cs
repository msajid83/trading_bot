using TradingBot.Contracts.Ipc;

namespace TradingBot.Desktop.Tests.ViewModels;

internal sealed class FakeChartIpcClient : IChartIpcClient
{
    public ChartResponse? ResponseToReturn { get; set; }

    public Exception? ExceptionToThrow { get; set; }

    public ChartRequest? LastRequest { get; private set; }

    public int CallCount { get; private set; }

    public Task<ChartResponse> GetChartAsync(ChartRequest request, TimeSpan timeout, CancellationToken cancellationToken)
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
