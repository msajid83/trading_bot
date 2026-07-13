using TradingBot.Contracts.Ipc;

namespace TradingBot.Contracts.Tests.Ipc;

/// <summary>Integration tests against a real named pipe — same shape and rationale as
/// <see cref="HealthIpcClientServerTests"/>, covering the same essential transport behaviors
/// for the dashboard channel rather than duplicating every scenario twice.</summary>
public sealed class DashboardIpcClientServerTests
{
    private static string UniquePipeName() => $"TradingBotTests.{Guid.NewGuid():N}";

    private static DashboardSnapshotResponse SampleResponse() => new()
    {
        BotState = "Running",
        OperatingMode = "Simulation",
        UptimeSeconds = 123.4,
        IsLive = true,
        IsReady = true,
        TimestampUtc = DateTimeOffset.UtcNow,
        CorrelationId = Guid.NewGuid(),
        BalancesAvailable = true,
        Balances = [new BalanceDto { Asset = "USDT", Free = 1000m, Locked = 0m }],
        ExposureAvailable = false,
        ExposureUnavailableReason = "No live orchestration loop is running yet.",
        PnlAvailable = false,
        PnlUnavailableReason = "No live orchestration loop is running yet.",
        ScannerAvailable = true,
        Scanner = [new ScannerEntryDto
        {
            Symbol = "BTCUSDT", LastPrice = 50000m, PriceChangePercent = 1.5m, VolumeSum = 10m, LastCandleAgeSeconds = 5, IsStale = false,
        }],
        DataQualityAvailable = true,
        RegimeAvailable = false,
        RegimeUnavailableReason = "Regime classification needs an indicator-evidence pipeline not yet wired into the Service.",
        SignalsAvailable = false,
        SignalsUnavailableReason = "Signal scoring needs the signal registry wired to a live evaluation loop not yet running.",
        RejectedOpportunitiesAvailable = false,
        RejectedOpportunitiesUnavailableReason = "No live orchestration loop is running yet.",
        BreakersAvailable = false,
        BreakersUnavailableReason = "No live orchestration loop is running yet.",
    };

    [Fact]
    public async Task ClientAndServer_RoundTripADashboardRequest()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        DashboardSnapshotResponse expected = SampleResponse();
        var server = new DashboardIpcServer((_, _) => Task.FromResult(expected), pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new DashboardIpcClient(pipeName);
        DashboardSnapshotResponse actual = await client.GetDashboardSnapshotAsync(TimeSpan.FromSeconds(5), CancellationToken.None);

        actual.Should().BeEquivalentTo(expected);
        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task Client_WithNoServerListening_TimesOut()
    {
        var client = new DashboardIpcClient(UniquePipeName());

        Func<Task> act = () => client.GetDashboardSnapshotAsync(TimeSpan.FromMilliseconds(200), CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task Server_HandlerThrows_DoesNotCrashTheAcceptLoop_AndReportsViaCallback()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        var reportedErrors = new List<Exception>();
        var server = new DashboardIpcServer(
            (_, _) => throw new InvalidOperationException("simulated handler failure"),
            ex => reportedErrors.Add(ex),
            pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new DashboardIpcClient(pipeName);
        Func<Task> act = () => client.GetDashboardSnapshotAsync(TimeSpan.FromSeconds(2), CancellationToken.None);
        await act.Should().ThrowAsync<Exception>();

        await Task.Delay(TimeSpan.FromMilliseconds(200));
        reportedErrors.Should().NotBeEmpty();

        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task Server_HandlesConcurrentClients()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        var server = new DashboardIpcServer((_, _) => Task.FromResult(SampleResponse()), pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var clients = Enumerable.Range(0, 10)
            .Select(_ => new DashboardIpcClient(pipeName).GetDashboardSnapshotAsync(TimeSpan.FromSeconds(10), CancellationToken.None));
        DashboardSnapshotResponse[] responses = await Task.WhenAll(clients);

        responses.Should().OnlyContain(r => r.BotState == "Running");

        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    private static async Task AwaitServerShutdownAsync(Task serverTask)
    {
        try
        {
            await serverTask;
        }
        catch (OperationCanceledException)
        {
            // Expected: cancelling the server's token unblocks WaitForConnectionAsync.
        }
    }
}
