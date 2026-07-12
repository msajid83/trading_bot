using TradingBot.Application.Account;
using TradingBot.Domain.Account;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Infrastructure.Tests.Binance;

internal sealed class FakeAccountClient : IAccountClient
{
    public AccountSnapshot? SnapshotToReturn { get; set; }

    public Exception? ExceptionToThrow { get; set; }

    public Task<AccountSnapshot> GetAccountSnapshotAsync(CancellationToken cancellationToken)
    {
        if (ExceptionToThrow is not null)
        {
            throw ExceptionToThrow;
        }

        return Task.FromResult(SnapshotToReturn ?? throw new InvalidOperationException("No snapshot configured."));
    }

    public Task<IReadOnlyList<OrderRecord>> GetOpenOrdersAsync(Symbol? symbol, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Not used by these tests.");

    public Task<IReadOnlyList<OrderRecord>> GetOrderHistoryAsync(Symbol symbol, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Not used by these tests.");

    public Task<IReadOnlyList<TradeRecord>> GetTradeHistoryAsync(Symbol symbol, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Not used by these tests.");
}
