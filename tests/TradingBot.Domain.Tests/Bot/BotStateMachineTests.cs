using TradingBot.Domain.Bot;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Bot;

public sealed class BotStateMachineTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void CreateInitializing_StartsInInitializingState()
    {
        BotStateMachine sut = BotStateMachine.CreateInitializing(Now());

        sut.State.Should().Be(BotOperationalState.Initializing);
    }

    [Fact]
    public void NormalLifecycle_InitializeRunPauseResumeShutdown_Succeeds()
    {
        BotStateMachine sut = BotStateMachine.CreateInitializing(Now());

        sut.MarkRunning(Now());
        sut.Pause(Now(), "Operator paused for maintenance.");
        sut.Resume(Now());
        sut.BeginShutdown(Now(), "Scheduled restart.");
        sut.MarkStopped(Now());

        sut.State.Should().Be(BotOperationalState.Stopped);
        sut.History.Should().HaveCount(5);
    }

    [Fact]
    public void MarkInitializationFailed_FromInitializing_GoesStraightToStopped()
    {
        BotStateMachine sut = BotStateMachine.CreateInitializing(Now());

        sut.MarkInitializationFailed(Now(), "Configuration validation failed.");

        sut.State.Should().Be(BotOperationalState.Stopped);
    }

    [Fact]
    public void EmergencyStop_FromRunning_Succeeds()
    {
        BotStateMachine sut = BotStateMachine.CreateInitializing(Now());
        sut.MarkRunning(Now());

        sut.EmergencyStop(Now(), "Unresolved reconciliation mismatch.");

        sut.State.Should().Be(BotOperationalState.EmergencyStopped);
    }

    [Fact]
    public void EmergencyStopped_OnlyReachesShuttingDown_NeverBackToRunning()
    {
        // "Futures remain disabled until separately approved" and the broader capital-
        // preservation posture both rely on emergency stop being a one-way door: resuming
        // trading after an emergency stop requires a fresh process start, never an in-place
        // transition back to Running.
        BotStateMachine sut = BotStateMachine.CreateInitializing(Now());
        sut.MarkRunning(Now());
        sut.EmergencyStop(Now(), "stop");

        sut.CanTransitionTo(BotOperationalState.Running).Should().BeFalse();
        sut.CanTransitionTo(BotOperationalState.ShuttingDown).Should().BeTrue();
    }

    [Fact]
    public void Resume_WhileAlreadyRunning_Throws()
    {
        BotStateMachine sut = BotStateMachine.CreateInitializing(Now());
        sut.MarkRunning(Now());

        Action act = () => sut.Resume(Now());

        act.Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void HaltRecoveryFlow_HaltedThenResumed_Succeeds()
    {
        BotStateMachine sut = BotStateMachine.CreateInitializing(Now());
        sut.MarkRunning(Now());

        sut.Halt(Now(), "Stale market data detected.");
        sut.Resume(Now());

        sut.State.Should().Be(BotOperationalState.Running);
    }
}
