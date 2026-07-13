using TradingBot.Contracts.Ipc;

namespace TradingBot.Contracts.Tests.Ipc;

/// <summary>Integration tests against a real named pipe — same shape and rationale as
/// <see cref="HealthIpcClientServerTests"/>, covering the essential transport behaviors for the
/// chart channel.</summary>
public sealed class ChartIpcClientServerTests
{
    private static string UniquePipeName() => $"TradingBotTests.{Guid.NewGuid():N}";

    private static ChartResponse SampleResponse() => new()
    {
        CandlesAvailable = true,
        Candles =
        [
            new ChartCandleDto { OpenTimeUtc = DateTimeOffset.UtcNow, Open = 100m, High = 105m, Low = 99m, Close = 103m, Volume = 10m },
        ],
        TradeMarkersAvailable = false,
        TradeMarkersUnavailableReason = "No persisted trade history exists yet.",
        TradeMarkers = [],
    };

    [Fact]
    public async Task ClientAndServer_RoundTripAChartRequest()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        ChartResponse expected = SampleResponse();
        var server = new ChartIpcServer((_, _) => Task.FromResult(expected), pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var client = new ChartIpcClient(pipeName);
        ChartResponse actual = await client.GetChartAsync(
            new ChartRequest { Symbol = "BTCUSDT" }, TimeSpan.FromSeconds(5), CancellationToken.None);

        actual.Should().BeEquivalentTo(expected);
        await serverCts.CancelAsync();
        await AwaitServerShutdownAsync(serverTask);
    }

    [Fact]
    public async Task Client_WithNoServerListening_TimesOut()
    {
        var client = new ChartIpcClient(UniquePipeName());

        Func<Task> act = () => client.GetChartAsync(new ChartRequest { Symbol = "BTCUSDT" }, TimeSpan.FromMilliseconds(200), CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task Server_HandlesConcurrentClients()
    {
        string pipeName = UniquePipeName();
        using var serverCts = new CancellationTokenSource();
        var server = new ChartIpcServer((_, _) => Task.FromResult(SampleResponse()), pipeName: pipeName);
        Task serverTask = server.RunAsync(serverCts.Token);

        var clients = Enumerable.Range(0, 10)
            .Select(_ => new ChartIpcClient(pipeName).GetChartAsync(new ChartRequest { Symbol = "BTCUSDT" }, TimeSpan.FromSeconds(10), CancellationToken.None));
        ChartResponse[] responses = await Task.WhenAll(clients);

        responses.Should().OnlyContain(r => r.CandlesAvailable);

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
