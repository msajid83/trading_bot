using TradingBot.Domain.Futures;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Futures;

/// <summary>Port over Binance's public <c>/fapi/v1/fundingRate</c> endpoint: historical funding
/// settlements for one symbol, most recent last.</summary>
public interface IFuturesFundingRateClient
{
    public Task<IReadOnlyList<FundingRateEvent>> GetFundingRateHistoryAsync(Symbol symbol, int limit, CancellationToken cancellationToken);
}
