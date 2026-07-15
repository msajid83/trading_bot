using TradingBot.Application.Futures;
using TradingBot.Domain.Futures;

namespace TradingBot.Application.Tests.Futures;

internal sealed class FakeFuturesAccountClient : IFuturesAccountClient
{
    public FuturesAccountSnapshot? SnapshotToReturn { get; set; }

    public PositionMode PositionModeToReturn { get; set; } = PositionMode.OneWay;

    public Task<FuturesAccountSnapshot> GetAccountSnapshotAsync(CancellationToken cancellationToken) =>
        Task.FromResult(SnapshotToReturn ?? throw new InvalidOperationException("No snapshot configured."));

    public Task<PositionMode> GetPositionModeAsync(CancellationToken cancellationToken) =>
        Task.FromResult(PositionModeToReturn);
}
