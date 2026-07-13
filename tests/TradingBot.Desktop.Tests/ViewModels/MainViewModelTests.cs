using System.IO;
using TradingBot.Contracts.Ipc;
using TradingBot.Desktop.ViewModels;

namespace TradingBot.Desktop.Tests.ViewModels;

public sealed class MainViewModelTests
{
    private static HealthStatusResponse SampleHealthResponse() => new()
    {
        BotState = "Running",
        IsHealthy = true,
        UptimeSeconds = 42.0,
        ProcessId = 1234,
        RecoveredFromUncleanShutdown = false,
        ServiceVersion = "1.0.0",
        TimestampUtc = DateTimeOffset.UtcNow,
        CorrelationId = Guid.NewGuid(),
        IsLive = true,
        IsReady = true,
        ReadinessChecks = [],
        CpuUsagePercent = 2.5,
        WorkingSetBytes = 50_000_000,
        DiskFreeBytes = 20_000_000_000,
        DiskTotalBytes = 500_000_000_000,
    };

    private static DashboardSnapshotResponse SampleDashboardResponse(
        bool balancesAvailable = true, bool scannerAvailable = true, IReadOnlyList<ScannerEntryDto>? scanner = null) => new()
    {
        BotState = "Running",
        OperatingMode = "Simulation",
        UptimeSeconds = 42.0,
        IsLive = true,
        IsReady = true,
        TimestampUtc = DateTimeOffset.UtcNow,
        CorrelationId = Guid.NewGuid(),
        BalancesAvailable = balancesAvailable,
        BalancesUnavailableReason = balancesAvailable ? null : "Binance API credentials are not configured.",
        Balances = balancesAvailable ? [new BalanceDto { Asset = "USDT", Free = 1000m, Locked = 0m }] : [],
        ExposureAvailable = false,
        ExposureUnavailableReason = "No live orchestration loop is running yet.",
        PnlAvailable = false,
        PnlUnavailableReason = "No live orchestration loop is running yet.",
        ScannerAvailable = scannerAvailable,
        ScannerUnavailableReason = scannerAvailable ? null : "Symbol fetch failed.",
        Scanner = scanner ?? (scannerAvailable ? [new ScannerEntryDto
        {
            Symbol = "BTCUSDT", LastPrice = 50000m, PriceChangePercent = 1.5m, VolumeSum = 100m,
            LastCandleAgeSeconds = 10, IsStale = false,
        }] : []),
        DataQualityAvailable = scannerAvailable,
        DataQualityUnavailableReason = scannerAvailable ? null : "Symbol fetch failed.",
        RegimeAvailable = false,
        RegimeUnavailableReason = "Regime classification needs an indicator-evidence pipeline not yet wired into the Service.",
        SignalsAvailable = false,
        SignalsUnavailableReason = "Signal scoring needs the signal registry wired to a live evaluation loop not yet running.",
        RejectedOpportunitiesAvailable = false,
        RejectedOpportunitiesUnavailableReason = "No live orchestration loop is running yet.",
        BreakersAvailable = false,
        BreakersUnavailableReason = "No live orchestration loop is running yet.",
    };

    private static MainViewModel BuildSut(
        FakeHealthIpcClient? healthClient = null, FakeDashboardIpcClient? dashboardClient = null) =>
        new(
            healthClient ?? new FakeHealthIpcClient { ResponseToReturn = SampleHealthResponse() },
            dashboardClient ?? new FakeDashboardIpcClient { ResponseToReturn = SampleDashboardResponse() },
            TimeProvider.System);

    // ---- Normal path ----

    [Fact]
    public void Construct_StartsNotConnected()
    {
        MainViewModel sut = BuildSut();

        sut.ConnectionStatus.Should().Be("Not connected");
        sut.BotState.Should().BeNull();
        sut.BalancesStatus.Should().Be("Not fetched yet");
    }

    [Fact]
    public async Task RefreshAsync_OnSuccess_PopulatesHealthFieldsFromResponse()
    {
        var healthClient = new FakeHealthIpcClient { ResponseToReturn = SampleHealthResponse() };
        MainViewModel sut = BuildSut(healthClient: healthClient);

        await sut.RefreshAsync();

        sut.ConnectionStatus.Should().Be("Connected");
        sut.BotState.Should().Be("Running");
        sut.IsHealthy.Should().BeTrue();
        sut.RecoveredFromUncleanShutdown.Should().BeFalse();
        sut.LastUpdatedUtc.Should().NotBeNull();
        sut.IsLive.Should().BeTrue();
        sut.IsReady.Should().BeTrue();
        sut.CpuUsagePercent.Should().Be(2.5);
        sut.WorkingSetBytes.Should().Be(50_000_000);
        sut.DiskFreeBytes.Should().Be(20_000_000_000);
    }

    [Fact]
    public async Task RefreshAsync_OnSuccess_PopulatesDashboardFieldsFromResponse()
    {
        var dashboardClient = new FakeDashboardIpcClient { ResponseToReturn = SampleDashboardResponse() };
        MainViewModel sut = BuildSut(dashboardClient: dashboardClient);

        await sut.RefreshAsync();

        sut.OperatingMode.Should().Be("Simulation");
        sut.BalancesStatus.Should().Be("Available");
        sut.Balances.Should().ContainSingle(b => b.Asset == "USDT" && b.Free == 1000m);
        sut.ScannerStatus.Should().Be("Available");
        sut.Scanner.Should().ContainSingle(s => s.Symbol == "BTCUSDT");
        sut.DataQualityStatus.Should().Be("Available");
    }

    // ---- Boundary: available but empty (no symbols configured / no credentials) ----

    [Fact]
    public async Task RefreshAsync_ScannerAvailableButEmpty_ReportsConfiguredEmptyState()
    {
        var dashboardClient = new FakeDashboardIpcClient
        {
            ResponseToReturn = SampleDashboardResponse(scannerAvailable: true, scanner: []),
        };
        MainViewModel sut = BuildSut(dashboardClient: dashboardClient);

        await sut.RefreshAsync();

        sut.ScannerStatus.Should().Be("Available (no symbols configured)");
        sut.Scanner.Should().BeEmpty();
    }

    [Fact]
    public async Task RefreshAsync_BalancesUnavailable_ReportsReason()
    {
        var dashboardClient = new FakeDashboardIpcClient { ResponseToReturn = SampleDashboardResponse(balancesAvailable: false) };
        MainViewModel sut = BuildSut(dashboardClient: dashboardClient);

        await sut.RefreshAsync();

        sut.BalancesStatus.Should().Be("Unavailable: Binance API credentials are not configured.");
        sut.Balances.Should().BeEmpty();
    }

    [Fact]
    public async Task RefreshAsync_AlwaysUnavailablePanels_ReportTheirReasons()
    {
        MainViewModel sut = BuildSut();

        await sut.RefreshAsync();

        sut.ExposureStatus.Should().StartWith("Unavailable:");
        sut.PnlStatus.Should().StartWith("Unavailable:");
        sut.RegimeStatus.Should().StartWith("Unavailable:");
        sut.SignalsStatus.Should().StartWith("Unavailable:");
        sut.RejectedOpportunitiesStatus.Should().StartWith("Unavailable:");
        sut.BreakersStatus.Should().StartWith("Unavailable:");
    }

    // ---- Failure: recoverable connection errors on either channel ----

    [Theory]
    [MemberData(nameof(RecoverableExceptions))]
    public async Task RefreshAsync_OnRecoverableHealthConnectionFailure_SetsDisconnectedStatus(Exception exception)
    {
        var healthClient = new FakeHealthIpcClient { ExceptionToThrow = exception };
        MainViewModel sut = BuildSut(healthClient: healthClient);

        await sut.RefreshAsync();

        sut.ConnectionStatus.Should().StartWith("Disconnected");
        sut.BotState.Should().BeNull();
        sut.IsHealthy.Should().BeNull();
        sut.IsLive.Should().BeNull();
        sut.IsReady.Should().BeNull();
        sut.CpuUsagePercent.Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(RecoverableExceptions))]
    public async Task RefreshAsync_OnRecoverableDashboardConnectionFailure_SetsDisconnectedDashboardState(Exception exception)
    {
        var dashboardClient = new FakeDashboardIpcClient { ExceptionToThrow = exception };
        MainViewModel sut = BuildSut(dashboardClient: dashboardClient);

        await sut.RefreshAsync();

        // The health channel is independent and must not be affected by the dashboard channel failing.
        sut.ConnectionStatus.Should().Be("Connected");
        sut.OperatingMode.Should().BeNull();
        sut.BalancesStatus.Should().Be("Disconnected from Service");
        sut.Balances.Should().BeEmpty();
        sut.ScannerStatus.Should().Be("Disconnected from Service");
    }

    public static TheoryData<Exception> RecoverableExceptions() => new()
    {
        new TimeoutException("timed out"),
        new IOException("pipe broken"),
        new UnauthorizedAccessException("access denied"),
    };

    [Fact]
    public async Task RefreshAsync_OnUnexpectedHealthException_PropagatesRatherThanSwallowing()
    {
        var healthClient = new FakeHealthIpcClient { ExceptionToThrow = new InvalidOperationException("unexpected") };
        MainViewModel sut = BuildSut(healthClient: healthClient);

        Func<Task> act = sut.RefreshAsync;

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task RefreshAsync_OnUnexpectedDashboardException_PropagatesRatherThanSwallowing()
    {
        var dashboardClient = new FakeDashboardIpcClient { ExceptionToThrow = new InvalidOperationException("unexpected") };
        MainViewModel sut = BuildSut(dashboardClient: dashboardClient);

        Func<Task> act = sut.RefreshAsync;

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    // ---- Recovery: repeated refreshes each query both channels ----

    [Fact]
    public async Task RefreshAsync_CalledTwice_QueriesBothClientsEachTime()
    {
        var healthClient = new FakeHealthIpcClient { ResponseToReturn = SampleHealthResponse() };
        var dashboardClient = new FakeDashboardIpcClient { ResponseToReturn = SampleDashboardResponse() };
        MainViewModel sut = BuildSut(healthClient, dashboardClient);

        await sut.RefreshAsync();
        await sut.RefreshAsync();

        healthClient.CallCount.Should().Be(2);
        dashboardClient.CallCount.Should().Be(2);
    }

    [Fact]
    public void RefreshCommand_IsBoundToRefreshAsync()
    {
        MainViewModel sut = BuildSut();

        sut.RefreshCommand.CanExecute(null).Should().BeTrue();
    }
}
