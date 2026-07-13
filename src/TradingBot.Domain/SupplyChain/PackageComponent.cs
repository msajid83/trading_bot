namespace TradingBot.Domain.SupplyChain;

/// <summary>One pinned NuGet package, as declared in <c>Directory.Packages.props</c> (ADR 0002's
/// Central Package Management source of truth).</summary>
public sealed record PackageComponent(string Name, string Version);
