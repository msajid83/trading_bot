using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using TradingBot.Application.Diagnostics;
using TradingBot.Domain.Diagnostics;

namespace TradingBot.Infrastructure.Diagnostics;

/// <summary>
/// Assembles a single zip archive an operator can hand to support without shell access to the
/// machine: a <c>manifest.json</c> built from <see cref="DiagnosticsManifest"/>, plus a copy of
/// every current log file. The log files themselves need no further redaction here — Serilog's
/// <see cref="Logging.RedactingEnricher"/> already scrubbed sensitive property values before any
/// sink (including the file sink) ever wrote them, so a file that was safe to write is safe to
/// bundle.
/// </summary>
public sealed class DiagnosticsBundleWriter(string logDirectory, string outputDirectory) : IDiagnosticsBundleWriter
{
    private static readonly JsonSerializerOptions ManifestOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public async Task<string> WriteAsync(DiagnosticsManifest manifest, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(outputDirectory);

        string timestamp = manifest.GeneratedAtUtc.Value.ToString("yyyyMMddTHHmmssZ", CultureInfo.InvariantCulture);
        string stagingDirectory = Path.Combine(Path.GetTempPath(), $"TradingBotDiagnostics_{Guid.NewGuid():N}");
        string bundlePath = Path.Combine(outputDirectory, $"diagnostics-{timestamp}.zip");

        Directory.CreateDirectory(stagingDirectory);

        try
        {
            string manifestPath = Path.Combine(stagingDirectory, "manifest.json");
            string manifestJson = JsonSerializer.Serialize(manifest, ManifestOptions);
            await File.WriteAllTextAsync(manifestPath, manifestJson, cancellationToken).ConfigureAwait(false);

            CopyLogFiles(stagingDirectory);

            if (File.Exists(bundlePath))
            {
                // A bundle is always a fresh snapshot for its timestamp, never an in-place update.
                File.Delete(bundlePath);
            }

            ZipFile.CreateFromDirectory(stagingDirectory, bundlePath, CompressionLevel.Optimal, includeBaseDirectory: false);

            return bundlePath;
        }
        finally
        {
            Directory.Delete(stagingDirectory, recursive: true);
        }
    }

    private void CopyLogFiles(string stagingDirectory)
    {
        if (!Directory.Exists(logDirectory))
        {
            return;
        }

        string logsStagingDirectory = Path.Combine(stagingDirectory, "logs");
        Directory.CreateDirectory(logsStagingDirectory);

        foreach (string logFilePath in Directory.EnumerateFiles(logDirectory))
        {
            string destination = Path.Combine(logsStagingDirectory, Path.GetFileName(logFilePath));
            File.Copy(logFilePath, destination, overwrite: true);
        }
    }
}
