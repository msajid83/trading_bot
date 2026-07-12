using TradingBot.Domain.Account;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Account;

public sealed class AccountSnapshotTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static AccountPermissions Permissions() => AccountPermissions.Create(true, false, true, ["SPOT"]);

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        AccountBalance balance = AccountBalance.Create(Asset.Create("BTC"), 1m, 0m);

        AccountSnapshot snapshot = AccountSnapshot.Create(Permissions(), [balance], 0.001m, 0.001m, Now());

        snapshot.Balances.Should().ContainSingle().Which.Should().Be(balance);
        snapshot.MakerCommissionRate.Should().Be(0.001m);
        snapshot.TakerCommissionRate.Should().Be(0.001m);
    }

    [Fact]
    public void Create_WithNullPermissions_Throws()
    {
        Action act = () => AccountSnapshot.Create(null!, [], 0m, 0m, Now());

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Create_WithNegativeMakerCommission_Throws()
    {
        Action act = () => AccountSnapshot.Create(Permissions(), [], -0.001m, 0m, Now());

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithEmptyBalances_IsValid()
    {
        AccountSnapshot snapshot = AccountSnapshot.Create(Permissions(), [], 0m, 0m, Now());

        snapshot.Balances.Should().BeEmpty();
    }
}
