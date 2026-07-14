using System.IO;
using System.Security.Principal;
using System.Windows.Input;
using TradingBot.Contracts.Ipc;
using TradingBot.Desktop.Mvvm;

namespace TradingBot.Desktop.ViewModels;

/// <summary>
/// Backs the Live Gating tab: request/revoke a time-limited, machine-bound live-trading unlock,
/// view its current status, and query the aggregate rollout readiness report (which this build
/// always reports unavailable for — no live walk-forward/paper-trading/Testnet-soak/shadow-mode
/// history exists yet, the same honest-minimal-contract gap every other panel in this codebase
/// already reports). Every request carries the current Windows identity as the acting subject,
/// the same pattern <see cref="TradeControlViewModel"/> already established.
/// </summary>
public sealed class LiveGatingViewModel : ObservableObject
{
    private readonly ILiveGatingIpcClient _client;
    private readonly string _subjectId;
    private readonly string _subjectDisplayName;

    private string _statusMessage = "Not fetched yet";
    private bool _isUnlocked;
    private DateTimeOffset? _unlockExpiresAtUtc;
    private string? _unlockIssuedToDisplayName;
    private string _durationMinutesInput = "60";
    private string _reasonInput = string.Empty;
    private string _readinessStatus = "Not fetched yet";

    public LiveGatingViewModel(ILiveGatingIpcClient client)
        : this(client, ResolveCurrentIdentity())
    {
    }

    internal LiveGatingViewModel(ILiveGatingIpcClient client, (string SubjectId, string DisplayName) identity)
    {
        _client = client;
        _subjectId = identity.SubjectId;
        _subjectDisplayName = identity.DisplayName;

        RefreshCommand = new RelayCommand(RefreshAsync);
        RequestUnlockCommand = new RelayCommand(RequestUnlockAsync);
        RevokeUnlockCommand = new RelayCommand(RevokeUnlockAsync);
        GetReadinessReportCommand = new RelayCommand(GetReadinessReportAsync);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public bool IsUnlocked
    {
        get => _isUnlocked;
        private set => SetProperty(ref _isUnlocked, value);
    }

    public DateTimeOffset? UnlockExpiresAtUtc
    {
        get => _unlockExpiresAtUtc;
        private set => SetProperty(ref _unlockExpiresAtUtc, value);
    }

    public string? UnlockIssuedToDisplayName
    {
        get => _unlockIssuedToDisplayName;
        private set => SetProperty(ref _unlockIssuedToDisplayName, value);
    }

    public string DurationMinutesInput
    {
        get => _durationMinutesInput;
        set => SetProperty(ref _durationMinutesInput, value);
    }

    public string ReasonInput
    {
        get => _reasonInput;
        set => SetProperty(ref _reasonInput, value);
    }

    public string ReadinessStatus
    {
        get => _readinessStatus;
        private set => SetProperty(ref _readinessStatus, value);
    }

    public ICommand RefreshCommand { get; }

    public ICommand RequestUnlockCommand { get; }

    public ICommand RevokeUnlockCommand { get; }

    public ICommand GetReadinessReportCommand { get; }

    public async Task RefreshAsync() =>
        await SendAsync(new LiveGatingRequest { Operation = "GetUnlockStatus", SubjectId = _subjectId, SubjectDisplayName = _subjectDisplayName })
            .ConfigureAwait(true);

    public async Task RequestUnlockAsync()
    {
        if (!int.TryParse(DurationMinutesInput, out int minutes) || minutes <= 0)
        {
            StatusMessage = "Invalid input: duration (minutes) must be a positive whole number.";
            return;
        }

        await SendAsync(new LiveGatingRequest
        {
            Operation = "RequestUnlock", SubjectId = _subjectId, SubjectDisplayName = _subjectDisplayName,
            DurationMinutes = minutes, Reason = ReasonInput,
        }).ConfigureAwait(true);
    }

    public async Task RevokeUnlockAsync() =>
        await SendAsync(new LiveGatingRequest
        {
            Operation = "RevokeUnlock", SubjectId = _subjectId, SubjectDisplayName = _subjectDisplayName, Reason = ReasonInput,
        }).ConfigureAwait(true);

    public async Task GetReadinessReportAsync()
    {
        try
        {
            LiveGatingResponse response = await _client
                .SendAsync(new LiveGatingRequest { Operation = "GetRolloutReadiness", SubjectId = _subjectId, SubjectDisplayName = _subjectDisplayName },
                    TimeSpan.FromSeconds(5), CancellationToken.None)
                .ConfigureAwait(true);

            if (!response.Success)
            {
                ReadinessStatus = $"Rejected: {response.ErrorMessage}";
                return;
            }

            ReadinessStatus = response.ReadinessReportAvailable == true
                ? "Ready."
                : response.ReadinessReportUnavailableReason ?? "Readiness report unavailable.";
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            ReadinessStatus = $"Disconnected: {ex.Message}";
        }
    }

    private async Task SendAsync(LiveGatingRequest request)
    {
        try
        {
            LiveGatingResponse response = await _client.SendAsync(request, TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(true);

            if (response.Success)
            {
                StatusMessage = "Success";
                IsUnlocked = response.IsUnlocked;
                UnlockExpiresAtUtc = response.UnlockExpiresAtUtc;
                UnlockIssuedToDisplayName = response.UnlockIssuedToDisplayName;
            }
            else
            {
                StatusMessage = $"Rejected: {response.ErrorMessage}";
            }
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            StatusMessage = $"Disconnected: {ex.Message}";
        }
    }

    private static (string SubjectId, string DisplayName) ResolveCurrentIdentity()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        string sid = identity.User?.Value ?? throw new InvalidOperationException("Current Windows identity has no security identifier.");
        return (sid, identity.Name);
    }
}
