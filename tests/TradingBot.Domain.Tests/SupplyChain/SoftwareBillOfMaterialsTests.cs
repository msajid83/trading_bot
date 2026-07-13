using TradingBot.Domain.Primitives;
using TradingBot.Domain.SupplyChain;

namespace TradingBot.Domain.Tests.SupplyChain;

public sealed class SoftwareBillOfMaterialsTests
{
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    // ---- Normal ----

    [Fact]
    public void Create_WithComponents_SortsThemDeterministicallyByName()
    {
        List<PackageComponent> components =
        [
            new PackageComponent("Zebra.Package", "1.0.0"),
            new PackageComponent("Alpha.Package", "2.0.0"),
            new PackageComponent("Mango.Package", "3.0.0"),
        ];

        SoftwareBillOfMaterials sbom = SoftwareBillOfMaterials.Create("TradingBot", new Version(1, 0), At, components);

        sbom.Components.Select(c => c.Name).Should().Equal("Alpha.Package", "Mango.Package", "Zebra.Package");
    }

    // ---- Boundary ----

    [Fact]
    public void Create_NoComponents_ProducesAnEmptyList()
    {
        SoftwareBillOfMaterials sbom = SoftwareBillOfMaterials.Create("TradingBot", new Version(1, 0), At, []);

        sbom.Components.Should().BeEmpty();
    }

    // ---- Failure ----

    [Fact]
    public void Create_BlankApplicationName_Throws()
    {
        Action act = () => SoftwareBillOfMaterials.Create("", new Version(1, 0), At, []);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_NullVersion_Throws()
    {
        Action act = () => SoftwareBillOfMaterials.Create("TradingBot", null!, At, []);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Create_NullComponents_Throws()
    {
        Action act = () => SoftwareBillOfMaterials.Create("TradingBot", new Version(1, 0), At, null!);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Recovery: reproducible output across repeated calls with re-ordered input ----

    [Fact]
    public void Create_SameComponentsDifferentInputOrder_ProducesIdenticalOrderedOutput()
    {
        List<PackageComponent> orderA = [new PackageComponent("B", "1.0"), new PackageComponent("A", "1.0")];
        List<PackageComponent> orderB = [new PackageComponent("A", "1.0"), new PackageComponent("B", "1.0")];

        SoftwareBillOfMaterials sbomA = SoftwareBillOfMaterials.Create("TradingBot", new Version(1, 0), At, orderA);
        SoftwareBillOfMaterials sbomB = SoftwareBillOfMaterials.Create("TradingBot", new Version(1, 0), At, orderB);

        sbomA.Components.Should().Equal(sbomB.Components);
    }
}
