using TradingBot.Application.Execution;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.Execution;

/// <summary>Scriptable <see cref="IOrderGatewayClient"/> test double — no network, no credentials,
/// just whatever function each test configures for the call it wants to exercise.</summary>
internal sealed class FakeOrderGatewayClient : IOrderGatewayClient
{
    public Func<OrderPlacementRequest, Task<ExchangeOrderAck>>? PlaceOrderHandler { get; set; }

    public Func<Symbol, ClientOrderId, Task<ExchangeOrderAck?>>? TryGetOrderHandler { get; set; }

    public Func<Symbol, ClientOrderId, Task<ExchangeOrderAck>>? CancelOrderHandler { get; set; }

    public List<OrderPlacementRequest> PlaceOrderCalls { get; } = [];

    public Task<ExchangeOrderAck> PlaceOrderAsync(OrderPlacementRequest request, CancellationToken cancellationToken)
    {
        PlaceOrderCalls.Add(request);
        return PlaceOrderHandler?.Invoke(request) ?? throw new InvalidOperationException("PlaceOrderHandler not configured.");
    }

    public Task<ExchangeOrderAck?> TryGetOrderAsync(Symbol symbol, ClientOrderId clientOrderId, CancellationToken cancellationToken) =>
        TryGetOrderHandler?.Invoke(symbol, clientOrderId) ?? throw new InvalidOperationException("TryGetOrderHandler not configured.");

    public Task<ExchangeOrderAck> CancelOrderAsync(Symbol symbol, ClientOrderId clientOrderId, CancellationToken cancellationToken) =>
        CancelOrderHandler?.Invoke(symbol, clientOrderId) ?? throw new InvalidOperationException("CancelOrderHandler not configured.");
}
