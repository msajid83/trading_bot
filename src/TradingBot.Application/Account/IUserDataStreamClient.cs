using TradingBot.Domain.Account;

namespace TradingBot.Application.Account;

/// <summary>Port over Binance's user-data WebSocket stream — account-wide (not per-symbol), so
/// unlike <c>MarketData.IMarketDataStreamClient</c> this takes no subscription list.</summary>
public interface IUserDataStreamClient
{
    public IAsyncEnumerable<UserDataEvent> SubscribeAsync(CancellationToken cancellationToken);
}
