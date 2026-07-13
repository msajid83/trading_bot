using System.Security.Cryptography;
using TradingBot.Domain.Updates;

namespace TradingBot.Domain.Tests.Updates;

public sealed class UpdatePackageManifestTests
{
    private static readonly string ValidSha256 = Convert.ToHexStringLower(SHA256.HashData("package-bytes"u8));

    // ---- Normal ----

    [Fact]
    public void CreateUnsigned_WithValidInputs_IsNotSigned()
    {
        UpdatePackageManifest manifest = UpdatePackageManifest.CreateUnsigned(new Version(1, 2, 3), "Release notes.", ValidSha256);

        manifest.IsSigned.Should().BeFalse();
        manifest.PackageSha256.Should().Be(ValidSha256);
    }

    [Fact]
    public void CreateUnsigned_UppercaseHash_IsNormalizedToLowercase()
    {
        UpdatePackageManifest manifest = UpdatePackageManifest.CreateUnsigned(new Version(1, 0), "Notes.", ValidSha256.ToUpperInvariant());

        manifest.PackageSha256.Should().Be(ValidSha256);
    }

    [Fact]
    public void WithSignature_ProducesASignedManifest()
    {
        UpdatePackageManifest unsigned = UpdatePackageManifest.CreateUnsigned(new Version(1, 0), "Notes.", ValidSha256);

        UpdatePackageManifest signed = unsigned.WithSignature([1, 2, 3]);

        signed.IsSigned.Should().BeTrue();
        unsigned.IsSigned.Should().BeFalse("WithSignature must return a new instance, not mutate in place");
    }

    // ---- Boundary/failure ----

    [Fact]
    public void CreateUnsigned_BlankHash_Throws()
    {
        Action act = () => UpdatePackageManifest.CreateUnsigned(new Version(1, 0), "Notes.", "");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CreateUnsigned_TooShortHash_Throws()
    {
        Action act = () => UpdatePackageManifest.CreateUnsigned(new Version(1, 0), "Notes.", "too-short");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CreateUnsigned_RightLengthButNonHexHash_Throws()
    {
        string nonHexHash = new('g', 64);

        Action act = () => UpdatePackageManifest.CreateUnsigned(new Version(1, 0), "Notes.", nonHexHash);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CreateUnsigned_NullVersion_Throws()
    {
        Action act = () => UpdatePackageManifest.CreateUnsigned(null!, "Notes.", ValidSha256);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void WithSignature_Empty_Throws()
    {
        UpdatePackageManifest unsigned = UpdatePackageManifest.CreateUnsigned(new Version(1, 0), "Notes.", ValidSha256);

        Action act = () => unsigned.WithSignature([]);

        act.Should().Throw<ArgumentException>();
    }

    // ---- Recovery: signable content changes when any field changes ----

    [Fact]
    public void GetSignableContent_DifferentReleaseNotes_ProducesDifferentBytes()
    {
        UpdatePackageManifest first = UpdatePackageManifest.CreateUnsigned(new Version(1, 0), "Notes A.", ValidSha256);
        UpdatePackageManifest second = UpdatePackageManifest.CreateUnsigned(new Version(1, 0), "Notes B.", ValidSha256);

        first.GetSignableContent().Should().NotEqual(second.GetSignableContent());
    }
}
