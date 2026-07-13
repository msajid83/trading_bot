using TradingBot.Contracts.Ipc;

namespace TradingBot.Desktop.Tests.ViewModels;

internal sealed class FakeDashboardIpcClient : IDashboardIpcClient
{
    public DashboardSnapshotResponse? ResponseToReturn { get; set; }

    public Exception? ExceptionToThrow { get; set; }

    public int CallCount { get; private set; }

    public Task<DashboardSnapshotResponse> GetDashboardSnapshotAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        CallCount++;

        if (ExceptionToThrow is not null)
        {
            throw ExceptionToThrow;
        }

        return Task.FromResult(ResponseToReturn ?? throw new InvalidOperationException("No response configured."));
    }
}
