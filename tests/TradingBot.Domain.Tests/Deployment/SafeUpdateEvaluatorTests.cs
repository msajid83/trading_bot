using TradingBot.Domain.Deployment;

namespace TradingBot.Domain.Tests.Deployment;

public sealed class SafeUpdateEvaluatorTests
{
    private static readonly WindowsSupportValidationResult Supported = new(true, "Supported.");
    private static readonly WindowsSupportValidationResult NotSupported = new(false, "Windows version is too old.");
    private static readonly Version V1 = new(1, 0, 0, 0);
    private static readonly Version V2 = new(2, 0, 0, 0);

    // ---- Normal ----

    [Fact]
    public void Evaluate_AllConditionsSatisfied_Proceeds()
    {
        SafeUpdateDecision decision = SafeUpdateEvaluator.Evaluate(
            packageSignatureVerified: true, databaseBackupSucceeded: true, windowsSupport: Supported,
            currentVersion: V1, candidateVersion: V2, allowDowngrade: false);

        decision.Proceed.Should().BeTrue();
        decision.Reasons.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_SignatureNotVerified_DoesNotProceed()
    {
        SafeUpdateDecision decision = SafeUpdateEvaluator.Evaluate(
            packageSignatureVerified: false, databaseBackupSucceeded: true, windowsSupport: Supported,
            currentVersion: V1, candidateVersion: V2, allowDowngrade: false);

        decision.Proceed.Should().BeFalse();
        decision.Reasons.Should().ContainSingle(r => r.Contains("signature"));
    }

    [Fact]
    public void Evaluate_BackupFailed_DoesNotProceed()
    {
        SafeUpdateDecision decision = SafeUpdateEvaluator.Evaluate(
            packageSignatureVerified: true, databaseBackupSucceeded: false, windowsSupport: Supported,
            currentVersion: V1, candidateVersion: V2, allowDowngrade: false);

        decision.Proceed.Should().BeFalse();
        decision.Reasons.Should().ContainSingle(r => r.Contains("backup"));
    }

    [Fact]
    public void Evaluate_WindowsNotSupported_DoesNotProceed()
    {
        SafeUpdateDecision decision = SafeUpdateEvaluator.Evaluate(
            packageSignatureVerified: true, databaseBackupSucceeded: true, windowsSupport: NotSupported,
            currentVersion: V1, candidateVersion: V2, allowDowngrade: false);

        decision.Proceed.Should().BeFalse();
        decision.Reasons.Should().Contain(NotSupported.Explanation);
    }

    [Fact]
    public void Evaluate_DowngradeNotAllowed_DoesNotProceed()
    {
        SafeUpdateDecision decision = SafeUpdateEvaluator.Evaluate(
            packageSignatureVerified: true, databaseBackupSucceeded: true, windowsSupport: Supported,
            currentVersion: V2, candidateVersion: V1, allowDowngrade: false);

        decision.Proceed.Should().BeFalse();
        decision.Reasons.Should().ContainSingle(r => r.Contains("older than the current version"));
    }

    // ---- Boundary ----

    [Fact]
    public void Evaluate_DowngradeExplicitlyAllowed_Proceeds()
    {
        SafeUpdateDecision decision = SafeUpdateEvaluator.Evaluate(
            packageSignatureVerified: true, databaseBackupSucceeded: true, windowsSupport: Supported,
            currentVersion: V2, candidateVersion: V1, allowDowngrade: true);

        decision.Proceed.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_SameVersion_ProceedsWithoutDowngradeFlag()
    {
        SafeUpdateDecision decision = SafeUpdateEvaluator.Evaluate(
            packageSignatureVerified: true, databaseBackupSucceeded: true, windowsSupport: Supported,
            currentVersion: V1, candidateVersion: V1, allowDowngrade: false);

        decision.Proceed.Should().BeTrue("a re-install of the same version is not a downgrade");
    }

    [Fact]
    public void Evaluate_AllConditionsFail_ReportsEveryFailure()
    {
        SafeUpdateDecision decision = SafeUpdateEvaluator.Evaluate(
            packageSignatureVerified: false, databaseBackupSucceeded: false, windowsSupport: NotSupported,
            currentVersion: V2, candidateVersion: V1, allowDowngrade: false);

        decision.Proceed.Should().BeFalse();
        decision.Reasons.Should().HaveCount(4);
    }

    // ---- Failure ----

    [Fact]
    public void Evaluate_NullWindowsSupport_Throws()
    {
        Action act = () => SafeUpdateEvaluator.Evaluate(true, true, null!, V1, V2, false);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Evaluate_NullCurrentVersion_Throws()
    {
        Action act = () => SafeUpdateEvaluator.Evaluate(true, true, Supported, null!, V2, false);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Evaluate_NullCandidateVersion_Throws()
    {
        Action act = () => SafeUpdateEvaluator.Evaluate(true, true, Supported, V1, null!, false);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Concurrency ----

    [Fact]
    public void Evaluate_ManyParallelCalls_AllProduceEquivalentResults()
    {
        var results = new SafeUpdateDecision[20];

        Parallel.For(0, 20, i => results[i] = SafeUpdateEvaluator.Evaluate(true, true, Supported, V1, V2, false));

        results.Should().AllSatisfy(r => r.Should().BeEquivalentTo(results[0]));
    }
}
