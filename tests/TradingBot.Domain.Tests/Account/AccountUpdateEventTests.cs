using TradingBot.Domain.Account;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Account;

public sealed class AccountUpdateEventTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        AccountBalance balance = AccountBalance.Create(Asset.Create("BTC"), 1m, 0m);
        Instant now = Now();

        AccountUpdateEvent update = AccountUpdateEvent.Create(now, now, [balance]);

        update.EventTimeUtc.Should().Be(now);
        update.Balances.Should().ContainSingle().Which.Should().Be(balance);
    }

    [Fact]
    public void Create_WithNullBalances_Throws()
    {
        Action act = () => AccountUpdateEvent.Create(Now(), Now(), null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Create_WithEmptyBalances_IsValid()
    {
        AccountUpdateEvent update = AccountUpdateEvent.Create(Now(), Now(), []);

        update.Balances.Should().BeEmpty();
    }
}
