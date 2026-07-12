using TradingBot.Domain.Account;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Account;

/// <summary>
/// Port over Binance's signed (HMAC-authenticated) account-read REST endpoints. Every method here
/// is read-only — this stage explicitly excludes order placement/cancellation, which remains
/// exclusively the strategy/risk-engine/execution pipeline's job in later stages, never a direct
/// capability exposed on this port.
/// </summary>
public interface IAccountClient
{
    public Task<AccountSnapshot> GetAccountSnapshotAsync(CancellationToken cancellationToken);

    /// <summary>All open orders if <paramref name="symbol"/> is <see langword="null"/>, or just
    /// that symbol's — omitting the symbol carries a much higher Binance rate-limit weight.</summary>
    public Task<IReadOnlyList<OrderRecord>> GetOpenOrdersAsync(Symbol? symbol, CancellationToken cancellationToken);

    public Task<IReadOnlyList<OrderRecord>> GetOrderHistoryAsync(Symbol symbol, CancellationToken cancellationToken);

    public Task<IReadOnlyList<TradeRecord>> GetTradeHistoryAsync(Symbol symbol, CancellationToken cancellationToken);
}
