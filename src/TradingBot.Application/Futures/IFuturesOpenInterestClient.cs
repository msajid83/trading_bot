using TradingBot.Domain.Futures;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Futures;

/// <summary>Port over Binance's public <c>/fapi/v1/openInterest</c> endpoint.</summary>
public interface IFuturesOpenInterestClient
{
    public Task<OpenInterestSample> GetOpenInterestAsync(Symbol symbol, CancellationToken cancellationToken);
}
