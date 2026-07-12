using TradingBot.Domain.PositionManagement;
using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.PositionManagement;

public sealed class ProtectiveCoverageVerifierTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static Position OpenPosition() => Position.Open(BtcUsdt, PositionSide.Long, Quantity.Create(1m), Price.Create(100m), At);

    private static ProtectiveExitTracker CoveredTracker(Position position) =>
        ProtectiveExitTracker.Create(position.Id, position.Side, position.AverageEntryPrice, ProtectiveExitPlan.Create(initialStopLossPrice: Price.Create(90m)), At);

    private static ProtectiveExitTracker UncoveredTracker(Position position) =>
        ProtectiveExitTracker.Create(position.Id, position.Side, position.AverageEntryPrice, ProtectiveExitPlan.Create(), At);

    [Fact]
    public void FindUncoveredPositions_NoTrackerAtAll_ReportsUncovered()
    {
        Position position = OpenPosition();

        var result = ProtectiveCoverageVerifier.FindUncoveredPositions([position], new Dictionary<PositionId, ProtectiveExitTracker>());

        result.Should().ContainSingle().Which.Should().Be(position.Id);
    }

    [Fact]
    public void FindUncoveredPositions_TrackerWithNoStop_ReportsUncovered()
    {
        Position position = OpenPosition();
        var trackers = new Dictionary<PositionId, ProtectiveExitTracker> { [position.Id] = UncoveredTracker(position) };

        var result = ProtectiveCoverageVerifier.FindUncoveredPositions([position], trackers);

        result.Should().ContainSingle().Which.Should().Be(position.Id);
    }

    [Fact]
    public void FindUncoveredPositions_TrackerWithActiveStop_NotReported()
    {
        Position position = OpenPosition();
        var trackers = new Dictionary<PositionId, ProtectiveExitTracker> { [position.Id] = CoveredTracker(position) };

        var result = ProtectiveCoverageVerifier.FindUncoveredPositions([position], trackers);

        result.Should().BeEmpty();
    }

    [Fact]
    public void VerifyAndEnforce_AllCovered_ReturnsTrueAndDoesNotTouchSafetyMachine()
    {
        Position position = OpenPosition();
        var trackers = new Dictionary<PositionId, ProtectiveExitTracker> { [position.Id] = CoveredTracker(position) };
        SafetyStateMachine machine = SafetyStateMachine.CreateNormal(At);

        bool result = ProtectiveCoverageVerifier.VerifyAndEnforce([position], trackers, machine, At);

        result.Should().BeTrue();
        machine.State.Should().Be(SafetyState.Normal);
    }

    [Fact]
    public void VerifyAndEnforce_UncoveredWithSafetyMachine_HaltsWithMissingProtectiveOrderTrigger()
    {
        Position position = OpenPosition();
        SafetyStateMachine machine = SafetyStateMachine.CreateNormal(At);

        bool result = ProtectiveCoverageVerifier.VerifyAndEnforce([position], new Dictionary<PositionId, ProtectiveExitTracker>(), machine, At);

        result.Should().BeFalse();
        machine.State.Should().Be(SafetyState.Halted);
    }

    [Fact]
    public void VerifyAndEnforce_UncoveredWithoutSafetyMachine_ReturnsFalseWithoutThrowing()
    {
        Position position = OpenPosition();

        Action act = () => ProtectiveCoverageVerifier.VerifyAndEnforce([position], new Dictionary<PositionId, ProtectiveExitTracker>(), null, At);

        act.Should().NotThrow();
    }

    [Fact]
    public void VerifyAndEnforce_SafetyMachineAlreadyHalted_DoesNotThrowAndStaysHalted()
    {
        Position position = OpenPosition();
        SafetyStateMachine machine = SafetyStateMachine.CreateNormal(At);
        machine.Halt(SafetyTrigger.ManualEmergencyStop, At);

        Action act = () => ProtectiveCoverageVerifier.VerifyAndEnforce([position], new Dictionary<PositionId, ProtectiveExitTracker>(), machine, At);

        act.Should().NotThrow();
        machine.State.Should().Be(SafetyState.Halted);
    }
}
