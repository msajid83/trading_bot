using System.Security.Cryptography;
using TradingBot.Application.Deployment;
using TradingBot.Domain.Deployment;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;
using TradingBot.Domain.Updates;

namespace TradingBot.Application.Tests.Deployment;

public sealed class SafeUpdateOrchestratorTests
{
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private static readonly string PackageSha256 = Convert.ToHexStringLower(SHA256.HashData("package-bytes"u8));
    private static readonly Version CurrentVersion = new(1, 0, 0, 0);
    private static readonly WindowsVersionInfo SupportedWindows = WindowsVersionInfo.Create(10, 0, 22631);

    private static UpdatePackageManifest SignedManifest(ECDsa key, Version version) =>
        UpdatePackageSigner.Sign(UpdatePackageManifest.CreateUnsigned(version, "Release notes.", PackageSha256), key);

    private static TrustedSignerRegistry RegistryWithSigner(ECDsa key)
    {
        var registry = new TrustedSignerRegistry();
        registry.AddSigner("release-signer", key.ExportSubjectPublicKeyInfo(), "Release signer", At);
        return registry;
    }

    // ---- Normal ----

    [Fact]
    public async Task EvaluateAsync_ValidSignatureAndBackupAndSupportedWindows_Proceeds()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        TrustedSignerRegistry registry = RegistryWithSigner(key);
        var backupPort = new FakeDatabaseBackupPort { ResultToReturn = true };
        var sut = new SafeUpdateOrchestrator(backupPort, registry, SupportedWindowsPolicy.Default, CurrentVersion);
        UpdatePackageManifest manifest = SignedManifest(key, new Version(2, 0, 0, 0));

        SafeUpdateDecision decision = await sut.EvaluateAsync(
            manifest, PackageSha256, new Version(2, 0, 0, 0), SupportedWindows, allowDowngrade: false, CancellationToken.None);

        decision.Proceed.Should().BeTrue();
        backupPort.CallCount.Should().Be(1);
    }

    // ---- Failure ----

    [Fact]
    public async Task EvaluateAsync_UnsignedManifest_DoesNotProceed()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        TrustedSignerRegistry registry = RegistryWithSigner(key);
        var backupPort = new FakeDatabaseBackupPort { ResultToReturn = true };
        var sut = new SafeUpdateOrchestrator(backupPort, registry, SupportedWindowsPolicy.Default, CurrentVersion);
        UpdatePackageManifest unsigned = UpdatePackageManifest.CreateUnsigned(new Version(2, 0, 0, 0), "Notes.", PackageSha256);

        SafeUpdateDecision decision = await sut.EvaluateAsync(
            unsigned, PackageSha256, new Version(2, 0, 0, 0), SupportedWindows, allowDowngrade: false, CancellationToken.None);

        decision.Proceed.Should().BeFalse();
    }

    [Fact]
    public async Task EvaluateAsync_UntrustedSigner_DoesNotProceed()
    {
        using ECDsa signerKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using ECDsa untrustedKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var registry = new TrustedSignerRegistry(); // signerKey never added
        var backupPort = new FakeDatabaseBackupPort { ResultToReturn = true };
        var sut = new SafeUpdateOrchestrator(backupPort, registry, SupportedWindowsPolicy.Default, CurrentVersion);
        UpdatePackageManifest manifest = SignedManifest(untrustedKey, new Version(2, 0, 0, 0));

        SafeUpdateDecision decision = await sut.EvaluateAsync(
            manifest, PackageSha256, new Version(2, 0, 0, 0), SupportedWindows, allowDowngrade: false, CancellationToken.None);

        decision.Proceed.Should().BeFalse();
    }

    [Fact]
    public async Task EvaluateAsync_BackupFails_DoesNotProceed()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        TrustedSignerRegistry registry = RegistryWithSigner(key);
        var backupPort = new FakeDatabaseBackupPort { ResultToReturn = false };
        var sut = new SafeUpdateOrchestrator(backupPort, registry, SupportedWindowsPolicy.Default, CurrentVersion);
        UpdatePackageManifest manifest = SignedManifest(key, new Version(2, 0, 0, 0));

        SafeUpdateDecision decision = await sut.EvaluateAsync(
            manifest, PackageSha256, new Version(2, 0, 0, 0), SupportedWindows, allowDowngrade: false, CancellationToken.None);

        decision.Proceed.Should().BeFalse();
        decision.Reasons.Should().ContainSingle(r => r.Contains("backup"));
    }

    [Fact]
    public async Task EvaluateAsync_UnsupportedWindowsVersion_DoesNotProceed()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        TrustedSignerRegistry registry = RegistryWithSigner(key);
        var backupPort = new FakeDatabaseBackupPort { ResultToReturn = true };
        var sut = new SafeUpdateOrchestrator(backupPort, registry, SupportedWindowsPolicy.Default, CurrentVersion);
        UpdatePackageManifest manifest = SignedManifest(key, new Version(2, 0, 0, 0));
        WindowsVersionInfo unsupportedWindows = WindowsVersionInfo.Create(6, 1, 7601);

        SafeUpdateDecision decision = await sut.EvaluateAsync(
            manifest, PackageSha256, new Version(2, 0, 0, 0), unsupportedWindows, allowDowngrade: false, CancellationToken.None);

        decision.Proceed.Should().BeFalse();
    }

    [Fact]
    public async Task EvaluateAsync_MismatchedPackageHash_DoesNotProceed()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        TrustedSignerRegistry registry = RegistryWithSigner(key);
        var backupPort = new FakeDatabaseBackupPort { ResultToReturn = true };
        var sut = new SafeUpdateOrchestrator(backupPort, registry, SupportedWindowsPolicy.Default, CurrentVersion);
        UpdatePackageManifest manifest = SignedManifest(key, new Version(2, 0, 0, 0));
        string wrongHash = Convert.ToHexStringLower(SHA256.HashData("different-bytes"u8));

        SafeUpdateDecision decision = await sut.EvaluateAsync(
            manifest, wrongHash, new Version(2, 0, 0, 0), SupportedWindows, allowDowngrade: false, CancellationToken.None);

        decision.Proceed.Should().BeFalse();
    }
}
