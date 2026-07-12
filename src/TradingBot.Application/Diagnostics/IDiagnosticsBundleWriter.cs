using TradingBot.Domain.Diagnostics;

namespace TradingBot.Application.Diagnostics;

/// <summary>Writes a <see cref="DiagnosticsManifest"/> plus the current log files into a single
/// archive an operator can hand to support without shell access to the machine. Implemented in
/// Infrastructure, which owns the real file-system/compression I/O.</summary>
public interface IDiagnosticsBundleWriter
{
    /// <summary>Returns the full path of the written bundle archive.</summary>
    public Task<string> WriteAsync(DiagnosticsManifest manifest, CancellationToken cancellationToken);
}
