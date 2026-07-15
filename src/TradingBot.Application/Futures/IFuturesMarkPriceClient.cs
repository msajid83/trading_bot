using TradingBot.Domain.Futures;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Futures;

/// <summary>Port over Binance's public <c>/fapi/v1/premiumIndex</c> endpoint: mark price, index
/// price, and the funding rate currently in effect for one symbol.</summary>
public interface IFuturesMarkPriceClient
{
    public Task<MarkPriceSample> GetMarkPriceAsync(Symbol symbol, CancellationToken cancellationToken);
}
