using TradingBot.Application.Diagnostics;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Tests.Diagnostics;

internal sealed class FakeResourceMonitor(ResourceSnapshot snapshotToReturn) : IResourceMonitor
{
    public Task<ResourceSnapshot> CaptureAsync(Instant now, CancellationToken cancellationToken) =>
        Task.FromResult(snapshotToReturn);
}
