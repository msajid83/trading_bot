using System.Security.Cryptography;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Domain.Tests.Security;

public sealed class TrustedSignerRegistryTests
{
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static (ECDsa Key, byte[] PublicKeyBytes) NewKeyPair()
    {
        ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return (key, key.ExportSubjectPublicKeyInfo());
    }

    // ---- Normal ----

    [Fact]
    public void GetActiveSigners_EmptyRegistry_IsEmpty()
    {
        var sut = new TrustedSignerRegistry();

        sut.GetActiveSigners().Should().BeEmpty("an empty registry trusts nothing — fail closed by default");
    }

    [Fact]
    public void AddSigner_ThenGetActiveSigners_IncludesIt()
    {
        var sut = new TrustedSignerRegistry();
        (_, byte[] publicKeyBytes) = NewKeyPair();

        sut.AddSigner("signer-1", publicKeyBytes, "Release signer", At);

        sut.GetActiveSigners().Should().ContainSingle(s => s.SignerId == "signer-1");
        sut.History.Should().ContainSingle(e => e.EventType == TrustedSignerEventType.Added);
    }

    [Fact]
    public void VerifySignature_SignedByAnActiveTrustedSigner_ReturnsTrue()
    {
        var sut = new TrustedSignerRegistry();
        (ECDsa key, byte[] publicKeyBytes) = NewKeyPair();
        using (key)
        {
            sut.AddSigner("signer-1", publicKeyBytes, "Release signer", At);
            byte[] content = "signable content"u8.ToArray();
            byte[] signature = key.SignData(content, HashAlgorithmName.SHA256);

            sut.VerifySignature(content, signature).Should().BeTrue();
        }
    }

    // ---- Boundary/failure ----

    [Fact]
    public void VerifySignature_NoActiveSigners_ReturnsFalse()
    {
        var sut = new TrustedSignerRegistry();
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        byte[] content = "signable content"u8.ToArray();
        byte[] signature = key.SignData(content, HashAlgorithmName.SHA256);

        sut.VerifySignature(content, signature).Should().BeFalse();
    }

    [Fact]
    public void VerifySignature_SignedByAnUntrustedKey_ReturnsFalse()
    {
        var sut = new TrustedSignerRegistry();
        (_, byte[] publicKeyBytes) = NewKeyPair();
        sut.AddSigner("signer-1", publicKeyBytes, "Release signer", At);

        using ECDsa untrustedKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        byte[] content = "signable content"u8.ToArray();
        byte[] signature = untrustedKey.SignData(content, HashAlgorithmName.SHA256);

        sut.VerifySignature(content, signature).Should().BeFalse();
    }

    [Fact]
    public void AddSigner_DuplicateSignerId_Throws()
    {
        var sut = new TrustedSignerRegistry();
        (_, byte[] publicKeyBytes) = NewKeyPair();
        sut.AddSigner("signer-1", publicKeyBytes, "Release signer", At);

        Action act = () => sut.AddSigner("signer-1", NewKeyPair().PublicKeyBytes, "Another label", At);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void RevokeSigner_UnknownSignerId_Throws()
    {
        var sut = new TrustedSignerRegistry();

        Action act = () => sut.RevokeSigner("unknown", "compromised", At);

        act.Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void RevokeSigner_AlreadyRevoked_Throws()
    {
        var sut = new TrustedSignerRegistry();
        (_, byte[] publicKeyBytes) = NewKeyPair();
        sut.AddSigner("signer-1", publicKeyBytes, "Release signer", At);
        sut.RevokeSigner("signer-1", "compromised", At);

        Action act = () => sut.RevokeSigner("signer-1", "compromised again", At);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void VerifySignature_AfterRevocation_NoLongerVerifies()
    {
        var sut = new TrustedSignerRegistry();
        (ECDsa key, byte[] publicKeyBytes) = NewKeyPair();
        using (key)
        {
            sut.AddSigner("signer-1", publicKeyBytes, "Release signer", At);
            byte[] content = "signable content"u8.ToArray();
            byte[] signature = key.SignData(content, HashAlgorithmName.SHA256);

            sut.RevokeSigner("signer-1", "compromised", At);

            sut.VerifySignature(content, signature).Should().BeFalse("revocation is absolute — a revoked signer's key must never verify again");
            sut.GetActiveSigners().Should().BeEmpty();
        }
    }

    // ---- Rotation: add new signer + revoke old, both audited ----

    [Fact]
    public void Rotation_AddNewSignerAndRevokeOld_HistoryRecordsBothAsSeparateEvents()
    {
        var sut = new TrustedSignerRegistry();
        (_, byte[] oldKeyBytes) = NewKeyPair();
        (_, byte[] newKeyBytes) = NewKeyPair();
        sut.AddSigner("old-signer", oldKeyBytes, "2025 release key", At);

        sut.AddSigner("new-signer", newKeyBytes, "2026 release key", At);
        sut.RevokeSigner("old-signer", "Annual rotation.", At);

        sut.History.Should().HaveCount(3);
        sut.GetActiveSigners().Should().ContainSingle(s => s.SignerId == "new-signer");
    }

    // ---- Concurrency ----

    [Fact]
    public void AddSigner_ManyParallelDistinctIds_AllSucceed()
    {
        var sut = new TrustedSignerRegistry();

        Parallel.For(0, 20, i =>
        {
            (_, byte[] publicKeyBytes) = NewKeyPair();
            sut.AddSigner($"signer-{i}", publicKeyBytes, $"Signer {i}", At);
        });

        sut.GetActiveSigners().Should().HaveCount(20);
    }

    // ---- Failure: null arguments ----

    [Fact]
    public void VerifySignature_NullContent_Throws()
    {
        var sut = new TrustedSignerRegistry();

        Action act = () => sut.VerifySignature(null!, [1, 2, 3]);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void VerifySignature_NullSignature_Throws()
    {
        var sut = new TrustedSignerRegistry();

        Action act = () => sut.VerifySignature([1, 2, 3], null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
