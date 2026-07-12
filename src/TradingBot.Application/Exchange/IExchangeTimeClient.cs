using TradingBot.Domain.Exchange;

namespace TradingBot.Application.Exchange;

/// <summary>Port over Binance's public <c>/api/v3/time</c> endpoint. Deliberately separate from
/// <see cref="IExchangeInfoClient"/>: this call is cheap and meant to be sampled repeatedly (e.g.
/// by a readiness check), unlike the large, slow-changing exchange-info payload.</summary>
public interface IExchangeTimeClient
{
    public Task<ExchangeTimeSample> GetServerTimeAsync(CancellationToken cancellationToken);
}
