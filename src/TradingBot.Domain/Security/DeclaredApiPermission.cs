namespace TradingBot.Domain.Security;

/// <summary>
/// A permission the operator asserts a stored exchange API key carries. This is a declaration
/// made at storage time, not a verified fact — actually querying Binance for the key's real
/// permission set happens once account endpoints exist (stage 10). Declaring
/// <see cref="Withdraw"/> is rejected unconditionally by
/// <see cref="SecretDescriptor.Create"/>, giving the non-negotiable "Binance withdrawal
/// permission is prohibited" rule an enforcement point as early as key storage, on top of
/// whatever stage 10 later verifies against the exchange itself.
/// </summary>
#pragma warning disable CA1711 // see TradingBot.Domain.Security.Permission for rationale
public enum DeclaredApiPermission
{
    Read,
    SpotTrade,
    MarginTrade,
    FuturesTrade,
    Withdraw,
}
#pragma warning restore CA1711
