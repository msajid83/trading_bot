using TradingBot.Contracts.Ipc;

namespace TradingBot.Contracts.Tests.Ipc;

/// <summary>Integration tests against a real named pipe — same shape and rationale as
/// <see cref="TradeControlIpcClientServerTests"/>, covering the essential transport behaviors for
/// the live-gating channel.</summary>
public sealed class LiveGatingIpcClientServerTests
{
    private static string UniquePipeName() => $"TradingBotTests.{Guid.NewGuid():N}";

    private static LiveGatingResponse SampleResponse() => new()
    {
        Success = true,
        IsUnlocked = true,
        UnlockExpiresAtUtc = DateTimeOffset.UtcNow.AddHours(1),
        UnlockIssuedToDisplayName = "test\\owner",
        ReadinessReportAvailable = false,
        ReadinessReportUnavailableReason = "No live orchestration history exists yet.",
    };

    [Fact]
    public async Task ClientAndServer_RoundTripAGetUnlockStatusRequest()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        LiveGatingResponse expected = SampleResponse();
        var server = new LiveGatingIpcServer((_, _) => Task.FromResult(expected), pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new LiveGatingIpcClient(pipeName);
        LiveGatingResponse actual = await client.SendAsync(
            new LiveGatingRequest { Operation = "GetUnlockStatus", SubjectId = "S-1-5-21-1", SubjectDisplayName = "test\\operator" },
            TimeSpan.FromSeconds(5), CancellationToken.None);

        actual.Should().BeEquivalentTo(expected);
        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task Client_WithNoServerListening_TimesOut()
    {
        var client = new LiveGatingIpcClient(UniquePipeName());

        Func<Task> act = () => client.SendAsync(
            new LiveGatingRequest { Operation = "GetUnlockStatus", SubjectId = "S-1", SubjectDisplayName = "operator" },
            TimeSpan.FromMilliseconds(200), CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task Server_RejectsAnUnauthorizedSubject_ReturnsFailureNotAThrow()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        var server = new LiveGatingIpcServer(
            (_, _) => Task.FromResult(new LiveGatingResponse { Success = false, ErrorMessage = "not authorized to activate live mode" }),
            pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new LiveGatingIpcClient(pipeName);
        LiveGatingResponse response = await client.SendAsync(
            new LiveGatingRequest
            {
                Operation = "RequestUnlock", SubjectId = "S-unknown", SubjectDisplayName = "nobody",
                DurationMinutes = 60, Reason = "Test.",
            },
            TimeSpan.FromSeconds(5), CancellationToken.None);

        response.Success.Should().BeFalse();
        response.ErrorMessage.Should().Be("not authorized to activate live mode");

        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task Server_HandlesConcurrentClients()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        var server = new LiveGatingIpcServer((_, _) => Task.FromResult(SampleResponse()), pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var clients = Enumerable.Range(0, 10).Select(_ => new LiveGatingIpcClient(pipeName).SendAsync(
            new LiveGatingRequest { Operation = "GetRolloutReadiness", SubjectId = "S-1", SubjectDisplayName = "operator" },
            TimeSpan.FromSeconds(10), CancellationToken.None));
        LiveGatingResponse[] responses = await Task.WhenAll(clients);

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
