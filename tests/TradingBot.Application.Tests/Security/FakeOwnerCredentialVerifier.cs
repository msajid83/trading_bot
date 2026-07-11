using TradingBot.Application.Security;
using TradingBot.Domain.Security;

namespace TradingBot.Application.Tests.Security;

/// <summary>Scriptable <see cref="IOwnerCredentialVerifier"/> test double.</summary>
internal sealed class FakeOwnerCredentialVerifier(bool result) : IOwnerCredentialVerifier
{
    public int CallCount { get; private set; }

    public Task<bool> VerifyAsync(UserIdentity subject, ReadOnlyMemory<char> suppliedSecret, CancellationToken cancellationToken)
    {
        CallCount++;
        return Task.FromResult(result);
    }
}
