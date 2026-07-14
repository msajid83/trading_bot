namespace TradingBot.Contracts.Ipc;

/// <summary>Well-known named-pipe names for the Service↔Desktop IPC channel(s).</summary>
public static class IpcPipeNames
{
    /// <summary>The health-status query/response channel.</summary>
    public const string Health = "TradingBot.Ipc.Health";

    /// <summary>The dashboard-snapshot query/response channel.</summary>
    public const string Dashboard = "TradingBot.Ipc.Dashboard";

    /// <summary>The policy settings query/apply-override/rollback channel.</summary>
    public const string Policy = "TradingBot.Ipc.Policy";

    /// <summary>The chart candle/trade-marker query channel.</summary>
    public const string Chart = "TradingBot.Ipc.Chart";

    /// <summary>The trade-control channel (pause/resume, emergency stop, approvals, re-authentication).</summary>
    public const string TradeControl = "TradingBot.Ipc.TradeControl";

    /// <summary>The alerts/reports channel.</summary>
    public const string Alerts = "TradingBot.Ipc.Alerts";

    /// <summary>The Testnet-readiness/live-gating channel (unlock, revoke, readiness report).</summary>
    public const string LiveGating = "TradingBot.Ipc.LiveGating";
}
