using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Execution;

/// <summary>One execution reported directly in an order placement or query response — distinct
/// from a later user-data-stream fill report, which arrives as an <c>Account.OrderUpdateEvent</c>
/// instead and is reconciled through a different path (<c>OrderExecutionCoordinator.ApplyOrderUpdate</c>).</summary>
public sealed record ExchangeOrderFill(Price Price, Quantity Quantity, decimal Commission, Asset CommissionAsset);
