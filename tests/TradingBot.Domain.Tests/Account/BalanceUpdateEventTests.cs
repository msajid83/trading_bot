using TradingBot.Domain.Account;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Account;

public sealed class BalanceUpdateEventTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Create_WithPositiveDelta_RepresentsADeposit()
    {
        BalanceUpdateEvent update = BalanceUpdateEvent.Create(Now(), Asset.Create("BTC"), 1.5m, Now());

        update.Delta.Should().Be(1.5m);
    }

    [Fact]
    public void Create_WithNegativeDelta_RepresentsAWithdrawal()
    {
        // Unlike every other quantity in this codebase, Delta is legitimately signed.
        BalanceUpdateEvent update = BalanceUpdateEvent.Create(Now(), Asset.Create("BTC"), -0.5m, Now());

        update.Delta.Should().Be(-0.5m);
    }
}
