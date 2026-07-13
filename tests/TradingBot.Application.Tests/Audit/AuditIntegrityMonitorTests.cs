using TradingBot.Application.Audit;
using TradingBot.Application.Notifications;
using TradingBot.Application.Tests.Notifications;
using TradingBot.Domain.Audit;
using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Tests.Audit;

public sealed class AuditIntegrityMonitorTests
{
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static (AuditIntegrityMonitor Sut, FakeAuditLogRepository Repository, FakeNotificationChannel Channel) BuildSut()
    {
        var repository = new FakeAuditLogRepository();
        var channel = new FakeNotificationChannel("Test");
        var dispatcher = new NotificationDispatcher([channel], new Domain.Alerts.AlertDeduplicator(), new AlertHistory(), TimeSpan.FromMinutes(15));
        var sut = new AuditIntegrityMonitor(repository, dispatcher);
        return (sut, repository, channel);
    }

    // ---- Normal ----

    [Fact]
    public async Task CheckAsync_ValidChain_ReturnsValidWithoutRaisingAnAlert()
    {
        (AuditIntegrityMonitor sut, FakeAuditLogRepository repository, FakeNotificationChannel channel) = BuildSut();
        repository.VerificationToReturn = AuditChainVerification.Valid();

        AuditChainVerification result = await sut.CheckAsync(At, CancellationToken.None);

        result.IsValid.Should().BeTrue();
        channel.ReceivedAlerts.Should().BeEmpty();
    }

    // ---- Failure: tamper detected ----

    [Fact]
    public async Task CheckAsync_TamperedChain_RaisesACriticalAlert()
    {
        (AuditIntegrityMonitor sut, FakeAuditLogRepository repository, FakeNotificationChannel channel) = BuildSut();
        repository.VerificationToReturn = AuditChainVerification.Invalid(5, "Stored hash does not match recomputed hash.");

        AuditChainVerification result = await sut.CheckAsync(At, CancellationToken.None);

        result.IsValid.Should().BeFalse();
        channel.ReceivedAlerts.Should().ContainSingle();
        channel.ReceivedAlerts[0].Severity.Should().Be(Domain.Alerts.AlertSeverity.Critical);
        channel.ReceivedAlerts[0].Message.Should().Contain("5").And.Contain("Stored hash does not match");
    }

    // ---- Recovery: repeated checks each reflect the current state ----

    [Fact]
    public async Task CheckAsync_CalledAgainAfterRecovery_NoLongerRaisesAnAlert()
    {
        (AuditIntegrityMonitor sut, FakeAuditLogRepository repository, FakeNotificationChannel channel) = BuildSut();
        repository.VerificationToReturn = AuditChainVerification.Invalid(5, "tampered");
        await sut.CheckAsync(At, CancellationToken.None);

        repository.VerificationToReturn = AuditChainVerification.Valid();
        AuditChainVerification result = await sut.CheckAsync(At, CancellationToken.None);

        result.IsValid.Should().BeTrue();
        channel.ReceivedAlerts.Should().ContainSingle("only the first, tampered check should have raised an alert");
    }
}
