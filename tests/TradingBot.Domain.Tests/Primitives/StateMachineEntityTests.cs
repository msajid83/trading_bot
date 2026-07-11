using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Primitives;

public sealed class StateMachineEntityTests
{
    private enum SwitchState
    {
        Off,
        On,
    }

    private sealed class Switch : StateMachineEntity<SwitchState>
    {
        private static readonly IReadOnlyDictionary<SwitchState, IReadOnlySet<SwitchState>> Transitions =
            new Dictionary<SwitchState, IReadOnlySet<SwitchState>>
            {
                [SwitchState.Off] = new HashSet<SwitchState> { SwitchState.On },
                [SwitchState.On] = new HashSet<SwitchState> { SwitchState.Off },
            };

        public Switch()
            : base(SwitchState.Off, Transitions)
        {
        }

        public void FlipOn(Instant occurredAtUtc) => TransitionTo(SwitchState.On, occurredAtUtc, "flip on");

        public void FlipOff(Instant occurredAtUtc) => TransitionTo(SwitchState.Off, occurredAtUtc, "flip off");
    }

    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void TransitionTo_AllowedTransition_UpdatesStateAndHistory()
    {
        var sut = new Switch();
        Instant when = Now();

        sut.FlipOn(when);

        sut.State.Should().Be(SwitchState.On);
        sut.History.Should().ContainSingle();
        sut.History[0].FromState.Should().Be(SwitchState.Off);
        sut.History[0].ToState.Should().Be(SwitchState.On);
        sut.History[0].OccurredAtUtc.Should().Be(when);
    }

    [Fact]
    public void TransitionTo_DisallowedTransition_ThrowsAndLeavesStateUnchanged()
    {
        var sut = new Switch();

        Action act = () => sut.FlipOff(Now());

        act.Should().Throw<InvalidStateTransitionException>();
        sut.State.Should().Be(SwitchState.Off);
        sut.History.Should().BeEmpty();
    }

    [Fact]
    public void CanTransitionTo_ReflectsAllowedTransitionsWithoutMutating()
    {
        var sut = new Switch();

        sut.CanTransitionTo(SwitchState.On).Should().BeTrue();
        sut.CanTransitionTo(SwitchState.Off).Should().BeFalse();
        sut.State.Should().Be(SwitchState.Off);
    }

    [Fact]
    public void History_IsAppendOnlyAcrossMultipleTransitions()
    {
        var sut = new Switch();

        sut.FlipOn(Now());
        sut.FlipOff(Now());
        sut.FlipOn(Now());

        sut.History.Should().HaveCount(3);
    }

    [Fact]
    public void ConcurrentTransitions_OnlyOneWinsPerLegalStep_HistoryMatchesFinalState()
    {
        // Recovery scenario: many threads race to flip the same switch on/off repeatedly.
        // Every individual TransitionTo call either succeeds (legal from the current state) or
        // throws (illegal from whatever state a competing thread just moved to); the lock in
        // StateMachineEntity guarantees state and history never desynchronize even under a race.
        var sut = new Switch();
        const int iterations = 500;

        Parallel.For(0, iterations, i =>
        {
            try
            {
                if (i % 2 == 0)
                {
                    sut.FlipOn(Now());
                }
                else
                {
                    sut.FlipOff(Now());
                }
            }
            catch (InvalidStateTransitionException)
            {
                // Expected under contention: another thread already moved the switch to the
                // state this call was trying to reach from.
            }
        });

        SwitchState expectedFinalState = sut.History.Count % 2 == 0 ? SwitchState.Off : SwitchState.On;
        sut.State.Should().Be(expectedFinalState);
    }
}
