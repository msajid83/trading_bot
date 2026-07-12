using TradingBot.Application.Diagnostics;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Infrastructure.Diagnostics;

/// <summary>
/// Reports Unhealthy once free space on the drive hosting <paramref name="pathToMonitor"/> drops
/// below <paramref name="minimumFreeBytes"/>, and Degraded below twice that — a database that
/// runs out of disk space mid-write is exactly the kind of "database/disk failure" the
/// Operational Safety Policy requires the platform to pause/halt on, so readiness needs to
/// surface the warning sign before it becomes an outage.
/// </summary>
public sealed class DiskSpaceReadinessCheck(string pathToMonitor, long minimumFreeBytes) : IReadinessCheck
{
    private const string CheckName = "DiskSpace";

    public Task<ReadinessCheckResult> CheckAsync(Instant now, CancellationToken cancellationToken)
    {
        var drive = new DriveInfo(Path.GetPathRoot(pathToMonitor) ?? pathToMonitor);

        if (!drive.IsReady)
        {
            return Task.FromResult(ReadinessCheckResult.Create(
                CheckName, ReadinessStatus.Unhealthy, $"Drive '{drive.Name}' is not ready.", now));
        }

        long freeBytes = drive.AvailableFreeSpace;

        ReadinessCheckResult result = freeBytes switch
        {
            var free when free < minimumFreeBytes => ReadinessCheckResult.Create(
                CheckName, ReadinessStatus.Unhealthy,
                $"{free:N0} bytes free on '{drive.Name}', below the {minimumFreeBytes:N0} byte minimum.", now),
            var free when free < minimumFreeBytes * 2 => ReadinessCheckResult.Create(
                CheckName, ReadinessStatus.Degraded,
                $"{free:N0} bytes free on '{drive.Name}', below twice the {minimumFreeBytes:N0} byte minimum.", now),
            var free => ReadinessCheckResult.Create(
                CheckName, ReadinessStatus.Healthy, $"{free:N0} bytes free on '{drive.Name}'.", now),
        };

        return Task.FromResult(result);
    }
}
