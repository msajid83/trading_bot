using TradingBot.Domain.Account;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Execution;

/// <summary>The exchange's own acknowledgement of an order — the successful outcome of
/// <see cref="IOrderGatewayClient.PlaceOrderAsync"/>/<see cref="IOrderGatewayClient.TryGetOrderAsync"/>,
/// carrying everything <c>OrderExecutionCoordinator</c> needs to update the corresponding
/// <c>Orders.Order</c>: the exchange-assigned id, current status, and any fills already known at
/// response time (a market order can fill immediately within the placement response itself).</summary>
public sealed record ExchangeOrderAck(
    string ExchangeOrderId,
    ClientOrderId ClientOrderId,
    ExchangeOrderStatus Status,
    decimal ExecutedQuantity,
    IReadOnlyList<ExchangeOrderFill> Fills,
    Instant TransactTimeUtc);
