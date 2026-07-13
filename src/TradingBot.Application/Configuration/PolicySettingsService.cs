using TradingBot.Domain.Configuration;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Configuration;

/// <summary>
/// Read/write facade over <see cref="Configuration.PolicyEngine"/> for the settings-editor UI:
/// query the current <see cref="EffectivePolicy"/> and change history, submit an operator
/// override, or roll back to a previous version. <see cref="PolicyEngine"/> itself never throws
/// for an out-of-range numeric override — every field is clamped to
/// <c>Domain.Configuration.SafetyCeilings</c> and reported via
/// <see cref="EffectiveSettingSource.ClampedForSafety"/> — but constructing the Domain value
/// objects an override is made of (<c>Percentage</c>, <c>Symbol</c>) from raw operator input can
/// fail (e.g. a percentage outside [0, 1], a malformed symbol), and a nonexistent rollback target
/// version always fails. Both are caught here and reported as a
/// <see cref="PolicyChangeResult.Failure"/> rather than propagating — the same
/// "expected, actionable input error, not a crash" handling <c>Sizing.PositionSizingEngine</c>
/// and <c>Risk.PreTradeRiskEngine</c> already apply to rejected trades.
/// </summary>
public sealed class PolicySettingsService(PolicyEngine policyEngine)
{
    public EffectivePolicy GetCurrent() => policyEngine.Current;

    public IReadOnlyList<ConfigurationChangeRecord> GetHistory() => policyEngine.History;

    public PolicyChangeResult ApplyOverride(PolicyOverrideRequest request, string changedBy, string reason, Instant occurredAtUtc)
    {
        Guard.AgainstNull(request, nameof(request));

        try
        {
            var overrideValue = new PolicyOverride
            {
                LiveTradingEnabled = request.LiveTradingEnabled,
                FuturesEnabled = request.FuturesEnabled,
                RiskPerTradePercent = request.RiskPerTradePercent is { } risk ? Percentage.FromPercent(risk) : null,
                MaxDailyLossPercent = request.MaxDailyLossPercent is { } dailyLoss ? Percentage.FromPercent(dailyLoss) : null,
                MaxOpenPositions = request.MaxOpenPositions,
                MaxOrderNotional = request.MaxOrderNotional,
                AllowedSymbols = request.AllowedSymbols?.Select(Symbol.Create).ToList(),
            };

            EffectivePolicy effective = policyEngine.ApplyUserOverride(overrideValue, changedBy, reason, occurredAtUtc);
            return PolicyChangeResult.Success(effective);
        }
        catch (ArgumentException ex)
        {
            return PolicyChangeResult.Failure(ex.Message);
        }
    }

    public PolicyChangeResult Rollback(int targetVersion, string changedBy, string reason, Instant occurredAtUtc)
    {
        try
        {
            ConfigurationVersion version = ConfigurationVersion.FromValue(targetVersion);
            EffectivePolicy effective = policyEngine.Rollback(version, changedBy, reason, occurredAtUtc);
            return PolicyChangeResult.Success(effective);
        }
        catch (ArgumentException ex)
        {
            return PolicyChangeResult.Failure(ex.Message);
        }
    }
}
