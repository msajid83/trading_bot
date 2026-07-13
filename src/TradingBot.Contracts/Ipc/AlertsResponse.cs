namespace TradingBot.Contracts.Ipc;

/// <summary>The result of any <see cref="AlertsRequest"/>.</summary>
public sealed record AlertsResponse
{
    public required bool Success { get; init; }

    public string? ErrorMessage { get; init; }

    /// <summary>Set after <c>"GetRecentAlerts"</c>.</summary>
    public IReadOnlyList<AlertDto>? Alerts { get; init; }

    /// <summary>Set after <c>"GenerateReport"</c>.</summary>
    public bool? ReportAvailable { get; init; }

    public string? ReportUnavailableReason { get; init; }

    public PerformanceReportDto? Report { get; init; }
}
