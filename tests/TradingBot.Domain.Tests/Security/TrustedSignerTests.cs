using System.Security.Cryptography;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Domain.Tests.Security;

public sealed class TrustedSignerTests
{
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static byte[] NewPublicKeyBytes()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return key.ExportSubjectPublicKeyInfo();
    }

    // ---- Normal ----

    [Fact]
    public void Create_WithValidKey_IsActive()
    {
        TrustedSigner signer = TrustedSigner.Create("signer-1", NewPublicKeyBytes(), "Release signer", At);

        signer.IsActive.Should().BeTrue();
        signer.RevokedAtUtc.Should().BeNull();
    }

    [Fact]
    public void Revoke_MarksInactiveWithoutMutatingTheOriginal()
    {
        TrustedSigner signer = TrustedSigner.Create("signer-1", NewPublicKeyBytes(), "Release signer", At);

        TrustedSigner revoked = signer.Revoke(At);

        signer.IsActive.Should().BeTrue("Revoke must return a new instance, not mutate in place");
        revoked.IsActive.Should().BeFalse();
        revoked.RevokedAtUtc.Should().Be(At);
    }

    // ---- Boundary/failure ----

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankSignerId_Throws(string signerId)
    {
        Action act = () => TrustedSigner.Create(signerId, NewPublicKeyBytes(), "Release signer", At);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithEmptyPublicKeyBytes_Throws()
    {
        Action act = () => TrustedSigner.Create("signer-1", [], "Release signer", At);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithGarbagePublicKeyBytes_Throws()
    {
        Action act = () => TrustedSigner.Create("signer-1", [1, 2, 3, 4, 5], "Release signer", At);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithNullPublicKeyBytes_Throws()
    {
        Action act = () => TrustedSigner.Create("signer-1", null!, "Release signer", At);

        act.Should().Throw<ArgumentNullException>();
    }
}
