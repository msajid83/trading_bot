using System.Globalization;
using System.IO;
using System.Windows.Input;
using TradingBot.Contracts.Ipc;
using TradingBot.Desktop.Mvvm;

namespace TradingBot.Desktop.ViewModels;

/// <summary>
/// Backs the settings editor: shows the current effective policy with each field's source
/// (docs_governance/07_UI_UX_Standards.md's "show effective setting source" requirement), the
/// full change history, and lets an operator submit an override or roll back to a previous
/// version. Client-side parsing failures (malformed numeric input) are caught before a request is
/// even sent; server-side validation failures (e.g. a malformed symbol, a nonexistent rollback
/// target) come back as <see cref="PolicyResponse.ErrorMessage"/> and are surfaced the same way —
/// an operator never sees a raw exception.
/// </summary>
public sealed class SettingsViewModel : ObservableObject
{
    private readonly IPolicyIpcClient _policyIpcClient;

    private string _statusMessage = "Not fetched yet";
    private PolicySnapshotDto? _snapshot;

    private string _liveTradingEnabledInput = string.Empty;
    private string _futuresEnabledInput = string.Empty;
    private string _riskPerTradePercentInput = string.Empty;
    private string _maxDailyLossPercentInput = string.Empty;
    private string _maxOpenPositionsInput = string.Empty;
    private string _maxOrderNotionalInput = string.Empty;
    private string _allowedSymbolsInput = string.Empty;
    private string _reasonInput = string.Empty;
    private string _rollbackTargetVersionInput = string.Empty;

    public SettingsViewModel(IPolicyIpcClient policyIpcClient)
    {
        _policyIpcClient = policyIpcClient;
        RefreshCommand = new RelayCommand(RefreshAsync);
        ApplyOverrideCommand = new RelayCommand(ApplyOverrideAsync);
        RollbackCommand = new RelayCommand(RollbackAsync);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public PolicySnapshotDto? Snapshot
    {
        get => _snapshot;
        private set => SetProperty(ref _snapshot, value);
    }

    public IReadOnlyList<PolicyChangeRecordDto> History => Snapshot?.History ?? [];

    // ---- Override form input (blank means "no opinion for this field") ----

    public string LiveTradingEnabledInput
    {
        get => _liveTradingEnabledInput;
        set => SetProperty(ref _liveTradingEnabledInput, value);
    }

    public string FuturesEnabledInput
    {
        get => _futuresEnabledInput;
        set => SetProperty(ref _futuresEnabledInput, value);
    }

    public string RiskPerTradePercentInput
    {
        get => _riskPerTradePercentInput;
        set => SetProperty(ref _riskPerTradePercentInput, value);
    }

    public string MaxDailyLossPercentInput
    {
        get => _maxDailyLossPercentInput;
        set => SetProperty(ref _maxDailyLossPercentInput, value);
    }

    public string MaxOpenPositionsInput
    {
        get => _maxOpenPositionsInput;
        set => SetProperty(ref _maxOpenPositionsInput, value);
    }

    public string MaxOrderNotionalInput
    {
        get => _maxOrderNotionalInput;
        set => SetProperty(ref _maxOrderNotionalInput, value);
    }

    /// <summary>Comma-separated, e.g. "BTCUSDT,ETHUSDT".</summary>
    public string AllowedSymbolsInput
    {
        get => _allowedSymbolsInput;
        set => SetProperty(ref _allowedSymbolsInput, value);
    }

    public string ReasonInput
    {
        get => _reasonInput;
        set => SetProperty(ref _reasonInput, value);
    }

    public string RollbackTargetVersionInput
    {
        get => _rollbackTargetVersionInput;
        set => SetProperty(ref _rollbackTargetVersionInput, value);
    }

    public ICommand RefreshCommand { get; }

    public ICommand ApplyOverrideCommand { get; }

    public ICommand RollbackCommand { get; }

    public async Task RefreshAsync() => await SendAsync(new PolicyRequest { Operation = "Query" }).ConfigureAwait(true);

    public async Task ApplyOverrideAsync()
    {
        if (!TryParseNullableBool(LiveTradingEnabledInput, out bool? liveTradingEnabled) ||
            !TryParseNullableBool(FuturesEnabledInput, out bool? futuresEnabled) ||
            !TryParseNullableDecimal(RiskPerTradePercentInput, out decimal? riskPerTradePercent) ||
            !TryParseNullableDecimal(MaxDailyLossPercentInput, out decimal? maxDailyLossPercent) ||
            !TryParseNullableInt(MaxOpenPositionsInput, out int? maxOpenPositions) ||
            !TryParseNullableDecimal(MaxOrderNotionalInput, out decimal? maxOrderNotional))
        {
            StatusMessage = "Invalid input: one or more fields could not be parsed. Leave a field blank to defer to the layer beneath it.";
            return;
        }

        IReadOnlyList<string>? allowedSymbols = string.IsNullOrWhiteSpace(AllowedSymbolsInput)
            ? null
            : [.. AllowedSymbolsInput.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

        await SendAsync(new PolicyRequest
        {
            Operation = "ApplyOverride",
            LiveTradingEnabled = liveTradingEnabled,
            FuturesEnabled = futuresEnabled,
            RiskPerTradePercent = riskPerTradePercent,
            MaxDailyLossPercent = maxDailyLossPercent,
            MaxOpenPositions = maxOpenPositions,
            MaxOrderNotional = maxOrderNotional,
            AllowedSymbols = allowedSymbols,
            Reason = ReasonInput,
        }).ConfigureAwait(true);
    }

    public async Task RollbackAsync()
    {
        if (!int.TryParse(RollbackTargetVersionInput, NumberStyles.Integer, CultureInfo.InvariantCulture, out int targetVersion))
        {
            StatusMessage = "Invalid input: rollback target version must be a whole number.";
            return;
        }

        await SendAsync(new PolicyRequest { Operation = "Rollback", RollbackTargetVersion = targetVersion, Reason = ReasonInput })
            .ConfigureAwait(true);
    }

    private async Task SendAsync(PolicyRequest request)
    {
        try
        {
            PolicyResponse response = await _policyIpcClient.SendAsync(request, TimeSpan.FromSeconds(5), CancellationToken.None)
                .ConfigureAwait(true);

            if (response.Success)
            {
                Snapshot = response.Snapshot;
                OnPropertyChanged(nameof(History));
                StatusMessage = "Success";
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

    private static bool TryParseNullableBool(string input, out bool? value)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            value = null;
            return true;
        }

        if (bool.TryParse(input, out bool parsed))
        {
            value = parsed;
            return true;
        }

        value = null;
        return false;
    }

    private static bool TryParseNullableDecimal(string input, out decimal? value)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            value = null;
            return true;
        }

        if (decimal.TryParse(input, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsed))
        {
            value = parsed;
            return true;
        }

        value = null;
        return false;
    }

    private static bool TryParseNullableInt(string input, out int? value)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            value = null;
            return true;
        }

        if (int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
        {
            value = parsed;
            return true;
        }

        value = null;
        return false;
    }
}
