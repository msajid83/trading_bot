using TradingBot.Domain.Bot;
using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Diagnostics;

namespace TradingBot.Infrastructure.Tests.Diagnostics;

public sealed class StartupMarkerStoreTests : IDisposable
{
    private readonly string _tempFile = Path.Combine(Path.GetTempPath(), $"TradingBotMarkerTests_{Guid.NewGuid():N}.json");

    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private StartupMarkerStore CreateStore() => new(new StartupMarkerStoreOptions { FilePath = _tempFile });

    [Fact]
    public async Task LoadAsync_WhenFileDoesNotExist_ReturnsNull()
    {
        StartupMarkerStore store = CreateStore();

        StartupMarker? loaded = await store.LoadAsync(CancellationToken.None);

        loaded.Should().BeNull();
    }

    [Fact]
    public async Task SaveAsync_ThenLoadAsync_RoundTripsDirtyMarker()
    {
        StartupMarkerStore store = CreateStore();
        StartupMarker marker = StartupMarker.CreateForStartup(Now(), "1.2.3");

        await store.SaveAsync(marker, CancellationToken.None);
        StartupMarker? loaded = await store.LoadAsync(CancellationToken.None);

        loaded.Should().NotBeNull();
        loaded!.IsCleanShutdown.Should().BeFalse();
        loaded.StartedAtUtc.Should().Be(marker.StartedAtUtc);
    }

    [Fact]
    public async Task SaveAsync_ThenLoadAsync_RoundTripsCleanMarker()
    {
        StartupMarkerStore store = CreateStore();
        StartupMarker marker = StartupMarker.CreateForStartup(Now(), "1.2.3").WithCleanShutdown(Now());

        await store.SaveAsync(marker, CancellationToken.None);
        StartupMarker? loaded = await store.LoadAsync(CancellationToken.None);

        loaded.Should().NotBeNull();
        loaded!.IsCleanShutdown.Should().BeTrue();
        loaded.CleanShutdownAtUtc.Should().Be(marker.CleanShutdownAtUtc);
    }

    [Fact]
    public async Task SaveAsync_CreatesParentDirectoryIfMissing()
    {
        string nestedPath = Path.Combine(
            Path.GetTempPath(), $"TradingBotMarkerTests_{Guid.NewGuid():N}", "nested", "marker.json");
        var store = new StartupMarkerStore(new StartupMarkerStoreOptions { FilePath = nestedPath });

        await store.SaveAsync(StartupMarker.CreateForStartup(Now(), "1.0.0"), CancellationToken.None);

        File.Exists(nestedPath).Should().BeTrue();
        Directory.Delete(Path.GetDirectoryName(Path.GetDirectoryName(nestedPath))!, recursive: true);
    }

    [Fact]
    public async Task SaveAsync_OverwritesPreviousMarker()
    {
        StartupMarkerStore store = CreateStore();
        await store.SaveAsync(StartupMarker.CreateForStartup(Now(), "1.0.0"), CancellationToken.None);

        StartupMarker second = StartupMarker.CreateForStartup(Now(), "2.0.0");
        await store.SaveAsync(second, CancellationToken.None);

        StartupMarker? loaded = await store.LoadAsync(CancellationToken.None);
        loaded!.ProcessVersion.Should().Be("2.0.0");
    }

    [Fact]
    public async Task ConcurrentSaves_AllSucceedWithoutCorruptingTheFile()
    {
        StartupMarkerStore store = CreateStore();

        await Task.WhenAll(Enumerable.Range(0, 10).Select(i =>
            store.SaveAsync(StartupMarker.CreateForStartup(Now(), $"1.0.{i}"), CancellationToken.None)));

        // The file must be well-formed JSON representing one of the writes, not a torn/interleaved mix.
        StartupMarker? loaded = await store.LoadAsync(CancellationToken.None);
        loaded.Should().NotBeNull();
    }

    public void Dispose()
    {
        if (File.Exists(_tempFile))
        {
            File.Delete(_tempFile);
        }
    }
}
