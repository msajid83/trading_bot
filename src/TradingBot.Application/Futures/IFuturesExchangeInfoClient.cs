using TradingBot.Domain.Futures;

namespace TradingBot.Application.Futures;

/// <summary>Port over Binance's public USDS-M futures <c>/fapi/v1/exchangeInfo</c> endpoint — the
/// futures analog of <c>Exchange.IExchangeInfoClient</c>. Large and slow-changing; callers should
/// cache the response rather than call this on a tight loop.</summary>
public interface IFuturesExchangeInfoClient
{
    public Task<FuturesExchangeInformation> GetExchangeInfoAsync(CancellationToken cancellationToken);
}
