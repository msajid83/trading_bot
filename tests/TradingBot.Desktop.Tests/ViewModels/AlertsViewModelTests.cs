using System.IO;
using TradingBot.Contracts.Ipc;
using TradingBot.Desktop.ViewModels;

namespace TradingBot.Desktop.Tests.ViewModels;

public sealed class AlertsViewModelTests
{
    private static AlertDto SampleAlertDto(Guid? id = null) => new()
    {
        Id = id ?? Guid.NewGuid(), Severity = "Critical", Category = "TradeControl", Title = "Emergency stop triggered",
        Message = "Test.", OccurredAtUtc = DateTimeOffset.UtcNow,
    };

    // ---- Normal ----

    [Fact]
    public void Construct_StartsNotFetched()
    {
        var sut = new AlertsViewModel(new FakeAlertsIpcClient());

        sut.StatusMessage.Should().Be("Not fetched yet");
        sut.Alerts.Should().BeEmpty();
        sut.Report.Should().BeNull();
    }

    [Fact]
    public async Task RefreshAsync_OnSuccess_PopulatesAlerts()
    {
        var client = new FakeAlertsIpcClient
        {
            ResponseToReturn = new AlertsResponse { Success = true, Alerts = [SampleAlertDto()] },
        };
        var sut = new AlertsViewModel(client);

        await sut.RefreshAsync();

        sut.StatusMessage.Should().Be("Success");
        sut.Alerts.Should().ContainSingle();
        client.LastRequest!.Operation.Should().Be("GetRecentAlerts");
    }

    [Fact]
    public async Task GenerateReportAsync_WhenAvailable_PopulatesReport()
    {
        var report = new PerformanceReportDto
        {
            PeriodStartUtc = DateTimeOffset.UtcNow.AddDays(-30), PeriodEndUtc = DateTimeOffset.UtcNow, StartingEquity = 10_000m,
            EndingEquity = 10_500m, TotalTrades = 10, WinningTrades = 6, LosingTrades = 4, WinRate = 0.6m, TotalRealizedPnl = 500m,
            TotalFees = 5m, MaxDrawdownPercent = 0.1m, AverageWin = 100m, AverageLoss = 50m, NetReturnFraction = 0.05m,
        };
        var client = new FakeAlertsIpcClient
        {
            ResponseToReturn = new AlertsResponse { Success = true, ReportAvailable = true, Report = report },
        };
        var sut = new AlertsViewModel(client);

        await sut.GenerateReportAsync();

        sut.Report.Should().Be(report);
        sut.ReportStatus.Should().Be("Report generated.");
        client.LastRequest!.Operation.Should().Be("GenerateReport");
    }

    // ---- Boundary: honest "unavailable" contract ----

    [Fact]
    public async Task GenerateReportAsync_WhenUnavailable_ReportsReasonAndLeavesReportNull()
    {
        var client = new FakeAlertsIpcClient
        {
            ResponseToReturn = new AlertsResponse
            {
                Success = true, ReportAvailable = false, ReportUnavailableReason = "No live trade history yet.",
            },
        };
        var sut = new AlertsViewModel(client);

        await sut.GenerateReportAsync();

        sut.Report.Should().BeNull();
        sut.ReportStatus.Should().Be("No live trade history yet.");
    }

    // ---- Normal: new-alert notification callback ----

    [Fact]
    public async Task RefreshAsync_WithPreviouslyUnseenAlert_InvokesOnNewAlertOnce()
    {
        AlertDto alert = SampleAlertDto();
        var notified = new List<AlertDto>();
        var client = new FakeAlertsIpcClient { ResponseToReturn = new AlertsResponse { Success = true, Alerts = [alert] } };
        var sut = new AlertsViewModel(client, notified.Add);

        await sut.RefreshAsync();

        notified.Should().ContainSingle(a => a.Id == alert.Id);
    }

    [Fact]
    public async Task RefreshAsync_CalledTwiceWithSameAlert_InvokesOnNewAlertOnlyOnce()
    {
        AlertDto alert = SampleAlertDto();
        var notified = new List<AlertDto>();
        var client = new FakeAlertsIpcClient { ResponseToReturn = new AlertsResponse { Success = true, Alerts = [alert] } };
        var sut = new AlertsViewModel(client, notified.Add);

        await sut.RefreshAsync();
        await sut.RefreshAsync();

        notified.Should().ContainSingle("a refresh must never re-toast an alert the operator has already been shown");
    }

    [Fact]
    public async Task RefreshAsync_SecondRefreshWithANewAlert_NotifiesOnlyTheNewOne()
    {
        AlertDto first = SampleAlertDto();
        AlertDto second = SampleAlertDto();
        var notified = new List<AlertDto>();
        var client = new FakeAlertsIpcClient { ResponseToReturn = new AlertsResponse { Success = true, Alerts = [first] } };
        var sut = new AlertsViewModel(client, notified.Add);
        await sut.RefreshAsync();

        client.ResponseToReturn = new AlertsResponse { Success = true, Alerts = [first, second] };
        await sut.RefreshAsync();

        notified.Should().HaveCount(2);
        notified.Should().Contain(a => a.Id == second.Id);
    }

    // ---- Failure: recoverable connection errors ----

    [Theory]
    [MemberData(nameof(RecoverableExceptions))]
    public async Task RefreshAsync_OnRecoverableConnectionFailure_SetsDisconnectedStatus(Exception exception)
    {
        var client = new FakeAlertsIpcClient { ExceptionToThrow = exception };
        var sut = new AlertsViewModel(client);

        await sut.RefreshAsync();

        sut.StatusMessage.Should().StartWith("Disconnected");
    }

    public static TheoryData<Exception> RecoverableExceptions() => new()
    {
        new TimeoutException("timed out"),
        new IOException("pipe broken"),
        new UnauthorizedAccessException("access denied"),
    };

    // ---- Failure: server-side rejection ----

    [Fact]
    public async Task RefreshAsync_ServerRejects_ReportsReason()
    {
        var client = new FakeAlertsIpcClient { ResponseToReturn = new AlertsResponse { Success = false, ErrorMessage = "not authorized" } };
        var sut = new AlertsViewModel(client);

        await sut.RefreshAsync();

        sut.StatusMessage.Should().Be("Rejected: not authorized");
    }

    [Fact]
    public async Task GenerateReportAsync_ServerRejects_ReportsReason()
    {
        var client = new FakeAlertsIpcClient { ResponseToReturn = new AlertsResponse { Success = false, ErrorMessage = "not authorized" } };
        var sut = new AlertsViewModel(client);

        await sut.GenerateReportAsync();

        sut.ReportStatus.Should().Be("Rejected: not authorized");
    }

    // ---- Recovery ----

    [Fact]
    public async Task RefreshAsync_CalledTwice_QueriesTheClientEachTime()
    {
        var client = new FakeAlertsIpcClient { ResponseToReturn = new AlertsResponse { Success = true } };
        var sut = new AlertsViewModel(client);

        await sut.RefreshAsync();
        await sut.RefreshAsync();

        client.CallCount.Should().Be(2);
    }
}
