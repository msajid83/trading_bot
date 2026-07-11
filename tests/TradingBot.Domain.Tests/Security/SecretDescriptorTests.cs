using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Domain.Tests.Security;

public sealed class SecretDescriptorTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Create_WithoutWithdraw_Succeeds()
    {
        SecretDescriptor descriptor = SecretDescriptor.Create(
            "binance-spot", "Binance Spot API Key", [DeclaredApiPermission.Read, DeclaredApiPermission.SpotTrade], Now());

        descriptor.DeclaredPermissions.Should().BeEquivalentTo([DeclaredApiPermission.Read, DeclaredApiPermission.SpotTrade]);
    }

    [Fact]
    public void Create_DeclaringWithdraw_Throws()
    {
        // Non-negotiable: Binance withdrawal permission is prohibited, full stop.
        Action act = () => SecretDescriptor.Create(
            "binance-spot", "Binance Spot API Key", [DeclaredApiPermission.Read, DeclaredApiPermission.Withdraw], Now());

        act.Should().Throw<WithdrawalPermissionProhibitedException>()
            .Which.Key.Should().Be("binance-spot");
    }

    [Fact]
    public void Create_WithBlankKey_Throws()
    {
        Action act = () => SecretDescriptor.Create(" ", "purpose", [], Now());

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_DeduplicatesDeclaredPermissions()
    {
        SecretDescriptor descriptor = SecretDescriptor.Create(
            "key", "purpose", [DeclaredApiPermission.Read, DeclaredApiPermission.Read], Now());

        descriptor.DeclaredPermissions.Should().ContainSingle();
    }
}
