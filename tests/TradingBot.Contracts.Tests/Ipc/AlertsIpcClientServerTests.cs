using TradingBot.Contracts.Ipc;

namespace TradingBot.Contracts.Tests.Ipc;

/// <summary>Integration tests against a real named pipe — same shape and rationale as
/// <see cref="HealthIpcClientServerTests"/>, covering the essential transport behaviors for the
/// alerts/reports channel.</summary>
public sealed class AlertsIpcClientServerTests
{
    private static string UniquePipeName() => $"TradingBotTests.{Guid.NewGuid():N}";

    private static AlertsResponse SampleAlertsResponse() => new()
    {
        Success = true,
        Alerts =
        [
            new AlertDto
            {
                Id = Guid.NewGuid(), Severity = "Critical", Category = "TradeControl", Title = "Emergency stop triggered",
                Message = "Test.", OccurredAtUtc = DateTimeOffset.UtcNow,
            },
        ],
    };

    [Fact]
    public async Task ClientAndServer_RoundTripAGetRecentAlertsRequest()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        AlertsResponse expected = SampleAlertsResponse();
        var server = new AlertsIpcServer((_, _) => Task.FromResult(expected), pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new AlertsIpcClient(pipeName);
        AlertsResponse actual = await client.SendAsync(
            new AlertsRequest { Operation = "GetRecentAlerts" }, TimeSpan.FromSeconds(5), CancellationToken.None);

        actual.Should().BeEquivalentTo(expected);
        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task ClientAndServer_RoundTripAGenerateReportRequest_WhenUnavailable()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        var expected = new AlertsResponse { Success = true, ReportAvailable = false, ReportUnavailableReason = "No live trade history yet." };
        var server = new AlertsIpcServer((_, _) => Task.FromResult(expected), pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new AlertsIpcClient(pipeName);
        AlertsResponse actual = await client.SendAsync(
            new AlertsRequest { Operation = "GenerateReport" }, TimeSpan.FromSeconds(5), CancellationToken.None);

        actual.Should().BeEquivalentTo(expected);
        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task Client_WithNoServerListening_TimesOut()
    {
        var client = new AlertsIpcClient(UniquePipeName());

        Func<Task> act = () => client.SendAsync(
            new AlertsRequest { Operation = "GetRecentAlerts" }, TimeSpan.FromMilliseconds(200), CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task Server_RejectsAnUnknownOperation_ReturnsFailureNotAThrow()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        var server = new AlertsIpcServer(
            (_, _) => Task.FromResult(new AlertsResponse { Success = false, ErrorMessage = "Unknown operation 'Bogus'." }),
            pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new AlertsIpcClient(pipeName);
        AlertsResponse response = await client.SendAsync(
            new AlertsRequest { Operation = "Bogus" }, TimeSpan.FromSeconds(5), CancellationToken.None);

        response.Success.Should().BeFalse();
        response.ErrorMessage.Should().Be("Unknown operation 'Bogus'.");

        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task Server_HandlesConcurrentClients()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        var server = new AlertsIpcServer((_, _) => Task.FromResult(SampleAlertsResponse()), pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var clients = Enumerable.Range(0, 10).Select(_ => new AlertsIpcClient(pipeName).SendAsync(
            new AlertsRequest { Operation = "GetRecentAlerts" }, TimeSpan.FromSeconds(10), CancellationToken.None));
        AlertsResponse[] responses = await Task.WhenAll(clients);

        responses.Should().OnlyContain(r => r.Success);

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
