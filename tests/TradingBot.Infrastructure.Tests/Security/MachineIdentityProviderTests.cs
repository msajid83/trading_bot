using TradingBot.Application.Security;
using TradingBot.Infrastructure.Security;

namespace TradingBot.Infrastructure.Tests.Security;

public sealed class MachineIdentityProviderTests
{
    [Fact]
    public void GetMachineId_ReturnsANonEmptyLowercaseHexHash()
    {
        var sut = new MachineIdentityProvider();

        string machineId = sut.GetMachineId();

        machineId.Should().NotBeNullOrWhiteSpace();
        machineId.Should().MatchRegex("^[0-9a-f]{64}$", "SHA-256 hex-encoded output must be 64 lowercase hex characters");
    }

    [Fact]
    public void GetMachineId_IsStableAcrossCalls()
    {
        var sut = new MachineIdentityProvider();

        string first = sut.GetMachineId();
        string second = sut.GetMachineId();

        first.Should().Be(second, "the same machine must always yield the same opaque identifier");
    }

    [Fact]
    public void GetMachineId_IsStableAcrossDifferentInstances()
    {
        string first = new MachineIdentityProvider().GetMachineId();
        string second = new MachineIdentityProvider().GetMachineId();

        first.Should().Be(second);
    }
}
