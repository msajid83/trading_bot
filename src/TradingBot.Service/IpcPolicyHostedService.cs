using System.Globalization;
using TradingBot.Application.Configuration;
using TradingBot.Application.Diagnostics;
using TradingBot.Contracts.Ipc;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Primitives;

namespace TradingBot.Service;

/// <summary>
/// Hosts the policy-settings named-pipe server for the lifetime of the Service, dispatching each
/// <see cref="PolicyRequest"/> by its <see cref="PolicyRequest.Operation"/> to
/// <see cref="PolicySettingsService"/> and mapping the Application-level result onto the wire DTO
/// — the same separation every other <c>Ipc*HostedService</c> in this project keeps.
/// </summary>
public sealed partial class IpcPolicyHostedService(
    PolicySettingsService policySettingsService,
    TimeProvider timeProvider,
    ILogger<IpcPolicyHostedService> logger,
    ICorrelationIdAccessor correlationIdAccessor)
    : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var server = new PolicyIpcServer(HandleRequestAsync, ex => LogConnectionError(logger, ex));
        return server.RunAsync(stoppingToken);
    }

    private Task<PolicyResponse> HandleRequestAsync(PolicyRequest request, CancellationToken cancellationToken)
    {
        using IDisposable scope = correlationIdAccessor.Push(CorrelationId.From(request.CorrelationId));
        LogHandlingRequest(logger, request.Operation);

        Instant now = Instant.FromUtc(timeProvider.GetUtcNow());

        PolicyResponse response = request.Operation switch
        {
            "Query" => new PolicyResponse
            {
                Success = true,
                Snapshot = MapSnapshot(policySettingsService.GetCurrent(), policySettingsService.GetHistory()),
            },
            "ApplyOverride" => MapChangeResult(policySettingsService.ApplyOverride(
                new PolicyOverrideRequest(
                    request.LiveTradingEnabled, request.FuturesEnabled, request.RiskPerTradePercent, request.MaxDailyLossPercent,
                    request.MaxOpenPositions, request.MaxOrderNotional, request.AllowedSymbols),
                request.ChangedBy, request.Reason, now)),
            "Rollback" => request.RollbackTargetVersion is { } targetVersion
                ? MapChangeResult(policySettingsService.Rollback(targetVersion, request.ChangedBy, request.Reason, now))
                : new PolicyResponse { Success = false, ErrorMessage = "RollbackTargetVersion is required for a Rollback operation." },
            _ => new PolicyResponse { Success = false, ErrorMessage = $"Unknown operation '{request.Operation}'." },
        };

        return Task.FromResult(response);
    }

    private PolicyResponse MapChangeResult(PolicyChangeResult result) => result.Succeeded
        ? new PolicyResponse { Success = true, Snapshot = MapSnapshot(result.Policy!, policySettingsService.GetHistory()) }
        : new PolicyResponse { Success = false, ErrorMessage = result.ErrorMessage };

    private static PolicySnapshotDto MapSnapshot(EffectivePolicy policy, IReadOnlyList<ConfigurationChangeRecord> history) => new()
    {
        CurrentVersion = policy.Version.Value,
        OperatingMode = policy.Policy.OperatingMode.ToString(),
        LiveTradingEnabled = MapSetting(policy.LiveTradingEnabled.Value.ToString(), policy.LiveTradingEnabled.Source),
        FuturesEnabled = MapSetting(policy.FuturesEnabled.Value.ToString(), policy.FuturesEnabled.Source),
        RiskPerTradePercent = MapSetting((policy.RiskPerTradePercent.Value * 100m).ToString(CultureInfo.InvariantCulture), policy.RiskPerTradePercent.Source),
        MaxDailyLossPercent = MapSetting((policy.MaxDailyLossPercent.Value * 100m).ToString(CultureInfo.InvariantCulture), policy.MaxDailyLossPercent.Source),
        MaxOpenPositions = MapSetting(policy.MaxOpenPositions.Value.ToString(CultureInfo.InvariantCulture), policy.MaxOpenPositions.Source),
        MaxOrderNotional = MapSetting(policy.MaxOrderNotional.Value.ToString(CultureInfo.InvariantCulture), policy.MaxOrderNotional.Source),
        AllowedSymbols = MapSetting(string.Join(",", policy.AllowedSymbols.Value.Select(s => s.Value)), policy.AllowedSymbols.Source),
        History = [.. history.Select(MapHistoryEntry)],
    };

    private static EffectiveSettingDto MapSetting(string value, EffectiveSettingSource source) => new() { Value = value, Source = source.ToString() };

    private static PolicyChangeRecordDto MapHistoryEntry(ConfigurationChangeRecord record) => new()
    {
        Version = record.Version.Value,
        ChangedBy = record.ChangedBy,
        Reason = record.Reason,
        ChangedAtUtc = record.ChangedAtUtc.Value,
        RolledBackFromVersion = record.RolledBackFromVersion?.Value,
    };

    [LoggerMessage(Level = LogLevel.Debug, Message = "Handling a policy IPC request: {Operation}.")]
    private static partial void LogHandlingRequest(ILogger logger, string operation);

    [LoggerMessage(Level = LogLevel.Warning, Message = "IPC connection error while serving a policy request.")]
    private static partial void LogConnectionError(ILogger logger, Exception exception);
}
