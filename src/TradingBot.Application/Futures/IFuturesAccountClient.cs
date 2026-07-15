using TradingBot.Domain.Futures;

namespace TradingBot.Application.Futures;

/// <summary>Port over Binance's signed USDS-M futures account-read endpoints: the account/position
/// snapshot (<c>GET /fapi/v2/account</c>) and the account-wide position-mode setting
/// (<c>GET /fapi/v1/positionSide/dual</c>). Read-only by design, the same as
/// <c>Account.IAccountClient</c> — no method here places, cancels, or modifies anything.</summary>
public interface IFuturesAccountClient
{
    public Task<FuturesAccountSnapshot> GetAccountSnapshotAsync(CancellationToken cancellationToken);

    public Task<PositionMode> GetPositionModeAsync(CancellationToken cancellationToken);
}
