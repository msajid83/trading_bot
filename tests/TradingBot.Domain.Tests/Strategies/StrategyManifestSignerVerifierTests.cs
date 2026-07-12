using System.Security.Cryptography;
using TradingBot.Domain.Strategies;

namespace TradingBot.Domain.Tests.Strategies;

public sealed class StrategyManifestSignerVerifierTests
{
    private static ECDsa NewKey() => ECDsa.Create(ECCurve.NamedCurves.nistP256);

    [Fact]
    public void Sign_ThenVerify_WithMatchingKey_ReturnsTrue()
    {
        using ECDsa key = NewKey();
        StrategyManifest signed = StrategyManifestSigner.Sign(StrategyManifestFixture.Unsigned(), key);

        StrategyManifestVerifier.Verify(signed, key).Should().BeTrue();
    }

    [Fact]
    public void Verify_WithWrongKey_ReturnsFalse()
    {
        using ECDsa signingKey = NewKey();
        using ECDsa otherKey = NewKey();
        StrategyManifest signed = StrategyManifestSigner.Sign(StrategyManifestFixture.Unsigned(), signingKey);

        StrategyManifestVerifier.Verify(signed, otherKey).Should().BeFalse();
    }

    [Fact]
    public void Verify_UnsignedManifest_ReturnsFalse()
    {
        using ECDsa key = NewKey();

        StrategyManifestVerifier.Verify(StrategyManifestFixture.Unsigned(), key).Should().BeFalse();
    }

    [Fact]
    public void Verify_TamperedManifestAfterSigning_ReturnsFalse()
    {
        using ECDsa key = NewKey();
        StrategyManifest signed = StrategyManifestSigner.Sign(StrategyManifestFixture.Unsigned("Original"), key);

        // A different manifest's content wearing the original signature - must not verify.
        StrategyManifest tampered = StrategyManifestFixture.Unsigned("Tampered").WithSignature(signed.Signature);

        StrategyManifestVerifier.Verify(tampered, key).Should().BeFalse();
    }

    [Fact]
    public void Sign_WithNullManifest_Throws()
    {
        using ECDsa key = NewKey();

        Action act = () => StrategyManifestSigner.Sign(null!, key);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Verify_WithNullManifest_Throws()
    {
        using ECDsa key = NewKey();

        Action act = () => StrategyManifestVerifier.Verify(null!, key);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Verify_WithNullPublicKey_Throws()
    {
        Action act = () => StrategyManifestVerifier.Verify(StrategyManifestFixture.Unsigned(), null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
