namespace TradingBot.Domain.Deployment;

/// <summary>
/// The stage 40 objective's "safe update workflow" and "rollback" made concrete: an update may
/// proceed only when every one of four independent conditions holds — the update package's
/// signature verified against <c>Security.TrustedSignerRegistry</c>, a pre-update database backup
/// succeeded (so a failed or bad update can be rolled back), the current machine's Windows version
/// still meets <see cref="SupportedWindowsPolicy"/>, and the candidate version is not a downgrade
/// unless the caller explicitly allows one. Pure and side-effect-free — the actual signature check,
/// backup, and OS-version read all happen in <c>Application.Deployment.SafeUpdateOrchestrator</c>;
/// this only combines their already-computed results, mirroring
/// <c>LiveGating.RolloutReadinessService</c>'s "orchestrate the pure Domain evaluator, never
/// re-implement its logic" pattern.
/// </summary>
public static class SafeUpdateEvaluator
{
    public static SafeUpdateDecision Evaluate(
        bool packageSignatureVerified,
        bool databaseBackupSucceeded,
        WindowsSupportValidationResult windowsSupport,
        Version currentVersion,
        Version candidateVersion,
        bool allowDowngrade)
    {
        ArgumentNullException.ThrowIfNull(windowsSupport);
        ArgumentNullException.ThrowIfNull(currentVersion);
        ArgumentNullException.ThrowIfNull(candidateVersion);

        var reasons = new List<string>();

        if (!packageSignatureVerified)
        {
            reasons.Add("The update package's signature did not verify against a trusted signer, or its hash did not match the declared manifest.");
        }

        if (!databaseBackupSucceeded)
        {
            reasons.Add("The pre-update database backup did not succeed; applying an update without a verified rollback point is not safe.");
        }

        if (!windowsSupport.Supported)
        {
            reasons.Add(windowsSupport.Explanation);
        }

        if (!allowDowngrade && candidateVersion < currentVersion)
        {
            reasons.Add($"Candidate version {candidateVersion} is older than the current version {currentVersion}, and downgrade was not explicitly allowed.");
        }

        return new SafeUpdateDecision(reasons.Count == 0, reasons);
    }
}
