using System.Globalization;
using TradingBot.Contracts.Ipc;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;
using TradingBot.Domain.Security;

namespace TradingBot.EndToEnd.Tests;

/// <summary>
/// Drives real cross-channel operator scenarios end-to-end: a real named-pipe client talks to the
/// real <c>IpcPolicyHostedService</c>/<c>IpcTradeControlHostedService</c>, which route through the
/// real <c>PolicySettingsService</c>/<c>TradeControlService</c>/<c>AuthorizationService</c>/
/// <c>OwnerReauthenticationService</c>/<c>UserDirectory</c>, which drive the real
/// <see cref="BotStateMachine"/>/<see cref="SafetyStateMachine"/>. Nothing here re-implements
/// routing or authorization logic — every assertion observes the wire response the real Service
/// process would send back for the same request. See <see cref="EndToEndServiceFixture"/> for
/// why the suite runs sequentially (docs_governance/06_Test_Strategy.md's "integration" tier).
/// </summary>
public sealed class OperatorScenarioTests
{
    private const string OwnerSubjectId = "S-1-5-21-1-owner";
    private const string OperatorSubjectId = "S-1-5-21-1-operator";
    private const string ViewerSubjectId = "S-1-5-21-1-viewer";
    private const string UnknownSubjectId = "S-1-5-21-1-unknown";

    // ---- Normal: policy channel ----

    [Fact]
    public async Task PolicyChannel_ApplyOverrideThenQuery_ReflectsTheNewValues()
    {
        await using EndToEndServiceFixture fixture = await EndToEndServiceFixture.StartAsync();
        var client = new PolicyIpcClient(EndToEndServiceFixture.PolicyPipeName);

        PolicyResponse applied = await client.SendAsync(
            new PolicyRequest
            {
                Operation = "ApplyOverride",
                RiskPerTradePercent = 1.5m,
                MaxDailyLossPercent = 4m,
                MaxOpenPositions = 3,
                ChangedBy = "owner:e2e-test",
                Reason = "E2E scenario: tighten risk.",
            },
            TimeSpan.FromSeconds(5), CancellationToken.None);

        applied.Success.Should().BeTrue();
        decimal.Parse(applied.Snapshot!.RiskPerTradePercent.Value, CultureInfo.InvariantCulture).Should().Be(1.5m);
        applied.Snapshot.CurrentVersion.Should().Be(2);

        PolicyResponse queried = await client.SendAsync(
            new PolicyRequest { Operation = "Query" }, TimeSpan.FromSeconds(5), CancellationToken.None);

        queried.Success.Should().BeTrue();
        decimal.Parse(queried.Snapshot!.RiskPerTradePercent.Value, CultureInfo.InvariantCulture).Should().Be(1.5m);
        decimal.Parse(queried.Snapshot.MaxDailyLossPercent.Value, CultureInfo.InvariantCulture).Should().Be(4m);
        queried.Snapshot.MaxOpenPositions.Value.Should().Be("3");
        queried.Snapshot.History.Should().Contain(h => h.Reason == "E2E scenario: tighten risk.");
    }

    // ---- Boundary/failure: policy channel ----

    [Fact]
    public async Task PolicyChannel_RollbackToNonexistentVersion_FailsWithoutChangingCurrentSnapshot()
    {
        await using EndToEndServiceFixture fixture = await EndToEndServiceFixture.StartAsync();
        var client = new PolicyIpcClient(EndToEndServiceFixture.PolicyPipeName);

        PolicyResponse rollback = await client.SendAsync(
            new PolicyRequest { Operation = "Rollback", RollbackTargetVersion = 999 },
            TimeSpan.FromSeconds(5), CancellationToken.None);

        rollback.Success.Should().BeFalse();
        rollback.ErrorMessage.Should().NotBeNullOrWhiteSpace();

        PolicyResponse queried = await client.SendAsync(
            new PolicyRequest { Operation = "Query" }, TimeSpan.FromSeconds(5), CancellationToken.None);

        queried.Snapshot!.CurrentVersion.Should().Be(1);
    }

    // ---- Normal + failure: trade-control role gating ----

    [Fact]
    public async Task TradeControlChannel_UnknownSubject_IsDeniedFailClosed()
    {
        await using EndToEndServiceFixture fixture = await EndToEndServiceFixture.StartAsync();
        var client = new TradeControlIpcClient(EndToEndServiceFixture.TradeControlPipeName);

        TradeControlResponse response = await client.SendAsync(
            new TradeControlRequest { Operation = "Pause", SubjectId = UnknownSubjectId, SubjectDisplayName = "nobody" },
            TimeSpan.FromSeconds(5), CancellationToken.None);

        response.Success.Should().BeFalse();
        response.ErrorMessage.Should().Contain("not an onboarded user");
    }

    [Fact]
    public async Task TradeControlChannel_ViewerRole_IsDeniedPauseByRolePermissions()
    {
        await using EndToEndServiceFixture fixture = await EndToEndServiceFixture.StartAsync();
        fixture.UserDirectory.Assign(ViewerSubjectId, Role.Viewer, "owner:e2e-test", "Onboard viewer.", Now());
        var client = new TradeControlIpcClient(EndToEndServiceFixture.TradeControlPipeName);

        TradeControlResponse response = await client.SendAsync(
            new TradeControlRequest { Operation = "Pause", SubjectId = ViewerSubjectId, SubjectDisplayName = "viewer" },
            TimeSpan.FromSeconds(5), CancellationToken.None);

        response.Success.Should().BeFalse();
        response.ErrorMessage.Should().Contain("does not include");
    }

    [Fact]
    public async Task TradeControlChannel_OperatorRole_CanPauseThenResume()
    {
        await using EndToEndServiceFixture fixture = await EndToEndServiceFixture.StartAsync();
        fixture.UserDirectory.Assign(OperatorSubjectId, Role.Operator, "owner:e2e-test", "Onboard operator.", Now());
        var client = new TradeControlIpcClient(EndToEndServiceFixture.TradeControlPipeName);

        TradeControlResponse paused = await client.SendAsync(
            new TradeControlRequest { Operation = "Pause", SubjectId = OperatorSubjectId, SubjectDisplayName = "operator", Reason = "Lunch." },
            TimeSpan.FromSeconds(5), CancellationToken.None);
        paused.Success.Should().BeTrue();
        paused.BotState.Should().Be(nameof(BotOperationalState.Paused));

        TradeControlResponse resumed = await client.SendAsync(
            new TradeControlRequest { Operation = "Resume", SubjectId = OperatorSubjectId, SubjectDisplayName = "operator" },
            TimeSpan.FromSeconds(5), CancellationToken.None);
        resumed.Success.Should().BeTrue();
        resumed.BotState.Should().Be(nameof(BotOperationalState.Running));
    }

    // ---- Normal: owner re-authentication challenge round trip ----

    [Fact]
    public async Task TradeControlChannel_ReauthChallenge_CorrectSecretVerifiesIncorrectDoesNot()
    {
        await using EndToEndServiceFixture fixture = await EndToEndServiceFixture.StartAsync();
        fixture.UserDirectory.Assign(OwnerSubjectId, Role.Owner, "system:e2e-test", "Onboard owner.", Now());
        fixture.CredentialVerifier.SetCorrectSecret(OwnerSubjectId, "correct-horse-battery-staple");
        var client = new TradeControlIpcClient(EndToEndServiceFixture.TradeControlPipeName);

        TradeControlResponse challengeResponse = await client.SendAsync(
            new TradeControlRequest
            {
                Operation = "RequestReauthChallenge", SubjectId = OwnerSubjectId, SubjectDisplayName = "owner",
                ForPermission = nameof(Permission.ApproveTradeIntent),
            },
            TimeSpan.FromSeconds(5), CancellationToken.None);
        challengeResponse.Success.Should().BeTrue();
        challengeResponse.ChallengeId.Should().NotBeNull();

        TradeControlResponse wrongSecret = await client.SendAsync(
            new TradeControlRequest
            {
                Operation = "VerifyReauthChallenge", SubjectId = OwnerSubjectId, SubjectDisplayName = "owner",
                ChallengeId = challengeResponse.ChallengeId, SuppliedSecret = "wrong-secret",
            },
            TimeSpan.FromSeconds(5), CancellationToken.None);
        wrongSecret.Success.Should().BeTrue();
        wrongSecret.ChallengeVerified.Should().BeFalse();

        TradeControlResponse secondChallenge = await client.SendAsync(
            new TradeControlRequest
            {
                Operation = "RequestReauthChallenge", SubjectId = OwnerSubjectId, SubjectDisplayName = "owner",
                ForPermission = nameof(Permission.ApproveTradeIntent),
            },
            TimeSpan.FromSeconds(5), CancellationToken.None);

        TradeControlResponse rightSecret = await client.SendAsync(
            new TradeControlRequest
            {
                Operation = "VerifyReauthChallenge", SubjectId = OwnerSubjectId, SubjectDisplayName = "owner",
                ChallengeId = secondChallenge.ChallengeId, SuppliedSecret = "correct-horse-battery-staple",
            },
            TimeSpan.FromSeconds(5), CancellationToken.None);
        rightSecret.Success.Should().BeTrue();
        rightSecret.ChallengeVerified.Should().BeTrue();
    }

    // ---- Cross-channel + recovery: the primary end-to-end scenario ----

    [Fact]
    public async Task CrossChannel_PolicyOverrideThenEmergencyStop_BotAndSafetyStateLatchAndCannotBeReversed()
    {
        await using EndToEndServiceFixture fixture = await EndToEndServiceFixture.StartAsync();
        fixture.UserDirectory.Assign(OperatorSubjectId, Role.Operator, "owner:e2e-test", "Onboard operator.", Now());
        var policyClient = new PolicyIpcClient(EndToEndServiceFixture.PolicyPipeName);
        var tradeControlClient = new TradeControlIpcClient(EndToEndServiceFixture.TradeControlPipeName);

        PolicyResponse policyResponse = await policyClient.SendAsync(
            new PolicyRequest
            {
                Operation = "ApplyOverride", LiveTradingEnabled = false,
                ChangedBy = "operator:e2e-test", Reason = "E2E scenario: disable live trading before stopping.",
            },
            TimeSpan.FromSeconds(5), CancellationToken.None);
        policyResponse.Success.Should().BeTrue();
        policyResponse.Snapshot!.LiveTradingEnabled.Value.Should().Be("False");

        TradeControlResponse stopResponse = await tradeControlClient.SendAsync(
            new TradeControlRequest
            {
                Operation = "EmergencyStop", SubjectId = OperatorSubjectId, SubjectDisplayName = "operator",
                Reason = "E2E scenario: emergency stop.",
            },
            TimeSpan.FromSeconds(5), CancellationToken.None);
        stopResponse.Success.Should().BeTrue();
        stopResponse.BotState.Should().Be(nameof(BotOperationalState.EmergencyStopped));
        fixture.BotStateMachine.State.Should().Be(BotOperationalState.EmergencyStopped);
        fixture.SafetyStateMachine.State.Should().Be(SafetyState.EmergencyStopped);

        fixture.NotificationChannel.Sent.Should().ContainSingle(a => a.Severity == AlertSeverity.Critical && a.Category == AlertCategory.TradeControl);

        // Recovery: an emergency stop is a one-way latch — Resume must not be able to leave it,
        // per BotStateMachine's own transition table (docs_governance/09_Operational_Safety_Policy.md).
        // This also exercises a real defect this suite found and fixed: BotStateMachine.Resume
        // throws InvalidStateTransitionException (a DomainException) from EmergencyStopped, which
        // IpcTradeControlHostedService did not previously catch — crashing the IPC connection
        // instead of returning a graceful failure response (see ADR 0042).
        TradeControlResponse resumeAttempt = await tradeControlClient.SendAsync(
            new TradeControlRequest { Operation = "Resume", SubjectId = OperatorSubjectId, SubjectDisplayName = "operator" },
            TimeSpan.FromSeconds(5), CancellationToken.None);
        resumeAttempt.Success.Should().BeFalse();
        resumeAttempt.ErrorMessage.Should().Contain("cannot transition");
        fixture.BotStateMachine.State.Should().Be(BotOperationalState.EmergencyStopped);

        // The policy channel remains independently queryable after the trade-control channel
        // latched the safety posture — the two channels operate against the same running service
        // instance without interfering with each other.
        PolicyResponse policyAfterStop = await policyClient.SendAsync(
            new PolicyRequest { Operation = "Query" }, TimeSpan.FromSeconds(5), CancellationToken.None);
        policyAfterStop.Success.Should().BeTrue();
        policyAfterStop.Snapshot!.LiveTradingEnabled.Value.Should().Be("False");
    }

    // ---- Concurrency ----

    [Fact]
    public async Task PolicyChannel_HandlesConcurrentQueries()
    {
        await using EndToEndServiceFixture fixture = await EndToEndServiceFixture.StartAsync();

        IEnumerable<Task<PolicyResponse>> queries = Enumerable.Range(0, 10).Select(_ =>
            new PolicyIpcClient(EndToEndServiceFixture.PolicyPipeName).SendAsync(
                new PolicyRequest { Operation = "Query" }, TimeSpan.FromSeconds(10), CancellationToken.None));

        PolicyResponse[] responses = await Task.WhenAll(queries);

        responses.Should().OnlyContain(r => r.Success);
    }

    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);
}
