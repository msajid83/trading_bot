using TradingBot.Domain.Exchange;

namespace TradingBot.Application.Exchange;

/// <summary>Port over Binance's public <c>/api/v3/exchangeInfo</c> endpoint. The response is
/// large and slow-changing; callers should cache it rather than call this on a tight loop.</summary>
public interface IExchangeInfoClient
{
    public Task<ExchangeInformation> GetExchangeInfoAsync(CancellationToken cancellationToken);
}
