using TradingBot.Application.Diagnostics;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Tests.Diagnostics;

internal sealed class FakeReadinessCheck(string name, ReadinessStatus status, string detail = "detail") : IReadinessCheck
{
    public Task<ReadinessCheckResult> CheckAsync(Instant now, CancellationToken cancellationToken) =>
        Task.FromResult(ReadinessCheckResult.Create(name, status, detail, now));
}

internal sealed class ThrowingReadinessCheck : IReadinessCheck
{
    public Task<ReadinessCheckResult> CheckAsync(Instant now, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("simulated readiness check failure");
}
