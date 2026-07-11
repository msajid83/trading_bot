using System.Text.Json;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Primitives;

namespace TradingBot.Infrastructure.Diagnostics;

/// <summary>
/// Persists <see cref="StartupMarker"/> as a single JSON file, following the same "domain type
/// stays free of serialization attributes; Infrastructure maps to/from a plain DTO" convention
/// as <c>TradingBot.Application.Configuration</c>'s importer/exporter (ADR 0004). File-based for
/// this stage, like <c>DpapiSecretVault</c>; stage 06 migrates the storage medium to SQLite.
/// </summary>
public sealed class StartupMarkerStore(StartupMarkerStoreOptions options) : IDisposable
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    private sealed class MarkerDto
    {
        public DateTimeOffset StartedAtUtc { get; set; }

        public bool IsCleanShutdown { get; set; }

        public DateTimeOffset? CleanShutdownAtUtc { get; set; }

        public string ProcessVersion { get; set; } = string.Empty;
    }

    public async Task<StartupMarker?> LoadAsync(CancellationToken cancellationToken)
    {
        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!File.Exists(options.FilePath))
            {
                return null;
            }

            await using FileStream stream = File.OpenRead(options.FilePath);
            MarkerDto? dto = await JsonSerializer.DeserializeAsync<MarkerDto>(stream, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            if (dto is null)
            {
                return null;
            }

            StartupMarker marker = StartupMarker.CreateForStartup(Instant.FromUtc(dto.StartedAtUtc), dto.ProcessVersion);

            return dto.IsCleanShutdown && dto.CleanShutdownAtUtc is { } cleanAt
                ? marker.WithCleanShutdown(Instant.FromUtc(cleanAt))
                : marker;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task SaveAsync(StartupMarker marker, CancellationToken cancellationToken)
    {
        Guard.AgainstNull(marker, nameof(marker));

        string? directory = Path.GetDirectoryName(options.FilePath);

        var dto = new MarkerDto
        {
            StartedAtUtc = marker.StartedAtUtc.Value,
            IsCleanShutdown = marker.IsCleanShutdown,
            CleanShutdownAtUtc = marker.CleanShutdownAtUtc?.Value,
            ProcessVersion = marker.ProcessVersion,
        };

        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            await using FileStream stream = File.Create(options.FilePath);
            await JsonSerializer.SerializeAsync(stream, dto, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public void Dispose() => _semaphore.Dispose();
}
