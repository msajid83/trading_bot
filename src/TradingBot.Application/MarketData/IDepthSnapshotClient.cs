using TradingBot.Domain.MarketData;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.MarketData;

/// <summary>Port over Binance's public <c>GET /api/v3/depth</c> REST endpoint — the snapshot
/// <see cref="OrderBookSynchronizer"/> reconciles against the live diff stream.</summary>
public interface IDepthSnapshotClient
{
    public Task<OrderBookSnapshot> GetSnapshotAsync(Symbol symbol, CancellationToken cancellationToken);
}
