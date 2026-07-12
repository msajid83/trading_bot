using TradingBot.Domain.Account;

namespace TradingBot.Domain.Tests.Account;

public sealed class AccountPermissionsTests
{
    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        AccountPermissions permissions = AccountPermissions.Create(true, false, true, ["SPOT"]);

        permissions.CanTrade.Should().BeTrue();
        permissions.CanWithdraw.Should().BeFalse();
        permissions.CanDeposit.Should().BeTrue();
        permissions.Permissions.Should().ContainSingle().Which.Should().Be("SPOT");
    }

    [Fact]
    public void Create_WithNullPermissions_Throws()
    {
        Action act = () => AccountPermissions.Create(true, false, true, null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Create_WithWithdrawEnabled_StillConstructsButFlagIsTrue()
    {
        // Domain construction never blocks a true reading — it is a fact about the account, not
        // a request to store one; the safety rule is enforced by the readiness check that reads
        // this value, not by refusing to represent an unsafe reality.
        AccountPermissions permissions = AccountPermissions.Create(true, true, true, []);

        permissions.CanWithdraw.Should().BeTrue();
    }

    [Fact]
    public void Create_WithUnrecognizedPermissionTag_StillSucceeds()
    {
        AccountPermissions permissions = AccountPermissions.Create(true, false, true, ["SOME_FUTURE_TAG"]);

        permissions.Permissions.Should().Contain("SOME_FUTURE_TAG");
    }
}
