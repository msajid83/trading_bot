using System.Text.Json;
using TradingBot.Domain.SupplyChain;

namespace TradingBot.Infrastructure.SupplyChain;

/// <summary>Serializes a <see cref="SoftwareBillOfMaterials"/> to a JSON file — the I/O side of
/// SBOM generation, kept separate from the pure Domain aggregate the same way
/// <c>Diagnostics.DiagnosticsBundleWriter</c> keeps file I/O separate from
/// <c>Domain.Diagnostics.DiagnosticsManifest</c>.</summary>
public static class SoftwareBillOfMaterialsWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    public static async Task WriteAsync(SoftwareBillOfMaterials sbom, string outputPath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sbom);

        if (string.IsNullOrWhiteSpace(outputPath))
        {
            throw new ArgumentException("Path must not be null or whitespace.", nameof(outputPath));
        }

        var document = new SbomDocument(
            BomFormat: "CycloneDX-lite/1.0",
            ApplicationName: sbom.ApplicationName,
            ApplicationVersion: sbom.ApplicationVersion.ToString(),
            GeneratedAtUtc: sbom.GeneratedAtUtc.Value,
            Components: [.. sbom.Components.Select(c => new SbomComponentDto(c.Name, c.Version))]);

        string? directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(document, SerializerOptions);
        await File.WriteAllTextAsync(outputPath, json, cancellationToken).ConfigureAwait(false);
    }

    private sealed record SbomDocument(
        string BomFormat, string ApplicationName, string ApplicationVersion, DateTimeOffset GeneratedAtUtc,
        IReadOnlyList<SbomComponentDto> Components);

    private sealed record SbomComponentDto(string Name, string Version);
}
