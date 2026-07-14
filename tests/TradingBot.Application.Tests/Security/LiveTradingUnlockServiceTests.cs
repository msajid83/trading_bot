using TradingBot.Application.Configuration;
using TradingBot.Application.Notifications;
using TradingBot.Application.Security;
using TradingBot.Application.Tests.Notifications;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.Security;

public sealed class LiveTradingUnlockServiceTests
{
    private static Instant At(int minute) => Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    private static readonly UserIdentity Owner = UserIdentity.Create("S-1-5-21-owner", "Jane", Role.Owner);
    private const string MachineA = "machine-a-hash";

    private static (LiveTradingUnlockService Sut, MachineBoundUnlockRegistry Registry, PolicyEngine PolicyEngine, FakeNotificationChannel Channel) BuildSut()
    {
        var registry = new MachineBoundUnlockRegistry();
        var policyEngine = new PolicyEngine(SafetyCeilings.Default, OperatingMode.LiveManual, At(0));
        var channel = new FakeNotificationChannel("Test");
        var dispatcher = new NotificationDispatcher([channel], new AlertDeduplicator(), new AlertHistory(), TimeSpan.FromMinutes(15));
        var sut = new LiveTradingUnlockService(registry, policyEngine, dispatcher);
        return (sut, registry, policyEngine, channel);
    }

    // ---- Normal ----

    [Fact]
    public void RequestUnlock_ValidRequest_IssuesGrantAndAppliesMicroSizeOverride()
    {
        (LiveTradingUnlockService sut, _, PolicyEngine policyEngine, _) = BuildSut();

        MachineBoundUnlock unlock = sut.RequestUnlock(Owner, MachineA, TimeSpan.FromMinutes(60), "Manual unlock.", At(1));

        unlock.MachineId.Should().Be(MachineA);
        sut.IsCurrentlyUnlocked(MachineA, At(2)).Should().BeTrue();
        policyEngine.Current.Policy.RiskPerTradePercent.Should().Be(LiveTradingUnlockService.MicroSizeRiskPerTradePercent);
        policyEngine.Current.Policy.MaxOrderNotional.Should().Be(LiveTradingUnlockService.MicroSizeMaxOrderNotional);
    }

    [Fact]
    public void GraduateFromMicroSize_WhileUnlocked_AppliesNewSizingOverride()
    {
        (LiveTradingUnlockService sut, _, PolicyEngine policyEngine, _) = BuildSut();
        sut.RequestUnlock(Owner, MachineA, TimeSpan.FromMinutes(60), "Manual unlock.", At(1));

        sut.GraduateFromMicroSize(Owner, MachineA, Percentage.FromPercent(1m), 500m, "Graduating.", At(2));

        policyEngine.Current.Policy.RiskPerTradePercent.Should().Be(Percentage.FromPercent(1m));
        policyEngine.Current.Policy.MaxOrderNotional.Should().Be(500m);
    }

    [Fact]
    public async Task RevokeAsync_ActiveGrant_EndsUnlockDisablesLiveTradingAndRaisesCriticalAlert()
    {
        (LiveTradingUnlockService sut, _, PolicyEngine policyEngine, FakeNotificationChannel channel) = BuildSut();
        sut.RequestUnlock(Owner, MachineA, TimeSpan.FromMinutes(60), "Manual unlock.", At(1));

        await sut.RevokeAsync("Safety trip.", At(2), CancellationToken.None);

        sut.IsCurrentlyUnlocked(MachineA, At(3)).Should().BeFalse();
        policyEngine.Current.Policy.LiveTradingEnabled.Should().BeFalse();
        channel.ReceivedAlerts.Should().ContainSingle();
        channel.ReceivedAlerts[0].Severity.Should().Be(AlertSeverity.Critical);
    }

    // ---- Boundary / Failure ----

    [Fact]
    public void GraduateFromMicroSize_MachineNotCurrentlyUnlocked_Throws()
    {
        (LiveTradingUnlockService sut, _, _, _) = BuildSut();

        Action act = () => sut.GraduateFromMicroSize(Owner, MachineA, Percentage.FromPercent(1m), 500m, "Graduating.", At(0));

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public async Task RevokeAsync_NoActiveGrant_Throws()
    {
        (LiveTradingUnlockService sut, _, _, _) = BuildSut();

        Func<Task> act = () => sut.RevokeAsync("Nothing to revoke.", At(0), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public void RequestUnlock_WhileAlreadyUnlockedOnSameMachine_Throws()
    {
        (LiveTradingUnlockService sut, _, _, _) = BuildSut();
        sut.RequestUnlock(Owner, MachineA, TimeSpan.FromMinutes(60), "First.", At(1));

        Action act = () => sut.RequestUnlock(Owner, MachineA, TimeSpan.FromMinutes(60), "Second.", At(2));

        act.Should().Throw<InvalidOperationException>();
    }

    // ---- Recovery ----

    [Fact]
    public async Task RequestUnlock_AfterPriorGrantRevoked_SucceedsAgain()
    {
        (LiveTradingUnlockService sut, _, _, _) = BuildSut();
        sut.RequestUnlock(Owner, MachineA, TimeSpan.FromMinutes(60), "First.", At(1));
        await sut.RevokeAsync("Ended early.", At(5), CancellationToken.None);

        MachineBoundUnlock second = sut.RequestUnlock(Owner, MachineA, TimeSpan.FromMinutes(60), "Second.", At(6));

        second.Should().NotBeNull();
        sut.IsCurrentlyUnlocked(MachineA, At(7)).Should().BeTrue();
    }
}
