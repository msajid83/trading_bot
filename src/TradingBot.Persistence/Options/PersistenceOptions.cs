namespace TradingBot.Persistence.Options;

/// <summary>Where the SQLite database file lives — same
/// <c>%LOCALAPPDATA%\TradingBot\...</c> convention as the DPAPI vault (stage 04) and the
/// file-based startup marker it replaces (stage 05).</summary>
public sealed class PersistenceOptions
{
    public required string DatabasePath { get; init; }

    public static PersistenceOptions Default { get; } = new()
    {
        DatabasePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TradingBot",
            "tradingbot.db"),
    };

    // "Default Timeout" maps to SQLite's busy_timeout: how long a connection waits for another
    // writer's transaction to finish before giving up with SQLITE_BUSY, rather than failing
    // immediately. SQLite only ever allows one writer at a time, so concurrent audit-log
    // appends (see AuditLogRepository) rely on this to queue instead of erroring under normal
    // contention.
    public string ConnectionString => $"Data Source={DatabasePath};Default Timeout=30";
}
