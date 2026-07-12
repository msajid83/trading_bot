using TradingBot.Domain.Strategies;

namespace TradingBot.Domain.Tests.Strategies;

public sealed class StrategyManifestTests
{
    [Fact]
    public void CreateUnsigned_ValidValues_PopulatesFields()
    {
        StrategyManifest manifest = StrategyManifestFixture.Unsigned();

        manifest.Name.Should().Be("MeanReversionRsi");
        manifest.IsSigned.Should().BeFalse();
        manifest.Signature.Should().BeEmpty();
    }

    [Fact]
    public void WithSignature_SetsSignatureAndIsSignedTrue()
    {
        StrategyManifest manifest = StrategyManifestFixture.Unsigned().WithSignature([1, 2, 3]);

        manifest.IsSigned.Should().BeTrue();
        manifest.Signature.Should().Equal(1, 2, 3);
    }

    [Fact]
    public void WithSignature_EmptyArray_Throws()
    {
        Action act = () => StrategyManifestFixture.Unsigned().WithSignature([]);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void GetSignableContent_IsDeterministicForIdenticalManifests()
    {
        byte[] first = StrategyManifestFixture.Unsigned().GetSignableContent();
        byte[] second = StrategyManifestFixture.Unsigned().GetSignableContent();

        first.Should().Equal(second);
    }

    [Fact]
    public void GetSignableContent_DiffersWhenNameChanges()
    {
        byte[] first = StrategyManifestFixture.Unsigned("StrategyA").GetSignableContent();
        byte[] second = StrategyManifestFixture.Unsigned("StrategyB").GetSignableContent();

        first.Should().NotEqual(second);
    }

    [Fact]
    public void CreateUnsigned_WithBlankName_Throws()
    {
        Action act = () => StrategyManifest.CreateUnsigned(
            " ", new Version(1, 0), "Author", "Description", [], StrategyCompatibility.Create(new Version(1, 0)));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CreateUnsigned_WithNullVersion_Throws()
    {
        Action act = () => StrategyManifest.CreateUnsigned(
            "Name", null!, "Author", "Description", [], StrategyCompatibility.Create(new Version(1, 0)));

        act.Should().Throw<ArgumentNullException>();
    }
}
