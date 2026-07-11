using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;

namespace TradingBot.Domain.Tests.Safety;

public sealed class SafetyStateMachineTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void CreateNormal_StartsInNormalState()
    {
        SafetyStateMachine sut = SafetyStateMachine.CreateNormal(Now());

        sut.State.Should().Be(SafetyState.Normal);
    }

    [Fact]
    public void Halt_FromNormal_Succeeds()
    {
        SafetyStateMachine sut = SafetyStateMachine.CreateNormal(Now());

        sut.Halt(SafetyTrigger.StaleMarketData, Now());

        sut.State.Should().Be(SafetyState.Halted);
    }

    [Fact]
    public void RecoveryFlow_HaltedToRecoveringToNormal_Succeeds()
    {
        // Recovery scenario mandated by docs_governance/09_Operational_Safety_Policy.md: a halt
        // must be explicitly investigated and confirmed before trading resumes.
        SafetyStateMachine sut = SafetyStateMachine.CreateNormal(Now());
        sut.Halt(SafetyTrigger.ClockDrift, Now());

        sut.BeginRecovery(Now(), "Operator confirmed clock resynchronized.");
        sut.ConfirmRecovered(Now());

        sut.State.Should().Be(SafetyState.Normal);
        sut.History.Should().HaveCount(3);
    }

    [Theory]
    [InlineData(SafetyState.Normal)]
    [InlineData(SafetyState.Degraded)]
    [InlineData(SafetyState.Halted)]
    [InlineData(SafetyState.Recovering)]
    public void EmergencyStop_ReachableFromEveryNonTerminalState(SafetyState startingState)
    {
        SafetyStateMachine sut = SafetyStateMachine.CreateNormal(Now());
        DriveTo(sut, startingState);

        sut.EmergencyStop(Now(), "Manual emergency stop pressed.");

        sut.State.Should().Be(SafetyState.EmergencyStopped);
    }

    [Fact]
    public void EmergencyStopped_OnlyTransitionsToRecovering()
    {
        SafetyStateMachine sut = SafetyStateMachine.CreateNormal(Now());
        sut.EmergencyStop(Now(), "Manual emergency stop pressed.");

        sut.CanTransitionTo(SafetyState.Normal).Should().BeFalse();
        sut.CanTransitionTo(SafetyState.Halted).Should().BeFalse();
        sut.CanTransitionTo(SafetyState.Recovering).Should().BeTrue();
    }

    [Fact]
    public void Halt_FromEmergencyStopped_Throws()
    {
        SafetyStateMachine sut = SafetyStateMachine.CreateNormal(Now());
        sut.EmergencyStop(Now(), "stop");

        Action act = () => sut.Halt(SafetyTrigger.SevereDrawdown, Now());

        act.Should().Throw<InvalidStateTransitionException>();
    }

    private static void DriveTo(SafetyStateMachine sut, SafetyState target)
    {
        if (target == SafetyState.Normal)
        {
            return;
        }

        if (target is SafetyState.Degraded)
        {
            sut.ReportDegraded(SafetyTrigger.UncertainConnection, Now());
            return;
        }

        if (target is SafetyState.Halted or SafetyState.Recovering)
        {
            sut.Halt(SafetyTrigger.DatabaseFailure, Now());
            if (target == SafetyState.Recovering)
            {
                sut.BeginRecovery(Now(), "Investigating.");
            }
        }
    }
}
