using System.Text.Json;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.SupplyChain;
using TradingBot.Infrastructure.SupplyChain;

namespace TradingBot.Infrastructure.Tests.SupplyChain;

public sealed class SoftwareBillOfMaterialsWriterTests
{
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static SoftwareBillOfMaterials SampleSbom() => SoftwareBillOfMaterials.Create(
        "TradingBot", new Version(1, 0), At, [new PackageComponent("Alpha.Package", "1.2.3")]);

    // ---- Normal ----

    [Fact]
    public async Task WriteAsync_ValidSbom_WritesReadableJson()
    {
        string path = Path.Combine(Path.GetTempPath(), $"TradingBotTests_{Guid.NewGuid():N}.json");

        try
        {
            await SoftwareBillOfMaterialsWriter.WriteAsync(SampleSbom(), path, CancellationToken.None);

            string json = await File.ReadAllTextAsync(path);
            using JsonDocument document = JsonDocument.Parse(json);
            document.RootElement.GetProperty("ApplicationName").GetString().Should().Be("TradingBot");
            document.RootElement.GetProperty("Components").GetArrayLength().Should().Be(1);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ---- Boundary: creates missing output directory ----

    [Fact]
    public async Task WriteAsync_OutputDirectoryDoesNotExist_CreatesIt()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"TradingBotTests_{Guid.NewGuid():N}");
        string path = Path.Combine(directory, "sbom.json");

        try
        {
            await SoftwareBillOfMaterialsWriter.WriteAsync(SampleSbom(), path, CancellationToken.None);

            File.Exists(path).Should().BeTrue();
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    // ---- Failure ----

    [Fact]
    public async Task WriteAsync_NullSbom_Throws()
    {
        Func<Task> act = () => SoftwareBillOfMaterialsWriter.WriteAsync(null!, "irrelevant.json", CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task WriteAsync_BlankPath_Throws()
    {
        Func<Task> act = () => SoftwareBillOfMaterialsWriter.WriteAsync(SampleSbom(), "   ", CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    // ---- Recovery: overwrites an existing file ----

    [Fact]
    public async Task WriteAsync_CalledTwice_OverwritesThePreviousFile()
    {
        string path = Path.Combine(Path.GetTempPath(), $"TradingBotTests_{Guid.NewGuid():N}.json");

        try
        {
            await SoftwareBillOfMaterialsWriter.WriteAsync(SampleSbom(), path, CancellationToken.None);
            SoftwareBillOfMaterials updated = SoftwareBillOfMaterials.Create(
                "TradingBot", new Version(2, 0), At, [new PackageComponent("Alpha.Package", "1.2.3"), new PackageComponent("Beta.Package", "9.9.9")]);

            await SoftwareBillOfMaterialsWriter.WriteAsync(updated, path, CancellationToken.None);

            string json = await File.ReadAllTextAsync(path);
            using JsonDocument document = JsonDocument.Parse(json);
            document.RootElement.GetProperty("Components").GetArrayLength().Should().Be(2);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
