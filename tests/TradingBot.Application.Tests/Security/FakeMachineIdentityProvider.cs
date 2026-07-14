using TradingBot.Application.Security;

namespace TradingBot.Application.Tests.Security;

internal sealed class FakeMachineIdentityProvider(string machineId) : IMachineIdentityProvider
{
    public string GetMachineId() => machineId;
}
