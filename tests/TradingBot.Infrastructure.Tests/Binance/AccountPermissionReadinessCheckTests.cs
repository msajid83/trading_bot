using TradingBot.Application.Account;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Account;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

public sealed class AccountPermissionReadinessCheckTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static AccountSnapshot Snapshot(bool canTrade, bool canWithdraw) => AccountSnapshot.Create(
        AccountPermissions.Create(canTrade, canWithdraw, true, ["SPOT"]), [], 0m, 0m, Now());

    [Fact]
    public async Task CheckAsync_TradingEnabledWithdrawalDisabled_IsHealthy()
    {
        var accountClient = new FakeAccountClient { SnapshotToReturn = Snapshot(canTrade: true, canWithdraw: false) };
        var sut = new AccountPermissionReadinessCheck(accountClient);

        ReadinessCheckResult result = await sut.CheckAsync(Now(), CancellationToken.None);

        result.Name.Should().Be("AccountPermissions");
        result.Status.Should().Be(ReadinessStatus.Healthy);
    }

    [Fact]
    public async Task CheckAsync_WithdrawalEnabled_IsUnhealthy()
    {
        // The single most important case this check exists for.
        var accountClient = new FakeAccountClient { SnapshotToReturn = Snapshot(canTrade: true, canWithdraw: true) };
        var sut = new AccountPermissionReadinessCheck(accountClient);

        ReadinessCheckResult result = await sut.CheckAsync(Now(), CancellationToken.None);

        result.Status.Should().Be(ReadinessStatus.Unhealthy);
        result.Detail.Should().Contain("withdrawal");
    }

    [Fact]
    public async Task CheckAsync_CannotTrade_IsDegraded()
    {
        var accountClient = new FakeAccountClient { SnapshotToReturn = Snapshot(canTrade: false, canWithdraw: false) };
        var sut = new AccountPermissionReadinessCheck(accountClient);

        ReadinessCheckResult result = await sut.CheckAsync(Now(), CancellationToken.None);

        result.Status.Should().Be(ReadinessStatus.Degraded);
    }

    [Fact]
    public async Task CheckAsync_CredentialsNotConfigured_IsDegradedRatherThanUnhealthy()
    {
        // Not having set up an API key yet is a normal, expected state, not a safety violation.
        var accountClient = new FakeAccountClient { ExceptionToThrow = new AccountCredentialsNotConfiguredException() };
        var sut = new AccountPermissionReadinessCheck(accountClient);

        ReadinessCheckResult result = await sut.CheckAsync(Now(), CancellationToken.None);

        result.Status.Should().Be(ReadinessStatus.Degraded);
        result.Detail.Should().Contain("not configured");
    }

    [Fact]
    public async Task CheckAsync_ExchangeRequestFails_IsUnhealthyRatherThanThrowing()
    {
        var accountClient = new FakeAccountClient { ExceptionToThrow = new ExchangeRequestException("simulated network failure") };
        var sut = new AccountPermissionReadinessCheck(accountClient);

        ReadinessCheckResult result = await sut.CheckAsync(Now(), CancellationToken.None);

        result.Status.Should().Be(ReadinessStatus.Unhealthy);
        result.Detail.Should().Contain("simulated network failure");
    }
}
