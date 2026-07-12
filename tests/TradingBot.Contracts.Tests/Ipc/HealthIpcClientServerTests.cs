using TradingBot.Contracts.Ipc;

namespace TradingBot.Contracts.Tests.Ipc;

/// <summary>
/// Integration tests against a real named pipe on this machine
/// (docs_governance/06_Test_Strategy.md: "integration" tests) — same spirit as
/// TradingBot.Infrastructure.Tests' real-DPAPI vault tests. Each test uses its own unique pipe
/// name (like the DPAPI vault tests use their own isolated temp directory) so tests never
/// collide on shared OS-level pipe state.
/// </summary>
public sealed class HealthIpcClientServerTests
{
    private static string UniquePipeName() => $"TradingBotTests.{Guid.NewGuid():N}";

    private static HealthStatusResponse SampleResponse() => new()
    {
        BotState = "Running",
        IsHealthy = true,
        UptimeSeconds = 123.4,
        ProcessId = Environment.ProcessId,
        RecoveredFromUncleanShutdown = false,
        ServiceVersion = "1.0.0-test",
        TimestampUtc = DateTimeOffset.UtcNow,
        CorrelationId = Guid.NewGuid(),
        IsLive = true,
        IsReady = true,
        ReadinessChecks = [],
        CpuUsagePercent = 1.5,
        WorkingSetBytes = 100_000_000,
        DiskFreeBytes = 10_000_000_000,
        DiskTotalBytes = 500_000_000_000,
    };

    [Fact]
    public async Task ClientAndServer_RoundTripAHealthRequest()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        HealthStatusResponse expected = SampleResponse();
        var server = new HealthIpcServer((_, _) => Task.FromResult(expected), pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new HealthIpcClient(pipeName);
        HealthStatusResponse actual = await client.GetHealthStatusAsync(TimeSpan.FromSeconds(5), CancellationToken.None);

        // BeEquivalentTo (not Be): the record's default equality does reference, not element-wise,
        // comparison for the ReadinessChecks list property, so two structurally identical but
        // separately-instantiated responses (one built in-test, one round-tripped through JSON)
        // would otherwise never compare equal.
        actual.Should().BeEquivalentTo(expected);
        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task Client_WithNoServerListening_TimesOut()
    {
        var client = new HealthIpcClient(UniquePipeName());

        Func<Task> act = () => client.GetHealthStatusAsync(TimeSpan.FromMilliseconds(200), CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task Server_HandlerThrows_DoesNotCrashTheAcceptLoop_AndReportsViaCallback()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        var reportedErrors = new List<Exception>();
        var server = new HealthIpcServer(
            (_, _) => throw new InvalidOperationException("simulated handler failure"),
            ex => reportedErrors.Add(ex),
            pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new HealthIpcClient(pipeName);
        Func<Task> act = () => client.GetHealthStatusAsync(TimeSpan.FromSeconds(2), CancellationToken.None);
        await act.Should().ThrowAsync<Exception>(); // connection closes without a response

        // Give the accept loop a moment to log the error and loop back to accept the next connection.
        await Task.Delay(TimeSpan.FromMilliseconds(200));
        reportedErrors.Should().NotBeEmpty();

        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task Server_AcceptLoopSurvivesAHandlerFailure_AndServesTheNextClient()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        bool failFirstCall = true;
        var server = new HealthIpcServer(
            (_, _) =>
            {
                if (failFirstCall)
                {
                    failFirstCall = false;
                    throw new InvalidOperationException("simulated handler failure");
                }

                return Task.FromResult(SampleResponse());
            },
            pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new HealthIpcClient(pipeName);
        Func<Task> failingCall = () => client.GetHealthStatusAsync(TimeSpan.FromSeconds(2), CancellationToken.None);
        await failingCall.Should().ThrowAsync<Exception>();

        HealthStatusResponse response = await client.GetHealthStatusAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
        response.BotState.Should().Be("Running");

        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task Server_HandlesSequentialClientsOneAfterAnother()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        int callCount = 0;
        var server = new HealthIpcServer(
            (_, _) =>
            {
                Interlocked.Increment(ref callCount);
                return Task.FromResult(SampleResponse());
            },
            pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new HealthIpcClient(pipeName);

        for (int i = 0; i < 5; i++)
        {
            await client.GetHealthStatusAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
        }

        callCount.Should().Be(5);
        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task Server_HandlesConcurrentClients()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        var server = new HealthIpcServer((_, _) => Task.FromResult(SampleResponse()), pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var clients = Enumerable.Range(0, 10)
            .Select(_ => new HealthIpcClient(pipeName).GetHealthStatusAsync(TimeSpan.FromSeconds(10), CancellationToken.None));
        HealthStatusResponse[] responses = await Task.WhenAll(clients);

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
