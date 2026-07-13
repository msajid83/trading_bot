using TradingBot.Contracts.Ipc;

namespace TradingBot.Contracts.Tests.Ipc;

/// <summary>Integration tests against a real named pipe — same shape and rationale as
/// <see cref="HealthIpcClientServerTests"/>, covering the essential transport behaviors for the
/// policy channel.</summary>
public sealed class PolicyIpcClientServerTests
{
    private static string UniquePipeName() => $"TradingBotTests.{Guid.NewGuid():N}";

    private static PolicyResponse SampleResponse() => new()
    {
        Success = true,
        Snapshot = new PolicySnapshotDto
        {
            CurrentVersion = 1,
            OperatingMode = "Simulation",
            LiveTradingEnabled = new EffectiveSettingDto { Value = "False", Source = "BaseDefault" },
            FuturesEnabled = new EffectiveSettingDto { Value = "False", Source = "BaseDefault" },
            RiskPerTradePercent = new EffectiveSettingDto { Value = "1", Source = "BaseDefault" },
            MaxDailyLossPercent = new EffectiveSettingDto { Value = "2", Source = "BaseDefault" },
            MaxOpenPositions = new EffectiveSettingDto { Value = "1", Source = "BaseDefault" },
            MaxOrderNotional = new EffectiveSettingDto { Value = "1000", Source = "BaseDefault" },
            AllowedSymbols = new EffectiveSettingDto { Value = string.Empty, Source = "BaseDefault" },
            History = [],
        },
    };

    [Fact]
    public async Task ClientAndServer_RoundTripAQueryRequest()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        PolicyResponse expected = SampleResponse();
        var server = new PolicyIpcServer((_, _) => Task.FromResult(expected), pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new PolicyIpcClient(pipeName);
        PolicyResponse actual = await client.SendAsync(
            new PolicyRequest { Operation = "Query" }, TimeSpan.FromSeconds(5), CancellationToken.None);

        actual.Should().BeEquivalentTo(expected);
        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task Client_WithNoServerListening_TimesOut()
    {
        var client = new PolicyIpcClient(UniquePipeName());

        Func<Task> act = () => client.SendAsync(new PolicyRequest { Operation = "Query" }, TimeSpan.FromMilliseconds(200), CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task Server_RejectsAnInvalidOverride_ReturnsFailureNotAThrow()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        var server = new PolicyIpcServer(
            (_, _) => Task.FromResult(new PolicyResponse { Success = false, ErrorMessage = "simulated validation failure" }),
            pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new PolicyIpcClient(pipeName);
        PolicyResponse response = await client.SendAsync(
            new PolicyRequest { Operation = "ApplyOverride", RiskPerTradePercent = -1m }, TimeSpan.FromSeconds(5), CancellationToken.None);

        response.Success.Should().BeFalse();
        response.ErrorMessage.Should().Be("simulated validation failure");

        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task Server_HandlesConcurrentClients()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        var server = new PolicyIpcServer((_, _) => Task.FromResult(SampleResponse()), pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var clients = Enumerable.Range(0, 10)
            .Select(_ => new PolicyIpcClient(pipeName).SendAsync(new PolicyRequest { Operation = "Query" }, TimeSpan.FromSeconds(10), CancellationToken.None));
        PolicyResponse[] responses = await Task.WhenAll(clients);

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
