using TradingBot.Domain.Account;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Account;

public sealed class AccountBalanceTests
{
    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        AccountBalance balance = AccountBalance.Create(Asset.Create("BTC"), 1.5m, 0.5m);

        balance.Free.Should().Be(1.5m);
        balance.Locked.Should().Be(0.5m);
        balance.Total.Should().Be(2.0m);
    }

    [Fact]
    public void Create_WithNegativeFree_Throws()
    {
        Action act = () => AccountBalance.Create(Asset.Create("BTC"), -1m, 0m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithNegativeLocked_Throws()
    {
        Action act = () => AccountBalance.Create(Asset.Create("BTC"), 0m, -1m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithZeroBalances_IsValid()
    {
        AccountBalance balance = AccountBalance.Create(Asset.Create("BTC"), 0m, 0m);

        balance.Total.Should().Be(0m);
    }
}
