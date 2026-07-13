using TradingBot.Contracts.Ipc;

namespace TradingBot.Contracts.Tests.Ipc;

/// <summary>Integration tests against a real named pipe — same shape and rationale as
/// <see cref="HealthIpcClientServerTests"/>, covering the essential transport behaviors for the
/// trade-control channel.</summary>
public sealed class TradeControlIpcClientServerTests
{
    private static string UniquePipeName() => $"TradingBotTests.{Guid.NewGuid():N}";

    private static TradeControlResponse SampleResponse() => new()
    {
        Success = true,
        BotState = "Running",
        PendingApprovals =
        [
            new PendingApprovalDto
            {
                TradeIntentId = Guid.NewGuid(), StrategyName = "TestStrategy", Symbol = "BTCUSDT", Side = "Buy",
                RequestedQuantity = 0.01m, Rationale = "Test.", CreatedAtUtc = DateTimeOffset.UtcNow,
            },
        ],
    };

    [Fact]
    public async Task ClientAndServer_RoundTripAPauseRequest()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        TradeControlResponse expected = SampleResponse();
        var server = new TradeControlIpcServer((_, _) => Task.FromResult(expected), pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new TradeControlIpcClient(pipeName);
        TradeControlResponse actual = await client.SendAsync(
            new TradeControlRequest { Operation = "Pause", SubjectId = "S-1-5-21-1", SubjectDisplayName = "test\\operator" },
            TimeSpan.FromSeconds(5), CancellationToken.None);

        actual.Should().BeEquivalentTo(expected);
        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task Client_WithNoServerListening_TimesOut()
    {
        var client = new TradeControlIpcClient(UniquePipeName());

        Func<Task> act = () => client.SendAsync(
            new TradeControlRequest { Operation = "Pause", SubjectId = "S-1", SubjectDisplayName = "operator" },
            TimeSpan.FromMilliseconds(200), CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task Server_RejectsAnUnauthorizedSubject_ReturnsFailureNotAThrow()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        var server = new TradeControlIpcServer(
            (_, _) => Task.FromResult(new TradeControlResponse { Success = false, ErrorMessage = "not an onboarded user" }),
            pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new TradeControlIpcClient(pipeName);
        TradeControlResponse response = await client.SendAsync(
            new TradeControlRequest { Operation = "EmergencyStop", SubjectId = "S-unknown", SubjectDisplayName = "nobody" },
            TimeSpan.FromSeconds(5), CancellationToken.None);

        response.Success.Should().BeFalse();
        response.ErrorMessage.Should().Be("not an onboarded user");

        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task Server_HandlesConcurrentClients()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        var server = new TradeControlIpcServer((_, _) => Task.FromResult(SampleResponse()), pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var clients = Enumerable.Range(0, 10).Select(_ => new TradeControlIpcClient(pipeName).SendAsync(
            new TradeControlRequest { Operation = "GetPendingApprovals", SubjectId = "S-1", SubjectDisplayName = "operator" },
            TimeSpan.FromSeconds(10), CancellationToken.None));
        TradeControlResponse[] responses = await Task.WhenAll(clients);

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
