using TradingBot.Application.Account;
using TradingBot.Application.Configuration;
using TradingBot.Application.Dashboard;
using TradingBot.Application.Diagnostics;
using TradingBot.Domain.Account;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Candles;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.MarketData;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.Dashboard;

/// <summary>Coverage for <see cref="DashboardSnapshotService"/>.</summary>
public sealed class DashboardSnapshotServiceTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");
    private static readonly Symbol EthUsdt = Symbol.Create("ETHUSDT");
    private static readonly Asset Usdt = Asset.Create("USDT");

    private static Instant At(int minute) => Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    private static Candle Bar(int minute, decimal close, decimal volume = 10m) =>
        Candle.Create(BtcUsdt, KlineInterval.OneMinute, At(minute), At(minute + 1), close, close, close, close, volume, close * volume, 1, true);

    private static PolicyEngine BuildPolicyEngine(IReadOnlyList<Symbol> allowedSymbols)
    {
        var engine = new PolicyEngine(SafetyCeilings.Default, OperatingMode.Simulation, At(0));
        engine.ApplyUserOverride(new PolicyOverride { AllowedSymbols = allowedSymbols }, "test", "watchlist setup", At(0));
        return engine;
    }

    /// <summary>A frozen clock rather than <c>TimeProvider.System</c> — the test candle fixtures
    /// are timestamped relative to a fixed 2026-01-01 base, so freshness/staleness assertions
    /// need "now" pinned to that same base to be meaningful, not accidentally always-stale
    /// relative to the real wall clock.</summary>
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static DashboardSnapshotService BuildSut(
        IReadOnlyList<Symbol>? allowedSymbols = null, FakeAccountClient? accountClient = null, FakeKlineHistoryClient? klineClient = null,
        Instant? now = null)
    {
        var botStateMachine = BotStateMachine.CreateInitializing(At(0));
        botStateMachine.MarkRunning(At(0));
        var heartbeatTracker = new HeartbeatTracker();
        heartbeatTracker.RecordHeartbeat(At(0));
        var readinessService = new ReadinessService([], TimeProvider.System);
        PolicyEngine policyEngine = BuildPolicyEngine(allowedSymbols ?? []);
        StartupMarker startupMarker = StartupMarker.CreateForStartup(At(0), "1.0.0-test");
        TimeProvider timeProvider = new FixedTimeProvider((now ?? At(0)).Value);

        return new DashboardSnapshotService(
            botStateMachine, heartbeatTracker, readinessService, policyEngine,
            accountClient ?? new FakeAccountClient(), klineClient ?? new FakeKlineHistoryClient(), startupMarker, timeProvider);
    }

    // ---- Normal: balances and scanner both available ----

    [Fact]
    public async Task GetSnapshotAsync_CredentialsConfiguredAndSymbolsWatched_PopulatesBalancesAndScanner()
    {
        AccountSnapshot snapshot = AccountSnapshot.Create(
            AccountPermissions.Create(true, false, true, []), [AccountBalance.Create(Usdt, free: 1000m, locked: 0m)], 0.001m, 0.001m, At(0));
        var accountClient = new FakeAccountClient { SnapshotToReturn = snapshot };
        var klineClient = new FakeKlineHistoryClient();
        klineClient.CandlesBySymbol[BtcUsdt.Value] = [Bar(0, 100m), Bar(1, 110m)];

        DashboardSnapshotService sut = BuildSut([BtcUsdt], accountClient, klineClient, now: At(2));

        DashboardSnapshot result = await sut.GetSnapshotAsync(CancellationToken.None);

        result.BalancesAvailable.Should().BeTrue();
        result.Balances.Should().ContainSingle(b => b.Asset.Value == "USDT" && b.Free == 1000m);
        result.ScannerAvailable.Should().BeTrue();
        result.Scanner.Should().ContainSingle();
        result.Scanner[0].Symbol.Should().Be(BtcUsdt);
        result.Scanner[0].LastPrice.Should().Be(110m);
        result.Scanner[0].PriceChangePercent.Should().Be(10m, "close moved from 100 to 110: +10%");
        result.OperatingMode.Should().Be(OperatingMode.Simulation);
        result.BotState.Should().Be(BotOperationalState.Running);
    }

    // ---- Boundary: empty watchlist is available but empty, not unavailable ----

    [Fact]
    public async Task GetSnapshotAsync_NoSymbolsConfigured_ScannerAvailableButEmpty()
    {
        DashboardSnapshotService sut = BuildSut([]);

        DashboardSnapshot result = await sut.GetSnapshotAsync(CancellationToken.None);

        result.ScannerAvailable.Should().BeTrue();
        result.ScannerUnavailableReason.Should().BeNull();
        result.Scanner.Should().BeEmpty();
    }

    // ---- Boundary: one symbol fails, others still populate ----

    [Fact]
    public async Task GetSnapshotAsync_OneSymbolFetchFails_OthersStillPopulate()
    {
        var klineClient = new FakeKlineHistoryClient();
        klineClient.CandlesBySymbol[BtcUsdt.Value] = [Bar(0, 100m)];
        klineClient.FailingSymbols.Add(EthUsdt.Value);

        DashboardSnapshotService sut = BuildSut([BtcUsdt, EthUsdt], klineClient: klineClient, now: At(1));

        DashboardSnapshot result = await sut.GetSnapshotAsync(CancellationToken.None);

        result.ScannerAvailable.Should().BeTrue();
        result.Scanner.Should().ContainSingle(s => s.Symbol == BtcUsdt);
    }

    // ---- Failure: credentials not configured ----

    [Fact]
    public async Task GetSnapshotAsync_CredentialsNotConfigured_BalancesUnavailableWithReason()
    {
        var accountClient = new FakeAccountClient { ExceptionToThrow = new AccountCredentialsNotConfiguredException() };

        DashboardSnapshotService sut = BuildSut(accountClient: accountClient);

        DashboardSnapshot result = await sut.GetSnapshotAsync(CancellationToken.None);

        result.BalancesAvailable.Should().BeFalse();
        result.BalancesUnavailableReason.Should().NotBeNullOrWhiteSpace();
        result.Balances.Should().BeEmpty();
    }

    // ---- Data quality: a stale candle is flagged ----

    [Fact]
    public async Task GetSnapshotAsync_StaleCandleFetched_FlaggedAsStale()
    {
        var klineClient = new FakeKlineHistoryClient();
        // Candle closed 10 minutes ago, evaluated "now" (At(0)) — but candles are timestamped
        // relative to the fixed 2026-01-01 base, so use a candle far in the "past" relative to now.
        klineClient.CandlesBySymbol[BtcUsdt.Value] = [Bar(-10, 100m)];

        DashboardSnapshotService sut = BuildSut([BtcUsdt], klineClient: klineClient);

        DashboardSnapshot result = await sut.GetSnapshotAsync(CancellationToken.None);

        result.Scanner.Should().ContainSingle().Which.IsStale.Should().BeTrue();
    }

    // ---- Concurrency ----

    [Fact]
    public async Task GetSnapshotAsync_ManyParallelCalls_AllSucceedConsistently()
    {
        var klineClient = new FakeKlineHistoryClient();
        klineClient.CandlesBySymbol[BtcUsdt.Value] = [Bar(0, 100m)];
        DashboardSnapshotService sut = BuildSut([BtcUsdt], klineClient: klineClient, now: At(1));

        var tasks = Enumerable.Range(0, 20).Select(_ => sut.GetSnapshotAsync(CancellationToken.None));
        DashboardSnapshot[] results = await Task.WhenAll(tasks);

        results.Should().OnlyContain(r => r.ScannerAvailable && r.Scanner.Count == 1);
    }
}
