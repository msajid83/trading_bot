using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.SupplyChain;

/// <summary>
/// A minimal, self-authored software bill of materials — deliberately not a full CycloneDX/SPDX
/// implementation (this codebase has no need for either spec's full surface, and hand-rolling one
/// avoids adding a third-party SBOM-generation package for a document this simple), but shaped
/// closely enough to CycloneDX's component list that the output is easy for a human or another
/// tool to cross-reference. <see cref="Components"/> is exactly <c>Directory.Packages.props</c>'s
/// own centrally-pinned package list, read by
/// <c>Infrastructure.SupplyChain.PackagePropsReader</c>.
/// </summary>
public sealed class SoftwareBillOfMaterials
{
    private SoftwareBillOfMaterials(
        string applicationName, Version applicationVersion, Instant generatedAtUtc, IReadOnlyList<PackageComponent> components)
    {
        ApplicationName = applicationName;
        ApplicationVersion = applicationVersion;
        GeneratedAtUtc = generatedAtUtc;
        Components = components;
    }

    public string ApplicationName { get; }

    public Version ApplicationVersion { get; }

    public Instant GeneratedAtUtc { get; }

    /// <summary>Ordered deterministically by name, so two runs against the same
    /// <c>Directory.Packages.props</c> produce byte-identical output regardless of the source
    /// file's own element order or the reader's enumeration order.</summary>
    public IReadOnlyList<PackageComponent> Components { get; }

    public static SoftwareBillOfMaterials Create(
        string applicationName, Version applicationVersion, Instant generatedAtUtc, IReadOnlyList<PackageComponent> components)
    {
        Guard.AgainstNullOrWhiteSpace(applicationName, nameof(applicationName));
        Guard.AgainstNull(applicationVersion, nameof(applicationVersion));
        Guard.AgainstNull(components, nameof(components));

        List<PackageComponent> ordered = [.. components.OrderBy(c => c.Name, StringComparer.Ordinal)];
        return new SoftwareBillOfMaterials(applicationName, applicationVersion, generatedAtUtc, ordered);
    }
}
