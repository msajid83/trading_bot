using TradingBot.Domain.Orders;
using TradingBot.Domain.Trading;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Execution;

/// <summary>
/// Everything <see cref="IOrderGatewayClient.PlaceOrderAsync"/> needs to submit one order — a
/// thin, exchange-agnostic projection of <c>Orders.Order</c>'s own fields, built once per
/// submission attempt so the gateway client itself stays a pure "translate and send" layer with
/// no domain state of its own.
/// </summary>
public sealed record OrderPlacementRequest(
    Symbol Symbol,
    TradeSide Side,
    OrderType Type,
    TimeInForce TimeInForce,
    ClientOrderId ClientOrderId,
    Quantity Quantity,
    Price? LimitPrice);
