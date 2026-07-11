namespace TradingBot.Contracts.Ipc;

/// <summary>Well-known named-pipe names for the Service↔Desktop IPC channel(s).</summary>
public static class IpcPipeNames
{
    /// <summary>The health-status query/response channel.</summary>
    public const string Health = "TradingBot.Ipc.Health";
}
