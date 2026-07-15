using TradingBot.Domain.Deployment;
using TradingBot.Domain.Security;
using TradingBot.Domain.Updates;

namespace TradingBot.Application.Deployment;

/// <summary>
/// Fetches the evidence <see cref="SafeUpdateEvaluator.Evaluate"/> needs (package signature
/// verification via <see cref="UpdatePackageVerifier"/>, a fresh pre-update database backup via
/// <see cref="IDatabaseBackupPort"/>, and the current Windows version's support status) and
/// combines them into one decision — the same "orchestrate the pure Domain evaluator, never
/// re-implement its logic" pattern <c>LiveGating.RolloutReadinessService</c> already established.
/// No production code calls this yet — the installer's own custom action, or a future dedicated
/// update-checker/downloader stage, is the intended caller; this exists as the checkpoint that
/// caller must go through before ever applying an update in place.
/// </summary>
public sealed class SafeUpdateOrchestrator(
    IDatabaseBackupPort backupPort, TrustedSignerRegistry trustedSigners, SupportedWindowsPolicy windowsPolicy, Version currentVersion)
{
    public async Task<SafeUpdateDecision> EvaluateAsync(
        UpdatePackageManifest manifest,
        string actualPackageSha256,
        Version candidateVersion,
        WindowsVersionInfo actualWindowsVersion,
        bool allowDowngrade,
        CancellationToken cancellationToken)
    {
        bool packageVerified = UpdatePackageVerifier.Verify(manifest, trustedSigners, actualPackageSha256);
        bool backupSucceeded = await backupPort.BackupAsync(cancellationToken).ConfigureAwait(false);
        WindowsSupportValidationResult windowsSupport = WindowsSupportValidator.Validate(actualWindowsVersion, windowsPolicy);

        return SafeUpdateEvaluator.Evaluate(packageVerified, backupSucceeded, windowsSupport, currentVersion, candidateVersion, allowDowngrade);
    }
}
