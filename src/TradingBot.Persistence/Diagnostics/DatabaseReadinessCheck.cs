using Microsoft.EntityFrameworkCore;
using TradingBot.Application.Diagnostics;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Persistence.Diagnostics;

/// <summary>
/// Verifies the SQLite database is actually reachable — "database ... failure" is one of the
/// explicit pause/halt triggers in docs_governance/09_Operational_Safety_Policy.md, so this must
/// report Unhealthy rather than throw if the connection attempt fails for any reason (a locked
/// file, a missing database, a permissions problem).
/// </summary>
public sealed class DatabaseReadinessCheck(IDbContextFactory<TradingBotDbContext> contextFactory) : IReadinessCheck
{
    private const string CheckName = "Database";

    public async Task<ReadinessCheckResult> CheckAsync(Instant now, CancellationToken cancellationToken)
    {
        try
        {
            await using TradingBotDbContext context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            bool canConnect = await context.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false);

            return canConnect
                ? ReadinessCheckResult.Create(CheckName, ReadinessStatus.Healthy, "Database connection succeeded.", now)
                : ReadinessCheckResult.Create(CheckName, ReadinessStatus.Unhealthy, "Database connection attempt returned false.", now);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ReadinessCheckResult.Create(CheckName, ReadinessStatus.Unhealthy, $"Database connection failed: {ex.Message}", now);
        }
    }
}
