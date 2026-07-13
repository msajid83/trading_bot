using TradingBot.Application.Account;
using TradingBot.Domain.Account;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.Dashboard;

internal sealed class FakeAccountClient : IAccountClient
{
    private static readonly Instant DefaultUpdateTime = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    /// <summary>Defaults to a valid, empty snapshot rather than requiring every test that doesn't
    /// care about balances to configure one explicitly — only <see cref="ExceptionToThrow"/> needs
    /// opting into for tests that specifically exercise the unavailable path.</summary>
    public AccountSnapshot SnapshotToReturn { get; set; } =
        AccountSnapshot.Create(AccountPermissions.Create(true, false, true, []), [], 0m, 0m, DefaultUpdateTime);

    public Exception? ExceptionToThrow { get; set; }

    public Task<AccountSnapshot> GetAccountSnapshotAsync(CancellationToken cancellationToken)
    {
        if (ExceptionToThrow is not null)
        {
            throw ExceptionToThrow;
        }

        return Task.FromResult(SnapshotToReturn);
    }

    public Task<IReadOnlyList<OrderRecord>> GetOpenOrdersAsync(Symbol? symbol, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Not used by DashboardSnapshotService.");

    public Task<IReadOnlyList<OrderRecord>> GetOrderHistoryAsync(Symbol symbol, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Not used by DashboardSnapshotService.");

    public Task<IReadOnlyList<TradeRecord>> GetTradeHistoryAsync(Symbol symbol, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Not used by DashboardSnapshotService.");
}
