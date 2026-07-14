using TradingBot.Application.Configuration;
using TradingBot.Application.Notifications;
using TradingBot.Application.Security;
using TradingBot.Application.Tests.Notifications;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;
using TradingBot.Domain.Security;

namespace TradingBot.Application.Tests.Security;

public sealed class LiveTradingAutoRevocationMonitorTests
{
    private static Instant At(int minute) => Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    private static readonly UserIdentity Owner = UserIdentity.Create("S-1-5-21-owner", "Jane", Role.Owner);
    private const string MachineA = "machine-a-hash";

    private static (LiveTradingAutoRevocationMonitor Sut, SafetyStateMachine SafetyStateMachine, LiveTradingUnlockService UnlockService, FakeNotificationChannel Channel) BuildSut()
    {
        var registry = new MachineBoundUnlockRegistry();
        var policyEngine = new PolicyEngine(SafetyCeilings.Default, OperatingMode.LiveManual, At(0));
        var channel = new FakeNotificationChannel("Test");
        var dispatcher = new NotificationDispatcher([channel], new AlertDeduplicator(), new AlertHistory(), TimeSpan.FromMinutes(15));
        var unlockService = new LiveTradingUnlockService(registry, policyEngine, dispatcher);
        var safetyStateMachine = SafetyStateMachine.CreateNormal(At(0));
        var machineIdentityProvider = new FakeMachineIdentityProvider(MachineA);
        var sut = new LiveTradingAutoRevocationMonitor(safetyStateMachine, machineIdentityProvider, unlockService);
        return (sut, safetyStateMachine, unlockService, channel);
    }

    // ---- Normal: no unlock in effect ----

    [Fact]
    public async Task CheckAsync_NoActiveUnlock_ReturnsFalseAndDoesNothing()
    {
        (LiveTradingAutoRevocationMonitor sut, _, _, FakeNotificationChannel channel) = BuildSut();

        bool revoked = await sut.CheckAsync(At(1), CancellationToken.None);

        revoked.Should().BeFalse();
        channel.ReceivedAlerts.Should().BeEmpty();
    }

    // ---- Normal: unlocked but safety state is Normal ----

    [Fact]
    public async Task CheckAsync_UnlockedAndSafetyStateNormal_ReturnsFalse()
    {
        (LiveTradingAutoRevocationMonitor sut, _, LiveTradingUnlockService unlockService, _) = BuildSut();
        unlockService.RequestUnlock(Owner, MachineA, TimeSpan.FromMinutes(60), "Manual unlock.", At(1));

        bool revoked = await sut.CheckAsync(At(2), CancellationToken.None);

        revoked.Should().BeFalse();
        unlockService.IsCurrentlyUnlocked(MachineA, At(3)).Should().BeTrue();
    }

    // ---- Failure trigger: unlocked and safety state Halted ----

    [Fact]
    public async Task CheckAsync_UnlockedAndSafetyStateHalted_RevokesAndReturnsTrue()
    {
        (LiveTradingAutoRevocationMonitor sut, SafetyStateMachine safetyStateMachine, LiveTradingUnlockService unlockService, FakeNotificationChannel channel) = BuildSut();
        unlockService.RequestUnlock(Owner, MachineA, TimeSpan.FromMinutes(60), "Manual unlock.", At(1));
        safetyStateMachine.Halt(SafetyTrigger.DailyLossLimitExceeded, At(2));

        bool revoked = await sut.CheckAsync(At(3), CancellationToken.None);

        revoked.Should().BeTrue();
        unlockService.IsCurrentlyUnlocked(MachineA, At(4)).Should().BeFalse();
        channel.ReceivedAlerts.Should().ContainSingle();
    }

    [Fact]
    public async Task CheckAsync_UnlockedAndSafetyStateEmergencyStopped_RevokesAndReturnsTrue()
    {
        (LiveTradingAutoRevocationMonitor sut, SafetyStateMachine safetyStateMachine, LiveTradingUnlockService unlockService, _) = BuildSut();
        unlockService.RequestUnlock(Owner, MachineA, TimeSpan.FromMinutes(60), "Manual unlock.", At(1));
        safetyStateMachine.EmergencyStop(At(2), "Manual emergency stop.");

        bool revoked = await sut.CheckAsync(At(3), CancellationToken.None);

        revoked.Should().BeTrue();
        unlockService.IsCurrentlyUnlocked(MachineA, At(4)).Should().BeFalse();
    }

    // ---- Recovery: second check after revocation is a no-op ----

    [Fact]
    public async Task CheckAsync_CalledAgainAfterRevocation_ReturnsFalseAndDoesNotDoubleAlert()
    {
        (LiveTradingAutoRevocationMonitor sut, SafetyStateMachine safetyStateMachine, LiveTradingUnlockService unlockService, FakeNotificationChannel channel) = BuildSut();
        unlockService.RequestUnlock(Owner, MachineA, TimeSpan.FromMinutes(60), "Manual unlock.", At(1));
        safetyStateMachine.Halt(SafetyTrigger.DailyLossLimitExceeded, At(2));
        await sut.CheckAsync(At(3), CancellationToken.None);

        bool revokedAgain = await sut.CheckAsync(At(4), CancellationToken.None);

        revokedAgain.Should().BeFalse();
        channel.ReceivedAlerts.Should().ContainSingle();
    }
}
