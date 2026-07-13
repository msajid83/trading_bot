using System.IO;
using System.Windows.Input;
using TradingBot.Contracts.Ipc;
using TradingBot.Desktop.Mvvm;

namespace TradingBot.Desktop.ViewModels;

/// <summary>
/// Backs the main window's dashboard: connect to the Service over IPC and show everything it can
/// honestly report — process health (stage 07/08) plus overview, balances, market scanner, and
/// data-quality status (stage 31). Exposure, P&amp;L, regime, signals, rejected opportunities,
/// and circuit breakers are surfaced too, each showing the Service's own explanation for why that
/// data has nothing to report yet, rather than being silently omitted or showing fabricated
/// values — see <c>Application.Dashboard.DashboardSnapshot</c>'s own doc comment and ADR 0032.
/// One "Refresh" action updates both the health and dashboard channels together, since an
/// operator watching this window cares about the combined picture, not two separately-timed ones.
/// </summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly IHealthIpcClient _healthIpcClient;
    private readonly IDashboardIpcClient _dashboardIpcClient;
    private readonly TimeProvider _timeProvider;

    private string _connectionStatus = "Not connected";
    private string? _botState;
    private bool? _isHealthy;
    private bool? _recoveredFromUncleanShutdown;
    private DateTimeOffset? _lastUpdatedUtc;
    private bool? _isLive;
    private bool? _isReady;
    private double? _cpuUsagePercent;
    private long? _workingSetBytes;
    private long? _diskFreeBytes;

    private string? _operatingMode;
    private string _balancesStatus = "Not fetched yet";
    private IReadOnlyList<BalanceDto> _balances = [];
    private string _scannerStatus = "Not fetched yet";
    private IReadOnlyList<ScannerEntryDto> _scanner = [];
    private string _dataQualityStatus = "Not fetched yet";
    private string _exposureStatus = "Not fetched yet";
    private string _pnlStatus = "Not fetched yet";
    private string _regimeStatus = "Not fetched yet";
    private string _signalsStatus = "Not fetched yet";
    private string _rejectedOpportunitiesStatus = "Not fetched yet";
    private string _breakersStatus = "Not fetched yet";

    public MainViewModel(IHealthIpcClient healthIpcClient, IDashboardIpcClient dashboardIpcClient, TimeProvider timeProvider)
    {
        _healthIpcClient = healthIpcClient;
        _dashboardIpcClient = dashboardIpcClient;
        _timeProvider = timeProvider;
        RefreshCommand = new RelayCommand(RefreshAsync);
    }

    public string ConnectionStatus
    {
        get => _connectionStatus;
        private set => SetProperty(ref _connectionStatus, value);
    }

    public string? BotState
    {
        get => _botState;
        private set => SetProperty(ref _botState, value);
    }

    public bool? IsHealthy
    {
        get => _isHealthy;
        private set => SetProperty(ref _isHealthy, value);
    }

    public bool? RecoveredFromUncleanShutdown
    {
        get => _recoveredFromUncleanShutdown;
        private set => SetProperty(ref _recoveredFromUncleanShutdown, value);
    }

    public DateTimeOffset? LastUpdatedUtc
    {
        get => _lastUpdatedUtc;
        private set => SetProperty(ref _lastUpdatedUtc, value);
    }

    public bool? IsLive
    {
        get => _isLive;
        private set => SetProperty(ref _isLive, value);
    }

    public bool? IsReady
    {
        get => _isReady;
        private set => SetProperty(ref _isReady, value);
    }

    public double? CpuUsagePercent
    {
        get => _cpuUsagePercent;
        private set => SetProperty(ref _cpuUsagePercent, value);
    }

    public long? WorkingSetBytes
    {
        get => _workingSetBytes;
        private set => SetProperty(ref _workingSetBytes, value);
    }

    public long? DiskFreeBytes
    {
        get => _diskFreeBytes;
        private set => SetProperty(ref _diskFreeBytes, value);
    }

    public string? OperatingMode
    {
        get => _operatingMode;
        private set => SetProperty(ref _operatingMode, value);
    }

    public string BalancesStatus
    {
        get => _balancesStatus;
        private set => SetProperty(ref _balancesStatus, value);
    }

    public IReadOnlyList<BalanceDto> Balances
    {
        get => _balances;
        private set => SetProperty(ref _balances, value);
    }

    public string ScannerStatus
    {
        get => _scannerStatus;
        private set => SetProperty(ref _scannerStatus, value);
    }

    /// <summary>Also backs the data-quality panel (age/staleness columns) — both panels read the
    /// same real, on-demand candle fetch; see <see cref="DashboardSnapshotResponse"/>'s doc comment.</summary>
    public IReadOnlyList<ScannerEntryDto> Scanner
    {
        get => _scanner;
        private set => SetProperty(ref _scanner, value);
    }

    public string DataQualityStatus
    {
        get => _dataQualityStatus;
        private set => SetProperty(ref _dataQualityStatus, value);
    }

    public string ExposureStatus
    {
        get => _exposureStatus;
        private set => SetProperty(ref _exposureStatus, value);
    }

    public string PnlStatus
    {
        get => _pnlStatus;
        private set => SetProperty(ref _pnlStatus, value);
    }

    public string RegimeStatus
    {
        get => _regimeStatus;
        private set => SetProperty(ref _regimeStatus, value);
    }

    public string SignalsStatus
    {
        get => _signalsStatus;
        private set => SetProperty(ref _signalsStatus, value);
    }

    public string RejectedOpportunitiesStatus
    {
        get => _rejectedOpportunitiesStatus;
        private set => SetProperty(ref _rejectedOpportunitiesStatus, value);
    }

    public string BreakersStatus
    {
        get => _breakersStatus;
        private set => SetProperty(ref _breakersStatus, value);
    }

    public ICommand RefreshCommand { get; }

    public async Task RefreshAsync()
    {
        ConnectionStatus = "Connecting...";

        try
        {
            HealthStatusResponse health = await _healthIpcClient
                .GetHealthStatusAsync(TimeSpan.FromSeconds(5), CancellationToken.None)
                .ConfigureAwait(true);

            ConnectionStatus = "Connected";
            BotState = health.BotState;
            IsHealthy = health.IsHealthy;
            RecoveredFromUncleanShutdown = health.RecoveredFromUncleanShutdown;
            LastUpdatedUtc = _timeProvider.GetUtcNow();
            IsLive = health.IsLive;
            IsReady = health.IsReady;
            CpuUsagePercent = health.CpuUsagePercent;
            WorkingSetBytes = health.WorkingSetBytes;
            DiskFreeBytes = health.DiskFreeBytes;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            // The Service may simply not be running yet (or the operator hasn't started it) —
            // this is an expected, recoverable connection state, not an application crash.
            ConnectionStatus = $"Disconnected: {ex.Message}";
            BotState = null;
            IsHealthy = null;
            IsLive = null;
            IsReady = null;
            CpuUsagePercent = null;
            WorkingSetBytes = null;
            DiskFreeBytes = null;
        }

        try
        {
            DashboardSnapshotResponse dashboard = await _dashboardIpcClient
                .GetDashboardSnapshotAsync(TimeSpan.FromSeconds(5), CancellationToken.None)
                .ConfigureAwait(true);

            OperatingMode = dashboard.OperatingMode;

            BalancesStatus = dashboard.BalancesAvailable ? "Available" : $"Unavailable: {dashboard.BalancesUnavailableReason}";
            Balances = dashboard.Balances;

            ScannerStatus = dashboard.ScannerAvailable
                ? dashboard.Scanner.Count == 0 ? "Available (no symbols configured)" : "Available"
                : $"Unavailable: {dashboard.ScannerUnavailableReason}";
            Scanner = dashboard.Scanner;

            DataQualityStatus = dashboard.DataQualityAvailable
                ? dashboard.Scanner.Count == 0 ? "Available (no symbols configured)" : "Available"
                : $"Unavailable: {dashboard.DataQualityUnavailableReason}";

            ExposureStatus = dashboard.ExposureAvailable ? "Available" : $"Unavailable: {dashboard.ExposureUnavailableReason}";
            PnlStatus = dashboard.PnlAvailable ? "Available" : $"Unavailable: {dashboard.PnlUnavailableReason}";
            RegimeStatus = dashboard.RegimeAvailable ? "Available" : $"Unavailable: {dashboard.RegimeUnavailableReason}";
            SignalsStatus = dashboard.SignalsAvailable ? "Available" : $"Unavailable: {dashboard.SignalsUnavailableReason}";
            RejectedOpportunitiesStatus = dashboard.RejectedOpportunitiesAvailable
                ? "Available"
                : $"Unavailable: {dashboard.RejectedOpportunitiesUnavailableReason}";
            BreakersStatus = dashboard.BreakersAvailable ? "Available" : $"Unavailable: {dashboard.BreakersUnavailableReason}";
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            const string disconnected = "Disconnected from Service";
            OperatingMode = null;
            BalancesStatus = disconnected;
            Balances = [];
            ScannerStatus = disconnected;
            Scanner = [];
            DataQualityStatus = disconnected;
            ExposureStatus = disconnected;
            PnlStatus = disconnected;
            RegimeStatus = disconnected;
            SignalsStatus = disconnected;
            RejectedOpportunitiesStatus = disconnected;
            BreakersStatus = disconnected;
        }
    }
}
