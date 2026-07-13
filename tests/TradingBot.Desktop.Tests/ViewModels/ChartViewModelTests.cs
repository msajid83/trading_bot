using System.IO;
using TradingBot.Contracts.Ipc;
using TradingBot.Desktop.ViewModels;

namespace TradingBot.Desktop.Tests.ViewModels;

public sealed class ChartViewModelTests
{
    private static ChartResponse SampleResponse() => new()
    {
        CandlesAvailable = true,
        Candles =
        [
            new ChartCandleDto { OpenTimeUtc = DateTimeOffset.UtcNow, Open = 100m, High = 105m, Low = 95m, Close = 102m, Volume = 1m },
        ],
        TradeMarkersAvailable = false,
        TradeMarkersUnavailableReason = "No persisted trade history exists yet.",
        TradeMarkers = [],
    };

    // ---- Normal ----

    [Fact]
    public void Construct_StartsNotFetched()
    {
        var sut = new ChartViewModel(new FakeChartIpcClient());

        sut.CandlesStatus.Should().Be("Not fetched yet");
        sut.SymbolInput.Should().Be("BTCUSDT", "a sensible default so Refresh works without any input");
    }

    [Fact]
    public async Task RefreshAsync_OnSuccess_PopulatesShapesAndStatus()
    {
        var client = new FakeChartIpcClient { ResponseToReturn = SampleResponse() };
        var sut = new ChartViewModel(client);

        await sut.RefreshAsync();

        sut.CandlesStatus.Should().Be("Available");
        sut.CandleShapes.Should().ContainSingle();
        sut.TradeMarkersStatus.Should().Be("Unavailable: No persisted trade history exists yet.");
    }

    [Fact]
    public async Task RefreshAsync_UsesTheCurrentSymbolInput()
    {
        var client = new FakeChartIpcClient { ResponseToReturn = SampleResponse() };
        var sut = new ChartViewModel(client) { SymbolInput = "ETHUSDT" };

        await sut.RefreshAsync();

        client.LastRequest!.Symbol.Should().Be("ETHUSDT");
    }

    // ---- Boundary: candles unavailable ----

    [Fact]
    public async Task RefreshAsync_CandlesUnavailable_ClearsShapesAndReportsReason()
    {
        var client = new FakeChartIpcClient
        {
            ResponseToReturn = new ChartResponse
            {
                CandlesAvailable = false,
                CandlesUnavailableReason = "fetch failed",
                Candles = [],
                TradeMarkersAvailable = false,
                TradeMarkersUnavailableReason = "none",
                TradeMarkers = [],
            },
        };
        var sut = new ChartViewModel(client);

        await sut.RefreshAsync();

        sut.CandlesStatus.Should().Be("Unavailable: fetch failed");
        sut.CandleShapes.Should().BeEmpty();
    }

    // ---- Failure: recoverable connection errors ----

    [Theory]
    [MemberData(nameof(RecoverableExceptions))]
    public async Task RefreshAsync_OnRecoverableConnectionFailure_SetsDisconnectedStatus(Exception exception)
    {
        var client = new FakeChartIpcClient { ExceptionToThrow = exception };
        var sut = new ChartViewModel(client);

        await sut.RefreshAsync();

        sut.CandlesStatus.Should().Be("Disconnected from Service");
        sut.CandleShapes.Should().BeEmpty();
    }

    public static TheoryData<Exception> RecoverableExceptions() => new()
    {
        new TimeoutException("timed out"),
        new IOException("pipe broken"),
        new UnauthorizedAccessException("access denied"),
    };

    [Fact]
    public async Task RefreshAsync_OnUnexpectedException_PropagatesRatherThanSwallowing()
    {
        var client = new FakeChartIpcClient { ExceptionToThrow = new InvalidOperationException("unexpected") };
        var sut = new ChartViewModel(client);

        Func<Task> act = sut.RefreshAsync;

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    // ---- Recovery ----

    [Fact]
    public async Task RefreshAsync_CalledTwice_QueriesTheClientEachTime()
    {
        var client = new FakeChartIpcClient { ResponseToReturn = SampleResponse() };
        var sut = new ChartViewModel(client);

        await sut.RefreshAsync();
        await sut.RefreshAsync();

        client.CallCount.Should().Be(2);
    }
}
