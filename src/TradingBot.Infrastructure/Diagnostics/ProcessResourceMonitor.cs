using System.Diagnostics;
using TradingBot.Application.Diagnostics;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Infrastructure.Diagnostics;

/// <summary>
/// Samples the current process's CPU/memory usage and the free/total space of the drive hosting
/// <paramref name="diskPathToMonitor"/> (constructor parameter). CPU usage is reported as the
/// average utilization since process start (total processor time consumed divided by wall-clock
/// time elapsed, normalized by core count) rather than an instantaneous rate — an instantaneous
/// rate needs two time-spaced samples and a background sampling loop; the since-start average is
/// a real, non-placeholder metric that a single synchronous read can produce, which is what an
/// on-demand health/readiness query needs.
/// </summary>
public sealed class ProcessResourceMonitor(string diskPathToMonitor) : IResourceMonitor
{
    public Task<ResourceSnapshot> CaptureAsync(Instant now, CancellationToken cancellationToken)
    {
        using Process process = Process.GetCurrentProcess();

        // process.StartTime is OS-reported process metadata (like Environment.ProcessId), not a
        // "read the current time" call — but "now" itself must still come from the caller's
        // TimeProvider-sourced parameter, never a direct DateTime.UtcNow read here.
        var processStartedAtUtc = new DateTimeOffset(process.StartTime.ToUniversalTime(), TimeSpan.Zero);
        TimeSpan wallClockElapsed = now.Value - processStartedAtUtc;
        decimal cpuUsagePercent = 0m;

        if (wallClockElapsed > TimeSpan.Zero)
        {
            double rawPercent = process.TotalProcessorTime.TotalMilliseconds
                / (wallClockElapsed.TotalMilliseconds * Environment.ProcessorCount) * 100.0;
            cpuUsagePercent = Math.Clamp((decimal)rawPercent, 0m, 100m);
        }

        var drive = new DriveInfo(Path.GetPathRoot(diskPathToMonitor) ?? diskPathToMonitor);

        ResourceSnapshot snapshot = ResourceSnapshot.Create(
            now,
            cpuUsagePercent,
            process.WorkingSet64,
            drive.IsReady ? drive.AvailableFreeSpace : 0,
            drive.IsReady ? drive.TotalSize : 0);

        return Task.FromResult(snapshot);
    }
}
