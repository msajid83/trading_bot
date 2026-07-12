using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Diagnostics;

/// <summary>A point-in-time reading of process/host resource usage, feeding both structured logs
/// and readiness checks (e.g. low disk space). Validated at construction so a negative byte count
/// or an out-of-range percentage — a bug in the sampling code, never legitimate input — fails
/// immediately rather than propagating into a log line or a diagnostics bundle.</summary>
public sealed record ResourceSnapshot
{
    private ResourceSnapshot(
        Instant capturedAtUtc, decimal cpuUsagePercent, long workingSetBytes, long diskFreeBytes, long diskTotalBytes)
    {
        CapturedAtUtc = capturedAtUtc;
        CpuUsagePercent = cpuUsagePercent;
        WorkingSetBytes = workingSetBytes;
        DiskFreeBytes = diskFreeBytes;
        DiskTotalBytes = diskTotalBytes;
    }

    public Instant CapturedAtUtc { get; }

    public decimal CpuUsagePercent { get; }

    public long WorkingSetBytes { get; }

    public long DiskFreeBytes { get; }

    public long DiskTotalBytes { get; }

    public decimal DiskFreePercent => DiskTotalBytes == 0 ? 0m : DiskFreeBytes / (decimal)DiskTotalBytes * 100m;

    public static ResourceSnapshot Create(
        Instant capturedAtUtc, decimal cpuUsagePercent, long workingSetBytes, long diskFreeBytes, long diskTotalBytes)
    {
        Guard.AgainstOutOfRange(cpuUsagePercent, 0m, 100m, nameof(cpuUsagePercent));

        if (workingSetBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(workingSetBytes), workingSetBytes, "Value must not be negative.");
        }

        if (diskFreeBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(diskFreeBytes), diskFreeBytes, "Value must not be negative.");
        }

        if (diskTotalBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(diskTotalBytes), diskTotalBytes, "Value must not be negative.");
        }

        if (diskFreeBytes > diskTotalBytes)
        {
            throw new ArgumentException(
                $"Disk free bytes ({diskFreeBytes}) must not exceed disk total bytes ({diskTotalBytes}).",
                nameof(diskFreeBytes));
        }

        return new ResourceSnapshot(capturedAtUtc, cpuUsagePercent, workingSetBytes, diskFreeBytes, diskTotalBytes);
    }
}
