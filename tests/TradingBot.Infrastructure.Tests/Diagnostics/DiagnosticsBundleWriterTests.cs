using System.IO.Compression;
using TradingBot.Domain.Audit;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Diagnostics;

namespace TradingBot.Infrastructure.Tests.Diagnostics;

/// <summary>Integration tests against the real file system (temp directories, real zip
/// creation) — mirrors the isolated-temp-directory pattern used by the DPAPI vault (stage 04)
/// and startup marker store (stage 05) tests.</summary>
public sealed class DiagnosticsBundleWriterTests : IDisposable
{
    private readonly string _logDirectory = Path.Combine(Path.GetTempPath(), $"TradingBotDiagLogs_{Guid.NewGuid():N}");
    private readonly string _outputDirectory = Path.Combine(Path.GetTempPath(), $"TradingBotDiagOutput_{Guid.NewGuid():N}");

    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static DiagnosticsManifest SampleManifest() => DiagnosticsManifest.Create(
        Now(),
        "1.0.0",
        "Running",
        ReadinessReport.Create([], Now()),
        LivenessStatus.Evaluate(Now(), Now(), TimeSpan.FromSeconds(30)),
        ResourceSnapshot.Create(Now(), 1m, 1, 1, 2),
        [StartupMarker.CreateForStartup(Now(), "1.0.0")],
        [AuditEntry.CreateFirst("Type", "payload", Now())]);

    [Fact]
    public async Task WriteAsync_ProducesAZipContainingTheManifest()
    {
        var sut = new DiagnosticsBundleWriter(_logDirectory, _outputDirectory);

        string bundlePath = await sut.WriteAsync(SampleManifest(), CancellationToken.None);

        File.Exists(bundlePath).Should().BeTrue();
        using ZipArchive archive = ZipFile.OpenRead(bundlePath);
        archive.Entries.Should().Contain(e => e.FullName == "manifest.json");
    }

    [Fact]
    public async Task WriteAsync_TheManifestContainsTheExpectedBotState()
    {
        var sut = new DiagnosticsBundleWriter(_logDirectory, _outputDirectory);

        string bundlePath = await sut.WriteAsync(SampleManifest(), CancellationToken.None);

        using ZipArchive archive = ZipFile.OpenRead(bundlePath);
        ZipArchiveEntry manifestEntry = archive.GetEntry("manifest.json")!;
        using var reader = new StreamReader(manifestEntry.Open());
        string manifestJson = await reader.ReadToEndAsync();

        manifestJson.Should().Contain("\"BotState\": \"Running\"");
    }

    [Fact]
    public async Task WriteAsync_IncludesExistingLogFiles()
    {
        Directory.CreateDirectory(_logDirectory);
        await File.WriteAllTextAsync(Path.Combine(_logDirectory, "tradingbot-20260101.log"), "{\"Message\":\"hello\"}");

        var sut = new DiagnosticsBundleWriter(_logDirectory, _outputDirectory);
        string bundlePath = await sut.WriteAsync(SampleManifest(), CancellationToken.None);

        using ZipArchive archive = ZipFile.OpenRead(bundlePath);
        archive.Entries.Should().Contain(e => e.FullName == "logs/tradingbot-20260101.log");
    }

    [Fact]
    public async Task WriteAsync_WithNoLogDirectoryYet_StillWritesTheManifest()
    {
        // The log directory may not exist yet on a brand-new install; that must not fail the
        // whole bundle, just mean it has no log files to include.
        var sut = new DiagnosticsBundleWriter(_logDirectory, _outputDirectory);

        string bundlePath = await sut.WriteAsync(SampleManifest(), CancellationToken.None);

        File.Exists(bundlePath).Should().BeTrue();
    }

    [Fact]
    public async Task WriteAsync_CalledTwice_ReplacesThePreviousBundleForTheSameTimestamp()
    {
        var sut = new DiagnosticsBundleWriter(_logDirectory, _outputDirectory);
        DiagnosticsManifest manifest = SampleManifest();

        string firstPath = await sut.WriteAsync(manifest, CancellationToken.None);
        string secondPath = await sut.WriteAsync(manifest, CancellationToken.None);

        firstPath.Should().Be(secondPath);
        File.Exists(secondPath).Should().BeTrue();
    }

    [Fact]
    public async Task WriteAsync_DoesNotLeaveAStagingDirectoryBehind()
    {
        var sut = new DiagnosticsBundleWriter(_logDirectory, _outputDirectory);
        int tempEntriesBefore = Directory.GetDirectories(Path.GetTempPath(), "TradingBotDiagnostics_*").Length;

        await sut.WriteAsync(SampleManifest(), CancellationToken.None);

        int tempEntriesAfter = Directory.GetDirectories(Path.GetTempPath(), "TradingBotDiagnostics_*").Length;
        tempEntriesAfter.Should().Be(tempEntriesBefore);
    }

    public void Dispose()
    {
        if (Directory.Exists(_logDirectory))
        {
            Directory.Delete(_logDirectory, recursive: true);
        }

        if (Directory.Exists(_outputDirectory))
        {
            Directory.Delete(_outputDirectory, recursive: true);
        }
    }
}
