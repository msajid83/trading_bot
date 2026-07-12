using TradingBot.Application.Account;
using TradingBot.Application.Diagnostics;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Account;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// Verifies the vaulted Binance API key's *actual*, exchange-reported permissions — the first
/// point this platform can check the non-negotiable "Binance withdrawal permission is prohibited"
/// rule against the real account rather than only against what was declared at storage time
/// (<c>Domain.Security.SecretDescriptor.DeclaredPermissions</c>). A key with withdrawal enabled
/// is reported Unhealthy, the strongest signal this check can give — it is a genuine safety
/// violation, not a degraded-but-tolerable condition.
/// </summary>
public sealed class AccountPermissionReadinessCheck(IAccountClient accountClient) : IReadinessCheck
{
    private const string CheckName = "AccountPermissions";

    public async Task<ReadinessCheckResult> CheckAsync(Instant now, CancellationToken cancellationToken)
    {
        AccountSnapshot snapshot;

        try
        {
            snapshot = await accountClient.GetAccountSnapshotAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AccountCredentialsNotConfiguredException)
        {
            return ReadinessCheckResult.Create(
                CheckName, ReadinessStatus.Degraded, "Binance API credentials are not configured yet.", now);
        }
        catch (ExchangeRequestException ex)
        {
            return ReadinessCheckResult.Create(
                CheckName, ReadinessStatus.Unhealthy, $"Could not verify account permissions: {ex.Message}", now);
        }

        if (snapshot.Permissions.CanWithdraw)
        {
            return ReadinessCheckResult.Create(
                CheckName, ReadinessStatus.Unhealthy,
                "The vaulted Binance API key has withdrawal permission enabled; this is prohibited.", now);
        }

        if (!snapshot.Permissions.CanTrade)
        {
            return ReadinessCheckResult.Create(
                CheckName, ReadinessStatus.Degraded, "The vaulted Binance API key cannot currently trade.", now);
        }

        return ReadinessCheckResult.Create(
            CheckName, ReadinessStatus.Healthy, "Account permissions verified: trading enabled, withdrawal disabled.", now);
    }
}
