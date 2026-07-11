namespace TradingBot.Infrastructure.Diagnostics;

/// <summary>Where <see cref="StartupMarkerStore"/> persists the marker file.</summary>
public sealed class StartupMarkerStoreOptions
{
    public required string FilePath { get; init; }

    public static StartupMarkerStoreOptions Default { get; } = new()
    {
        FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TradingBot",
            "startup-marker.json"),
    };
}
