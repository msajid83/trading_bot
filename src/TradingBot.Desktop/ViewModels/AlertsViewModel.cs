using System.IO;
using System.Windows.Input;
using TradingBot.Contracts.Ipc;
using TradingBot.Desktop.Mvvm;

namespace TradingBot.Desktop.ViewModels;

/// <summary>
/// Backs the Alerts tab: the recorded alert history (<c>"GetRecentAlerts"</c>) and the P&amp;L/
/// risk report (<c>"GenerateReport"</c>, which this build always reports unavailable for — no
/// live orchestration loop or persisted trade history exists yet, the same honest-minimal-contract
/// gap every other panel in this codebase already reports). Every alert not previously seen (by
/// <see cref="AlertDto.Id"/>, tracked locally) is forwarded to the constructor's
/// <c>onNewAlert</c> callback once — the caller (<see cref="App"/>) wires that to
/// <c>Notifications.WindowsToastNotifier</c> so a refresh never re-toasts an alert the operator
/// has already been shown.
/// </summary>
public sealed class AlertsViewModel : ObservableObject
{
    private readonly IAlertsIpcClient _client;
    private readonly Action<AlertDto> _onNewAlert;
    private readonly HashSet<Guid> _seenAlertIds = [];

    private string _statusMessage = "Not fetched yet";
    private IReadOnlyList<AlertDto> _alerts = [];
    private string _reportStatus = "Not fetched yet";
    private PerformanceReportDto? _report;

    public AlertsViewModel(IAlertsIpcClient client)
        : this(client, static _ => { })
    {
    }

    public AlertsViewModel(IAlertsIpcClient client, Action<AlertDto> onNewAlert)
    {
        _client = client;
        _onNewAlert = onNewAlert;

        RefreshCommand = new RelayCommand(RefreshAsync);
        GenerateReportCommand = new RelayCommand(GenerateReportAsync);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public IReadOnlyList<AlertDto> Alerts
    {
        get => _alerts;
        private set => SetProperty(ref _alerts, value);
    }

    public string ReportStatus
    {
        get => _reportStatus;
        private set => SetProperty(ref _reportStatus, value);
    }

    public PerformanceReportDto? Report
    {
        get => _report;
        private set => SetProperty(ref _report, value);
    }

    public ICommand RefreshCommand { get; }

    public ICommand GenerateReportCommand { get; }

    public async Task RefreshAsync()
    {
        try
        {
            AlertsResponse response = await _client
                .SendAsync(new AlertsRequest { Operation = "GetRecentAlerts" }, TimeSpan.FromSeconds(5), CancellationToken.None)
                .ConfigureAwait(true);

            if (!response.Success)
            {
                StatusMessage = $"Rejected: {response.ErrorMessage}";
                return;
            }

            StatusMessage = "Success";
            IReadOnlyList<AlertDto> alerts = response.Alerts ?? [];
            Alerts = alerts;

            foreach (AlertDto alert in alerts)
            {
                if (_seenAlertIds.Add(alert.Id))
                {
                    _onNewAlert(alert);
                }
            }
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            StatusMessage = $"Disconnected: {ex.Message}";
        }
    }

    public async Task GenerateReportAsync()
    {
        try
        {
            AlertsResponse response = await _client
                .SendAsync(new AlertsRequest { Operation = "GenerateReport" }, TimeSpan.FromSeconds(5), CancellationToken.None)
                .ConfigureAwait(true);

            if (!response.Success)
            {
                ReportStatus = $"Rejected: {response.ErrorMessage}";
                return;
            }

            if (response.ReportAvailable == true)
            {
                Report = response.Report;
                ReportStatus = "Report generated.";
            }
            else
            {
                Report = null;
                ReportStatus = response.ReportUnavailableReason ?? "Report unavailable.";
            }
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            ReportStatus = $"Disconnected: {ex.Message}";
        }
    }
}
