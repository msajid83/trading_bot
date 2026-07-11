using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Configuration;

/// <summary>
/// A complete, immutable, validated set of trading policy settings — the strongly typed
/// settings this stage exists to introduce. Every instance is guaranteed, by construction, to
/// respect <see cref="SafetyCeilings"/> and the live-trading/futures cross-field safety rules;
/// there is no way to hold a <see cref="TradingPolicy"/> instance that violates them.
/// </summary>
public sealed record TradingPolicy
{
    private TradingPolicy(
        OperatingMode operatingMode,
        bool liveTradingEnabled,
        bool futuresEnabled,
        Percentage riskPerTradePercent,
        Percentage maxDailyLossPercent,
        int maxOpenPositions,
        decimal maxOrderNotional,
        IReadOnlyList<Symbol> allowedSymbols)
    {
        OperatingMode = operatingMode;
        LiveTradingEnabled = liveTradingEnabled;
        FuturesEnabled = futuresEnabled;
        RiskPerTradePercent = riskPerTradePercent;
        MaxDailyLossPercent = maxDailyLossPercent;
        MaxOpenPositions = maxOpenPositions;
        MaxOrderNotional = maxOrderNotional;
        AllowedSymbols = allowedSymbols;
    }

    public OperatingMode OperatingMode { get; }

    /// <summary>Whether the system may submit real orders to the exchange. Only reachable
    /// <see langword="true"/> when <see cref="OperatingMode"/> is one of the live modes — see
    /// <see cref="Validate"/>.</summary>
    public bool LiveTradingEnabled { get; }

    /// <summary>Always <see langword="false"/> in this build; see
    /// <see cref="SafetyCeilings.FuturesTradingPermitted"/>.</summary>
    public bool FuturesEnabled { get; }

    public Percentage RiskPerTradePercent { get; }

    public Percentage MaxDailyLossPercent { get; }

    public int MaxOpenPositions { get; }

    public decimal MaxOrderNotional { get; }

    /// <summary>Symbols eligible for trading. Empty is the safe default — no symbols allowed
    /// means nothing can be traded, which fails closed rather than open.</summary>
    public IReadOnlyList<Symbol> AllowedSymbols { get; }

    /// <summary>
    /// Validates the given candidate field values against <paramref name="ceilings"/> and the
    /// cross-field safety rules, returning every violation found (never just the first).
    /// Exposed separately from <see cref="Create"/> so the Application-layer policy engine can
    /// check "would this be valid" without needing a try/catch for control flow.
    /// </summary>
    public static IReadOnlyList<string> Validate(
        SafetyCeilings ceilings,
        OperatingMode operatingMode,
        bool liveTradingEnabled,
        bool futuresEnabled,
        Percentage riskPerTradePercent,
        Percentage maxDailyLossPercent,
        int maxOpenPositions,
        decimal maxOrderNotional)
    {
        Guard.AgainstNull(ceilings, nameof(ceilings));
        var violations = new List<string>();

        if (riskPerTradePercent.Value > ceilings.MaxRiskPerTradePercent.Value)
        {
            violations.Add(
                $"RiskPerTradePercent {riskPerTradePercent} exceeds the ceiling of {ceilings.MaxRiskPerTradePercent}.");
        }

        if (maxDailyLossPercent.Value > ceilings.MaxDailyLossPercent.Value)
        {
            violations.Add(
                $"MaxDailyLossPercent {maxDailyLossPercent} exceeds the ceiling of {ceilings.MaxDailyLossPercent}.");
        }

        if (maxOpenPositions <= 0)
        {
            violations.Add("MaxOpenPositions must be positive.");
        }
        else if (maxOpenPositions > ceilings.MaxOpenPositions)
        {
            violations.Add($"MaxOpenPositions {maxOpenPositions} exceeds the ceiling of {ceilings.MaxOpenPositions}.");
        }

        if (maxOrderNotional <= 0m)
        {
            violations.Add("MaxOrderNotional must be positive.");
        }
        else if (maxOrderNotional > ceilings.MaxOrderNotional)
        {
            violations.Add($"MaxOrderNotional {maxOrderNotional} exceeds the ceiling of {ceilings.MaxOrderNotional}.");
        }

        if (futuresEnabled != ceilings.FuturesTradingPermitted)
        {
            violations.Add("FuturesEnabled must match the ceiling's FuturesTradingPermitted value (currently false).");
        }

        // LiveShadow deliberately excluded: shadow mode tracks what the bot *would* do against
        // real market data without submitting real orders, so it must never carry live trading
        // authority — only LiveManual and LiveAutonomous actually place real orders.
        bool isRealOrderMode = operatingMode is OperatingMode.LiveManual or OperatingMode.LiveAutonomous;

        if (liveTradingEnabled && !isRealOrderMode)
        {
            violations.Add(
                $"LiveTradingEnabled cannot be true while OperatingMode is {operatingMode}; " +
                "it requires LiveManual or LiveAutonomous.");
        }

        return violations;
    }

    /// <summary>
    /// Builds a validated <see cref="TradingPolicy"/>, throwing <see cref="PolicyValidationException"/>
    /// with every violation found if any field or cross-field rule fails. There is no
    /// clamp-and-continue path here by design — the Application-layer policy engine is
    /// responsible for clamping a raw candidate to the ceilings *before* calling this factory;
    /// reaching this method with an invalid value indicates a defect in that engine, and this
    /// factory must fail loudly rather than mask it.
    /// </summary>
    public static TradingPolicy Create(
        SafetyCeilings ceilings,
        OperatingMode operatingMode,
        bool liveTradingEnabled,
        bool futuresEnabled,
        Percentage riskPerTradePercent,
        Percentage maxDailyLossPercent,
        int maxOpenPositions,
        decimal maxOrderNotional,
        IReadOnlyList<Symbol> allowedSymbols)
    {
        Guard.AgainstNull(allowedSymbols, nameof(allowedSymbols));

        IReadOnlyList<string> violations = Validate(
            ceilings,
            operatingMode,
            liveTradingEnabled,
            futuresEnabled,
            riskPerTradePercent,
            maxDailyLossPercent,
            maxOpenPositions,
            maxOrderNotional);

        if (violations.Count > 0)
        {
            throw new PolicyValidationException(violations);
        }

        return new TradingPolicy(
            operatingMode,
            liveTradingEnabled,
            futuresEnabled,
            riskPerTradePercent,
            maxDailyLossPercent,
            maxOpenPositions,
            maxOrderNotional,
            [.. allowedSymbols.Distinct()]);
    }

    /// <summary>
    /// The safest possible policy: a non-live simulation mode, live trading and futures both
    /// off, minimal risk limits, and no symbols allowed. This is the floor every profile layer
    /// starts from — see <c>TradingBot.Application.Configuration.PolicyEngine</c>.
    /// </summary>
    public static TradingPolicy ConservativeDefault(SafetyCeilings ceilings) => Create(
        ceilings,
        OperatingMode.Simulation,
        liveTradingEnabled: false,
        futuresEnabled: false,
        riskPerTradePercent: Percentage.FromPercent(1m),
        maxDailyLossPercent: Percentage.FromPercent(2m),
        maxOpenPositions: 1,
        maxOrderNotional: 1_000m,
        allowedSymbols: []);
}
