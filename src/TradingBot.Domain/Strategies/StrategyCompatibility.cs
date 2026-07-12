using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Strategies;

/// <summary>
/// A strategy's declared compatibility envelope: the platform version range it was built and
/// tested against, and which symbols it supports (empty means "any"). Reuses the BCL
/// <see cref="Version"/> type rather than a bespoke SemVer value object — the same convention
/// <c>Service/Program.cs</c> already uses for <c>processVersion</c> via
/// <c>typeof(Worker).Assembly.GetName().Version</c>.
/// </summary>
public sealed record StrategyCompatibility
{
    private StrategyCompatibility(Version minimumPlatformVersion, Version? maximumPlatformVersion, IReadOnlyList<Symbol> supportedSymbols)
    {
        MinimumPlatformVersion = minimumPlatformVersion;
        MaximumPlatformVersion = maximumPlatformVersion;
        SupportedSymbols = supportedSymbols;
    }

    public Version MinimumPlatformVersion { get; }

    public Version? MaximumPlatformVersion { get; }

    /// <summary>Empty means the strategy declares itself symbol-agnostic.</summary>
    public IReadOnlyList<Symbol> SupportedSymbols { get; }

    public static StrategyCompatibility Create(
        Version minimumPlatformVersion, Version? maximumPlatformVersion = null, IReadOnlyList<Symbol>? supportedSymbols = null)
    {
        Guard.AgainstNull(minimumPlatformVersion, nameof(minimumPlatformVersion));

        if (maximumPlatformVersion is not null && maximumPlatformVersion < minimumPlatformVersion)
        {
            throw new ArgumentException("maximumPlatformVersion must not be less than minimumPlatformVersion.", nameof(maximumPlatformVersion));
        }

        return new StrategyCompatibility(minimumPlatformVersion, maximumPlatformVersion, supportedSymbols ?? []);
    }

    public bool IsCompatibleWith(Version platformVersion, Symbol? symbol = null)
    {
        Guard.AgainstNull(platformVersion, nameof(platformVersion));

        if (platformVersion < MinimumPlatformVersion)
        {
            return false;
        }

        if (MaximumPlatformVersion is { } max && platformVersion > max)
        {
            return false;
        }

        if (symbol is { } requestedSymbol && SupportedSymbols.Count > 0 && !SupportedSymbols.Contains(requestedSymbol))
        {
            return false;
        }

        return true;
    }
}
