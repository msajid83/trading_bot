using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Execution;

/// <summary>
/// Port over the exchange's order-placement/query/cancellation endpoints. Stage 25 wires exactly
/// one implementation of this against Binance Spot Testnet
/// (<c>Infrastructure.Binance.BinanceTestnetOrderGatewayClient</c>) — no production/live
/// implementation is registered anywhere in this codebase yet, per the master prompt's "do not
/// enable unrestricted live trading" and "live trading is disabled by default" rules. Unlike
/// <c>Account.IAccountClient</c> (deliberately read-only), this port's whole purpose is order
/// placement — kept in its own namespace/interface specifically so the read-only account port
/// never accidentally grows write capability.
/// </summary>
public interface IOrderGatewayClient
{
    /// <summary>
    /// Submits one order. Throws <see cref="OrderRejectedException"/> if the exchange responded
    /// with a definite rejection, or <see cref="Exchange.ExchangeRequestException"/> if the
    /// outcome is unknown (the request may or may not have reached the exchange) — callers must
    /// treat the two differently; see that exception's own doc comment.
    /// </summary>
    public Task<ExchangeOrderAck> PlaceOrderAsync(OrderPlacementRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Looks up an order by its client-assigned id — the unknown-state resolution primitive.
    /// Returns <see langword="null"/> if the exchange reports no such order exists (safe to treat
    /// as "never reached the exchange"), or the order's current state otherwise.
    /// </summary>
    public Task<ExchangeOrderAck?> TryGetOrderAsync(Symbol symbol, ClientOrderId clientOrderId, CancellationToken cancellationToken);

    /// <summary>Cancels an open order by its client-assigned id.</summary>
    public Task<ExchangeOrderAck> CancelOrderAsync(Symbol symbol, ClientOrderId clientOrderId, CancellationToken cancellationToken);
}
