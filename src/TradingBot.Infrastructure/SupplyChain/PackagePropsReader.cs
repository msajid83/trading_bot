using System.Xml.Linq;
using TradingBot.Domain.SupplyChain;

namespace TradingBot.Infrastructure.SupplyChain;

/// <summary>Reads <c>Directory.Packages.props</c> — the Central Package Management file ADR 0002
/// designated as this solution's single "pinned dependencies" source of truth — into the
/// <see cref="PackageComponent"/> list <see cref="SoftwareBillOfMaterials"/> needs. Pure XML
/// parsing, no MSBuild evaluation: every <c>&lt;PackageVersion&gt;</c> element's
/// <c>Include</c>/<c>Version</c> attributes are read literally, which is exactly what CPM
/// guarantees is already fully resolved (no property expressions left to evaluate).</summary>
public static class PackagePropsReader
{
    public static IReadOnlyList<PackageComponent> Read(string directoryPackagesPropsPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPackagesPropsPath))
        {
            throw new ArgumentException("Path must not be null or whitespace.", nameof(directoryPackagesPropsPath));
        }

        if (!File.Exists(directoryPackagesPropsPath))
        {
            throw new FileNotFoundException("Directory.Packages.props was not found.", directoryPackagesPropsPath);
        }

        XDocument document = XDocument.Load(directoryPackagesPropsPath);

        return [.. document.Descendants("PackageVersion").Select(ToComponent)];
    }

    private static PackageComponent ToComponent(XElement element)
    {
        string name = element.Attribute("Include")?.Value
            ?? throw new InvalidDataException("A <PackageVersion> element is missing its Include attribute.");
        string version = element.Attribute("Version")?.Value
            ?? throw new InvalidDataException($"<PackageVersion Include=\"{name}\"> is missing its Version attribute.");

        return new PackageComponent(name, version);
    }
}
