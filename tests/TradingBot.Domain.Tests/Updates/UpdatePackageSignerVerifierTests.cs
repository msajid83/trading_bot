using System.Security.Cryptography;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;
using TradingBot.Domain.Updates;

namespace TradingBot.Domain.Tests.Updates;

public sealed class UpdatePackageSignerVerifierTests
{
    private static readonly string PackageSha256 = Convert.ToHexStringLower(SHA256.HashData("package-bytes"u8));
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static UpdatePackageManifest UnsignedManifest() =>
        UpdatePackageManifest.CreateUnsigned(new Version(2, 1, 0), "Bug fixes.", PackageSha256);

    private static TrustedSignerRegistry RegistryWithSigner(ECDsa key)
    {
        var registry = new TrustedSignerRegistry();
        registry.AddSigner("release-signer", key.ExportSubjectPublicKeyInfo(), "Release signer", At);
        return registry;
    }

    // ---- Normal ----

    [Fact]
    public void Verify_ValidSignatureFromTrustedSignerAndMatchingHash_ReturnsTrue()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        UpdatePackageManifest signed = UpdatePackageSigner.Sign(UnsignedManifest(), key);
        TrustedSignerRegistry registry = RegistryWithSigner(key);

        bool result = UpdatePackageVerifier.Verify(signed, registry, PackageSha256);

        result.Should().BeTrue();
    }

    // ---- Boundary/failure ----

    [Fact]
    public void Verify_UnsignedManifest_ReturnsFalse()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        TrustedSignerRegistry registry = RegistryWithSigner(key);

        bool result = UpdatePackageVerifier.Verify(UnsignedManifest(), registry, PackageSha256);

        result.Should().BeFalse();
    }

    [Fact]
    public void Verify_SignedByUntrustedKey_ReturnsFalse()
    {
        using ECDsa signingKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using ECDsa unrelatedKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        UpdatePackageManifest signed = UpdatePackageSigner.Sign(UnsignedManifest(), signingKey);
        TrustedSignerRegistry registry = RegistryWithSigner(unrelatedKey);

        bool result = UpdatePackageVerifier.Verify(signed, registry, PackageSha256);

        result.Should().BeFalse();
    }

    [Fact]
    public void Verify_ActualPackageHashDoesNotMatchManifest_ReturnsFalse()
    {
        // A validly-signed manifest whose declared hash doesn't match the bytes actually
        // downloaded must be rejected — a correct signature over the wrong hash is exactly as
        // dangerous as no signature, since it would let an attacker substitute package bytes.
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        UpdatePackageManifest signed = UpdatePackageSigner.Sign(UnsignedManifest(), key);
        TrustedSignerRegistry registry = RegistryWithSigner(key);
        string differentHash = new('a', 64);

        bool result = UpdatePackageVerifier.Verify(signed, registry, differentHash);

        result.Should().BeFalse();
    }

    [Fact]
    public void Verify_TamperedManifestContent_ReturnsFalse()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        UpdatePackageManifest signed = UpdatePackageSigner.Sign(UnsignedManifest(), key);
        TrustedSignerRegistry registry = RegistryWithSigner(key);

        // Take the original signature but attach it to a manifest describing a different version
        // — an adversarial "does a stolen signature transfer to different content" check.
        UpdatePackageManifest tampered = UpdatePackageManifest
            .CreateUnsigned(new Version(9, 9, 9), "Bug fixes.", PackageSha256)
            .WithSignature(signed.Signature);

        bool result = UpdatePackageVerifier.Verify(tampered, registry, PackageSha256);

        result.Should().BeFalse();
    }

    [Fact]
    public void Verify_AfterSignerRevoked_ReturnsFalse()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        UpdatePackageManifest signed = UpdatePackageSigner.Sign(UnsignedManifest(), key);
        TrustedSignerRegistry registry = RegistryWithSigner(key);
        registry.RevokeSigner("release-signer", "compromised", At);

        bool result = UpdatePackageVerifier.Verify(signed, registry, PackageSha256);

        result.Should().BeFalse();
    }

    // ---- Failure: null arguments ----

    [Fact]
    public void Verify_NullManifest_Throws()
    {
        var registry = new TrustedSignerRegistry();

        Action act = () => UpdatePackageVerifier.Verify(null!, registry, PackageSha256);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Verify_NullRegistry_Throws()
    {
        Action act = () => UpdatePackageVerifier.Verify(UnsignedManifest(), null!, PackageSha256);

        act.Should().Throw<ArgumentNullException>();
    }
}
