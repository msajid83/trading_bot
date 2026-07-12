using TradingBot.Application.Persistence;
using TradingBot.Domain.Bot;

namespace TradingBot.Application.Tests.Diagnostics;

internal sealed class InMemoryStartupMarkerRepository : IStartupMarkerRepository
{
    private readonly List<StartupMarker> _markers = [];

    public Task<StartupMarker> AppendAsync(StartupMarker marker, CancellationToken cancellationToken)
    {
        _markers.Add(marker);
        return Task.FromResult(marker);
    }

    public Task UpdateAsync(StartupMarker marker, CancellationToken cancellationToken)
    {
        int index = _markers.FindIndex(m => m.Id == marker.Id);
        if (index >= 0)
        {
            _markers[index] = marker;
        }

        return Task.CompletedTask;
    }

    public Task<StartupMarker?> GetMostRecentAsync(CancellationToken cancellationToken) =>
        Task.FromResult(_markers.OrderByDescending(m => m.StartedAtUtc).FirstOrDefault());

    public Task<IReadOnlyList<StartupMarker>> GetRecentAsync(int count, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<StartupMarker>>(
            [.. _markers.OrderByDescending(m => m.StartedAtUtc).Take(count)]);
}
