using TradingBot.Application.Account;
using TradingBot.Application.Configuration;
using TradingBot.Application.Diagnostics;
using TradingBot.Application.Exchange;
using TradingBot.Application.MarketData;
using TradingBot.Domain.Account;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Candles;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Dashboard;

/// <summary>
/// Composes one <see cref="DashboardSnapshot"/> per request from every port the Service already
/// has wired: <see cref="BotStateMachine"/>/<see cref="HeartbeatTracker"/>/
/// <see cref="ReadinessService"/> for overview and health (already real since stage 07/08),
/// <see cref="IAccountClient"/> for balances, <see cref="PolicyEngine"/> for the operating mode
/// and the scanner's symbol watchlist, and <see cref="IKlineHistoryClient"/> for the scanner's
/// real, on-demand candle fetch. Kept out of the IPC transport layer entirely — this class has
/// no idea it will eventually be called over a named pipe, the same separation
/// <c>IpcHealthHostedService</c> already keeps from <see cref="ReadinessService"/>.
/// </summary>
public sealed class DashboardSnapshotService(
    BotStateMachine botStateMachine,
    HeartbeatTracker heartbeatTracker,
    ReadinessService readinessService,
    PolicyEngine policyEngine,
    IAccountClient accountClient,
    IKlineHistoryClient klineHistoryClient,
    StartupMarker startupMarker,
    TimeProvider timeProvider)
{
    private static readonly TimeSpan LivenessStaleAfter = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan StaleCandleThreshold = TimeSpan.FromMinutes(5);
    private const int ScannerCandleWindow = 20;

    public async Task<DashboardSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset nowOffset = timeProvider.GetUtcNow();
        Instant now = Instant.FromUtc(nowOffset);

        EffectivePolicy policy = policyEngine.Current;
        LivenessStatus liveness = heartbeatTracker.GetLiveness(now, LivenessStaleAfter);
        ReadinessReport readiness = await readinessService.GetReadinessAsync(cancellationToken).ConfigureAwait(false);

        (bool balancesAvailable, string? balancesReason, IReadOnlyList<AccountBalance> balances) =
            await GetBalancesAsync(cancellationToken).ConfigureAwait(false);

        (bool scannerAvailable, string? scannerReason, IReadOnlyList<ScannerSnapshotEntry> scanner) =
            await GetScannerAsync(policy.Policy.AllowedSymbols, now, cancellationToken).ConfigureAwait(false);

        return new DashboardSnapshot(
            botStateMachine.State,
            policy.Policy.OperatingMode,
            liveness.IsLive,
            readiness.IsReady,
            (nowOffset - startupMarker.StartedAtUtc.Value).TotalSeconds,
            balancesAvailable,
            balancesReason,
            balances,
            scannerAvailable,
            scannerReason,
            scanner);
    }

    private async Task<(bool Available, string? Reason, IReadOnlyList<AccountBalance> Balances)> GetBalancesAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            AccountSnapshot snapshot = await accountClient.GetAccountSnapshotAsync(cancellationToken).ConfigureAwait(false);
            return (true, null, snapshot.Balances);
        }
        catch (AccountCredentialsNotConfiguredException ex)
        {
            return (false, ex.Message, []);
        }
        catch (ExchangeRequestException ex)
        {
            return (false, $"Balance query failed: {ex.Message}", []);
        }
    }

    /// <summary>An empty watchlist is a genuinely different state from a failed fetch — the
    /// scanner mechanism works, nothing is configured yet — so it still reports <c>Available =
    /// true</c> with an empty list rather than <c>false</c>.</summary>
    private async Task<(bool Available, string? Reason, IReadOnlyList<ScannerSnapshotEntry> Entries)> GetScannerAsync(
        IReadOnlyList<Symbol> symbols, Instant now, CancellationToken cancellationToken)
    {
        if (symbols.Count == 0)
        {
            return (true, null, []);
        }

        var entries = new List<ScannerSnapshotEntry>();

        foreach (Symbol symbol in symbols)
        {
            IReadOnlyList<Candle> candles;

            try
            {
                candles = await klineHistoryClient
                    .GetHistoricalCandlesAsync(symbol, KlineInterval.OneMinute, ScannerCandleWindow, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (ExchangeRequestException)
            {
                // One symbol's fetch failing must not blank out every other symbol's real data.
                continue;
            }

            if (candles.Count == 0)
            {
                continue;
            }

            Candle first = candles[0];
            Candle last = candles[^1];
            decimal changePercent = first.Close == 0m ? 0m : (last.Close - first.Close) / first.Close * 100m;
            decimal volumeSum = candles.Sum(c => c.Volume);
            TimeSpan age = now.Value - last.CloseTimeUtc.Value;

            entries.Add(new ScannerSnapshotEntry(symbol, last.Close, changePercent, volumeSum, age, age > StaleCandleThreshold));
        }

        return (true, null, entries);
    }
}
