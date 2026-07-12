using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Diagnostics;

/// <summary>Samples current process/host resource usage. Implemented against real OS APIs in
/// Infrastructure (<c>ProcessResourceMonitor</c>); the port exists so callers in Application
/// (e.g. <see cref="DiagnosticsManifestBuilder"/>) never take a direct dependency on
/// <see cref="System.Diagnostics.Process"/> or <see cref="System.IO.DriveInfo"/>.</summary>
public interface IResourceMonitor
{
    public Task<ResourceSnapshot> CaptureAsync(Instant now, CancellationToken cancellationToken);
}
