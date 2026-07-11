using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Security;

/// <summary>Thrown when a caller attempts to declare <see cref="DeclaredApiPermission.Withdraw"/>
/// on a stored credential. Binance withdrawal permission is prohibited, full stop — this is not
/// a configurable ceiling.</summary>
public sealed class WithdrawalPermissionProhibitedException : DomainException
{
    public WithdrawalPermissionProhibitedException(string key)
        : base($"Refusing to store credential '{key}': withdrawal permission is prohibited on any vaulted API key.")
    {
        Key = key;
    }

    public string Key { get; }
}
