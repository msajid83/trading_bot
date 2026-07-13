using System.IO;
using System.Security.Principal;
using System.Windows.Input;
using TradingBot.Contracts.Ipc;
using TradingBot.Desktop.Mvvm;

namespace TradingBot.Desktop.ViewModels;

/// <summary>
/// Backs the Trade Control tab: pause/resume, a latched emergency stop (no re-authentication —
/// a safety action must never be made harder to invoke, mirroring
/// <c>Domain.Security.Permission.EmergencyStop</c>'s own doc comment), the pending-approval
/// queue for <c>OperatingMode.LiveManual</c>, and the owner re-authentication challenge/verify
/// flow <c>Permission.ApproveTradeIntent</c> requires. Every request carries the current Windows
/// identity (SID + account name) as the acting subject — the same identity
/// <c>Infrastructure.Security.WindowsIdentityProvider</c> resolves server-side for other
/// authorization decisions, read here directly since the Desktop process already runs as that
/// same interactive user.
/// </summary>
public sealed class TradeControlViewModel : ObservableObject
{
    private readonly ITradeControlIpcClient _client;
    private readonly string _subjectId;
    private readonly string _subjectDisplayName;

    private string _statusMessage = "Not fetched yet";
    private string? _botState;
    private IReadOnlyList<PendingApprovalDto> _pendingApprovals = [];
    private string _pauseReasonInput = string.Empty;
    private string _emergencyStopReasonInput = string.Empty;
    private string _tradeIntentIdInput = string.Empty;
    private string _rejectReasonInput = string.Empty;
    private Guid? _pendingChallengeId;
    private string _reauthSecretInput = string.Empty;
    private string _reauthStatus = "No challenge requested";

    public TradeControlViewModel(ITradeControlIpcClient client)
        : this(client, ResolveCurrentIdentity())
    {
    }

    internal TradeControlViewModel(ITradeControlIpcClient client, (string SubjectId, string DisplayName) identity)
    {
        _client = client;
        _subjectId = identity.SubjectId;
        _subjectDisplayName = identity.DisplayName;

        RefreshCommand = new RelayCommand(RefreshAsync);
        PauseCommand = new RelayCommand(PauseAsync);
        ResumeCommand = new RelayCommand(ResumeAsync);
        EmergencyStopCommand = new RelayCommand(EmergencyStopAsync);
        ApproveCommand = new RelayCommand(ApproveAsync);
        RejectCommand = new RelayCommand(RejectAsync);
        RequestReauthChallengeCommand = new RelayCommand(RequestReauthChallengeAsync);
        VerifyReauthChallengeCommand = new RelayCommand(VerifyReauthChallengeAsync);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string? BotState
    {
        get => _botState;
        private set => SetProperty(ref _botState, value);
    }

    public IReadOnlyList<PendingApprovalDto> PendingApprovals
    {
        get => _pendingApprovals;
        private set => SetProperty(ref _pendingApprovals, value);
    }

    public string PauseReasonInput
    {
        get => _pauseReasonInput;
        set => SetProperty(ref _pauseReasonInput, value);
    }

    public string EmergencyStopReasonInput
    {
        get => _emergencyStopReasonInput;
        set => SetProperty(ref _emergencyStopReasonInput, value);
    }

    /// <summary>Shared input for both Approve and Reject — an operator copies the id from the
    /// pending-approvals grid.</summary>
    public string TradeIntentIdInput
    {
        get => _tradeIntentIdInput;
        set => SetProperty(ref _tradeIntentIdInput, value);
    }

    public string RejectReasonInput
    {
        get => _rejectReasonInput;
        set => SetProperty(ref _rejectReasonInput, value);
    }

    public string ReauthSecretInput
    {
        get => _reauthSecretInput;
        set => SetProperty(ref _reauthSecretInput, value);
    }

    public string ReauthStatus
    {
        get => _reauthStatus;
        private set => SetProperty(ref _reauthStatus, value);
    }

    public ICommand RefreshCommand { get; }

    public ICommand PauseCommand { get; }

    public ICommand ResumeCommand { get; }

    public ICommand EmergencyStopCommand { get; }

    public ICommand ApproveCommand { get; }

    public ICommand RejectCommand { get; }

    public ICommand RequestReauthChallengeCommand { get; }

    public ICommand VerifyReauthChallengeCommand { get; }

    public async Task RefreshAsync() =>
        await SendAsync(new TradeControlRequest { Operation = "GetPendingApprovals", SubjectId = _subjectId, SubjectDisplayName = _subjectDisplayName })
            .ConfigureAwait(true);

    public async Task PauseAsync() =>
        await SendAsync(new TradeControlRequest
        {
            Operation = "Pause", SubjectId = _subjectId, SubjectDisplayName = _subjectDisplayName, Reason = PauseReasonInput,
        }).ConfigureAwait(true);

    public async Task ResumeAsync() =>
        await SendAsync(new TradeControlRequest { Operation = "Resume", SubjectId = _subjectId, SubjectDisplayName = _subjectDisplayName })
            .ConfigureAwait(true);

    public async Task EmergencyStopAsync() =>
        await SendAsync(new TradeControlRequest
        {
            Operation = "EmergencyStop", SubjectId = _subjectId, SubjectDisplayName = _subjectDisplayName, Reason = EmergencyStopReasonInput,
        }).ConfigureAwait(true);

    public async Task ApproveAsync()
    {
        if (!Guid.TryParse(TradeIntentIdInput, out Guid tradeIntentId))
        {
            StatusMessage = "Invalid input: trade intent id must be a GUID.";
            return;
        }

        await SendAsync(new TradeControlRequest
        {
            Operation = "ApproveTradeIntent", SubjectId = _subjectId, SubjectDisplayName = _subjectDisplayName, TradeIntentId = tradeIntentId,
        }).ConfigureAwait(true);
    }

    public async Task RejectAsync()
    {
        if (!Guid.TryParse(TradeIntentIdInput, out Guid tradeIntentId))
        {
            StatusMessage = "Invalid input: trade intent id must be a GUID.";
            return;
        }

        await SendAsync(new TradeControlRequest
        {
            Operation = "RejectTradeIntent", SubjectId = _subjectId, SubjectDisplayName = _subjectDisplayName, TradeIntentId = tradeIntentId,
            Reason = RejectReasonInput,
        }).ConfigureAwait(true);
    }

    public async Task RequestReauthChallengeAsync()
    {
        try
        {
            TradeControlResponse response = await _client.SendAsync(
                new TradeControlRequest
                {
                    Operation = "RequestReauthChallenge", SubjectId = _subjectId, SubjectDisplayName = _subjectDisplayName,
                    // Contracts (and therefore Desktop) must stay free of any Domain dependency,
                    // so this mirrors Domain.Security.Permission.ApproveTradeIntent's name as a
                    // plain string rather than referencing the enum directly.
                    ForPermission = "ApproveTradeIntent",
                },
                TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(true);

            if (response.Success)
            {
                _pendingChallengeId = response.ChallengeId;
                ReauthStatus = $"Challenge {response.ChallengeId} issued — supply your Windows password to verify.";
            }
            else
            {
                ReauthStatus = $"Rejected: {response.ErrorMessage}";
            }
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            ReauthStatus = $"Disconnected: {ex.Message}";
        }
    }

    public async Task VerifyReauthChallengeAsync()
    {
        if (_pendingChallengeId is not { } challengeId)
        {
            ReauthStatus = "Request a challenge first.";
            return;
        }

        try
        {
            TradeControlResponse response = await _client.SendAsync(
                new TradeControlRequest
                {
                    Operation = "VerifyReauthChallenge", SubjectId = _subjectId, SubjectDisplayName = _subjectDisplayName,
                    ChallengeId = challengeId, SuppliedSecret = ReauthSecretInput,
                },
                TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(true);

            ReauthSecretInput = string.Empty;

            ReauthStatus = response.Success
                ? response.ChallengeVerified == true ? "Verified — you may now approve trade intents." : "Incorrect credential."
                : $"Rejected: {response.ErrorMessage}";
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            ReauthStatus = $"Disconnected: {ex.Message}";
        }
    }

    private async Task SendAsync(TradeControlRequest request)
    {
        try
        {
            TradeControlResponse response = await _client.SendAsync(request, TimeSpan.FromSeconds(5), CancellationToken.None).ConfigureAwait(true);

            if (response.Success)
            {
                StatusMessage = "Success";
                BotState = response.BotState ?? BotState;

                if (response.PendingApprovals is { } approvals)
                {
                    PendingApprovals = approvals;
                }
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
