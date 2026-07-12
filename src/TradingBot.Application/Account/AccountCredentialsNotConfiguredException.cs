namespace TradingBot.Application.Account;

/// <summary>
/// Thrown when a signed Binance call is attempted but no API key/secret has been stored in the
/// vault yet. Deliberately distinct from <c>Exchange.ExchangeRequestException</c> — "not
/// configured" is a normal, expected, actionable state (before an operator has set up
/// credentials), not a transport or exchange fault, so callers such as
/// <c>Infrastructure.Binance.AccountPermissionReadinessCheck</c> can report it as Degraded rather
/// than Unhealthy.
/// </summary>
public sealed class AccountCredentialsNotConfiguredException : Exception
{
    public AccountCredentialsNotConfiguredException()
        : base("Binance API credentials are not configured in the secret vault yet.")
    {
    }
}
