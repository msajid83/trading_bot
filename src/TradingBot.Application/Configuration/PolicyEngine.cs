using System.Threading;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Configuration;

/// <summary>
/// Resolves the three-layer profile chain (conservative base default → mode profile → operator
/// override) into an <see cref="EffectivePolicy"/>, clamping any layer that would breach
/// <see cref="SafetyCeilings"/> or a cross-field safety rule, and maintains the versioned,
/// append-only change history that backs rollback. One instance represents one running
/// service's current configuration; history is in-memory only in this stage — durable,
/// tamper-evident persistence is stage 06 (same limitation as
/// <c>TradingBot.Domain.Primitives.StateMachineEntity{TState}.History</c> from stage 02).
/// </summary>
public sealed class PolicyEngine
{
    private readonly Lock _lock = new();
    private readonly SafetyCeilings _ceilings;
    private readonly List<ConfigurationChangeRecord> _history = [];

    private OperatingMode _operatingMode;
    private PolicyOverride _userOverride = PolicyOverride.Empty;
    private ConfigurationVersion _currentVersion;

    public PolicyEngine(SafetyCeilings ceilings, OperatingMode initialMode, Instant createdAtUtc)
    {
        _ceilings = ceilings;
        _operatingMode = initialMode;
        _currentVersion = ConfigurationVersion.Initial;

        EffectivePolicy initial = Resolve(initialMode, PolicyOverride.Empty);
        _history.Add(ConfigurationChangeRecord.Create(
            _currentVersion,
            initial.Policy,
            "system:startup-defaults",
            "Initial startup configuration.",
            createdAtUtc));
    }

    public EffectivePolicy Current
    {
        get
        {
            lock (_lock)
            {
                return Resolve(_operatingMode, _userOverride, _currentVersion);
            }
        }
    }

    public IReadOnlyList<ConfigurationChangeRecord> History
    {
        get
        {
            lock (_lock)
            {
                return _history.ToArray();
            }
        }
    }

    /// <summary>Applies a new operator override layer, producing a new version.</summary>
    public EffectivePolicy ApplyUserOverride(PolicyOverride userOverride, string changedBy, string reason, Instant occurredAtUtc)
    {
        Guard.AgainstNull(userOverride, nameof(userOverride));

        lock (_lock)
        {
            _userOverride = userOverride;
            _currentVersion = _currentVersion.Next();
            EffectivePolicy effective = Resolve(_operatingMode, _userOverride, _currentVersion);
            _history.Add(ConfigurationChangeRecord.Create(_currentVersion, effective.Policy, changedBy, reason, occurredAtUtc));
            return effective;
        }
    }

    /// <summary>Switches the active operating mode, re-resolving against the same operator
    /// override layer.</summary>
    public EffectivePolicy ChangeOperatingMode(OperatingMode newMode, string changedBy, string reason, Instant occurredAtUtc)
    {
        lock (_lock)
        {
            _operatingMode = newMode;
            _currentVersion = _currentVersion.Next();
            EffectivePolicy effective = Resolve(_operatingMode, _userOverride, _currentVersion);
            _history.Add(ConfigurationChangeRecord.Create(_currentVersion, effective.Policy, changedBy, reason, occurredAtUtc));
            return effective;
        }
    }

    /// <summary>
    /// Restores a previously applied policy snapshot as a new version. History is never
    /// truncated or rewritten — rolling back to v2 from v5 appends v6 (a
    /// <see cref="ConfigurationChangeRecord.RolledBackFromVersion"/>-tagged record whose policy
    /// matches v2), so the audit trail always reads as a straight, forward-only timeline.
    /// </summary>
    public EffectivePolicy Rollback(ConfigurationVersion targetVersion, string changedBy, string reason, Instant occurredAtUtc)
    {
        lock (_lock)
        {
            ConfigurationChangeRecord? target = _history.FirstOrDefault(r => r.Version == targetVersion);

            if (target is null)
            {
                throw new ArgumentException($"No configuration version {targetVersion} exists in history.", nameof(targetVersion));
            }

            TradingPolicy targetPolicy = target.Policy;

            // Pin every field so the rolled-back state is exact and self-contained, rather than
            // re-deriving it from whatever the mode profile happens to be now.
            _userOverride = new PolicyOverride
            {
                LiveTradingEnabled = targetPolicy.LiveTradingEnabled,
                FuturesEnabled = targetPolicy.FuturesEnabled,
                RiskPerTradePercent = targetPolicy.RiskPerTradePercent,
                MaxDailyLossPercent = targetPolicy.MaxDailyLossPercent,
                MaxOpenPositions = targetPolicy.MaxOpenPositions,
                MaxOrderNotional = targetPolicy.MaxOrderNotional,
                AllowedSymbols = targetPolicy.AllowedSymbols,
            };
            _operatingMode = targetPolicy.OperatingMode;
            _currentVersion = _currentVersion.Next();

            EffectivePolicy effective = Resolve(_operatingMode, _userOverride, _currentVersion);
            _history.Add(ConfigurationChangeRecord.CreateRollback(
                _currentVersion, targetVersion, effective.Policy, changedBy, reason, occurredAtUtc));
            return effective;
        }
    }

    private EffectivePolicy Resolve(OperatingMode mode, PolicyOverride userOverride) =>
        Resolve(mode, userOverride, ConfigurationVersion.Initial);

    private EffectivePolicy Resolve(OperatingMode mode, PolicyOverride userOverride, ConfigurationVersion version)
    {
        TradingPolicy baseline = TradingPolicy.ConservativeDefault(_ceilings);
        PolicyOverride modeProfile = ModeProfiles.For(mode, _ceilings);

        (bool Value, EffectiveSettingSource Source) live = MergeStruct(
            baseline.LiveTradingEnabled, modeProfile.LiveTradingEnabled, userOverride.LiveTradingEnabled);
        (bool Value, EffectiveSettingSource Source) futures = MergeStruct(
            baseline.FuturesEnabled, modeProfile.FuturesEnabled, userOverride.FuturesEnabled);
        (Percentage Value, EffectiveSettingSource Source) risk = MergeStruct(
            baseline.RiskPerTradePercent, modeProfile.RiskPerTradePercent, userOverride.RiskPerTradePercent);
        (Percentage Value, EffectiveSettingSource Source) dailyLoss = MergeStruct(
            baseline.MaxDailyLossPercent, modeProfile.MaxDailyLossPercent, userOverride.MaxDailyLossPercent);
        (int Value, EffectiveSettingSource Source) openPositions = MergeStruct(
            baseline.MaxOpenPositions, modeProfile.MaxOpenPositions, userOverride.MaxOpenPositions);
        (decimal Value, EffectiveSettingSource Source) orderNotional = MergeStruct(
            baseline.MaxOrderNotional, modeProfile.MaxOrderNotional, userOverride.MaxOrderNotional);
        (IReadOnlyList<Symbol> Value, EffectiveSettingSource Source) symbols = MergeClass(
            baseline.AllowedSymbols, modeProfile.AllowedSymbols, userOverride.AllowedSymbols);

        // Cross-field rule: live trading is only permitted in a real-order-placing mode.
        bool isRealOrderMode = mode is OperatingMode.LiveManual or OperatingMode.LiveAutonomous;
        if (live.Value && !isRealOrderMode)
        {
            live = (false, EffectiveSettingSource.ClampedForSafety);
        }

        if (futures.Value != _ceilings.FuturesTradingPermitted)
        {
            futures = (_ceilings.FuturesTradingPermitted, EffectiveSettingSource.ClampedForSafety);
        }

        if (risk.Value.Value > _ceilings.MaxRiskPerTradePercent.Value)
        {
            risk = (_ceilings.MaxRiskPerTradePercent, EffectiveSettingSource.ClampedForSafety);
        }

        if (dailyLoss.Value.Value > _ceilings.MaxDailyLossPercent.Value)
        {
            dailyLoss = (_ceilings.MaxDailyLossPercent, EffectiveSettingSource.ClampedForSafety);
        }

        if (openPositions.Value <= 0)
        {
            openPositions = (1, EffectiveSettingSource.ClampedForSafety);
        }
        else if (openPositions.Value > _ceilings.MaxOpenPositions)
        {
            openPositions = (_ceilings.MaxOpenPositions, EffectiveSettingSource.ClampedForSafety);
        }

        if (orderNotional.Value <= 0m)
        {
            orderNotional = (1_000m, EffectiveSettingSource.ClampedForSafety);
        }
        else if (orderNotional.Value > _ceilings.MaxOrderNotional)
        {
            orderNotional = (_ceilings.MaxOrderNotional, EffectiveSettingSource.ClampedForSafety);
        }

        TradingPolicy policy = TradingPolicy.Create(
            _ceilings,
            mode,
            live.Value,
            futures.Value,
            risk.Value,
            dailyLoss.Value,
            openPositions.Value,
            orderNotional.Value,
            symbols.Value);

        return new EffectivePolicy(
            policy,
            version,
            new EffectiveSetting<bool>(live.Value, live.Source),
            new EffectiveSetting<bool>(futures.Value, futures.Source),
            new EffectiveSetting<decimal>(risk.Value.Value, risk.Source),
            new EffectiveSetting<decimal>(dailyLoss.Value.Value, dailyLoss.Source),
            new EffectiveSetting<int>(openPositions.Value, openPositions.Source),
            new EffectiveSetting<decimal>(orderNotional.Value, orderNotional.Source),
            new EffectiveSetting<IReadOnlyList<Symbol>>(symbols.Value, symbols.Source));
    }

    private static (T Value, EffectiveSettingSource Source) MergeStruct<T>(T baseValue, T? modeValue, T? userValue)
        where T : struct
    {
        if (userValue is { } user)
        {
            return (user, EffectiveSettingSource.UserOverride);
        }

        if (modeValue is { } mode)
        {
            return (mode, EffectiveSettingSource.ModeProfile);
        }

        return (baseValue, EffectiveSettingSource.BaseDefault);
    }

    private static (T Value, EffectiveSettingSource Source) MergeClass<T>(T baseValue, T? modeValue, T? userValue)
        where T : class
    {
        if (userValue is not null)
        {
            return (userValue, EffectiveSettingSource.UserOverride);
        }

        if (modeValue is not null)
        {
            return (modeValue, EffectiveSettingSource.ModeProfile);
        }

        return (baseValue, EffectiveSettingSource.BaseDefault);
    }
}
