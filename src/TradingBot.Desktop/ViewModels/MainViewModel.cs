using System.IO;
using System.Windows.Input;
using TradingBot.Contracts.Ipc;
using TradingBot.Desktop.Mvvm;

namespace TradingBot.Desktop.ViewModels;

/// <summary>
/// Backs the main window's minimal health display: connect to the Service over IPC, show what
/// it reports, and let the operator manually refresh. The full dashboard (charts, market
/// scanner, strategy controls) is stage 31/32 — this stage's UI surface is deliberately limited
/// to proving the IPC channel actually works end to end.
/// </summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly IHealthIpcClient _healthIpcClient;
    private readonly TimeProvider _timeProvider;

    private string _connectionStatus = "Not connected";
    private string? _botState;
    private bool? _isHealthy;
    private bool? _recoveredFromUncleanShutdown;
    private DateTimeOffset? _lastUpdatedUtc;

    public MainViewModel(IHealthIpcClient healthIpcClient, TimeProvider timeProvider)
    {
        _healthIpcClient = healthIpcClient;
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

    public ICommand RefreshCommand { get; }

    public async Task RefreshAsync()
    {
        ConnectionStatus = "Connecting...";

        try
        {
            HealthStatusResponse response = await _healthIpcClient
                .GetHealthStatusAsync(TimeSpan.FromSeconds(5), CancellationToken.None)
                .ConfigureAwait(true);

            ConnectionStatus = "Connected";
            BotState = response.BotState;
            IsHealthy = response.IsHealthy;
            RecoveredFromUncleanShutdown = response.RecoveredFromUncleanShutdown;
            LastUpdatedUtc = _timeProvider.GetUtcNow();
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            // The Service may simply not be running yet (or the operator hasn't started it) —
            // this is an expected, recoverable connection state, not an application crash.
            ConnectionStatus = $"Disconnected: {ex.Message}";
            BotState = null;
            IsHealthy = null;
        }
    }
}
