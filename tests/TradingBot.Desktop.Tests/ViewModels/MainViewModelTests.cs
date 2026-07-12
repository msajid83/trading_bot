using System.IO;
using TradingBot.Contracts.Ipc;
using TradingBot.Desktop.ViewModels;

namespace TradingBot.Desktop.Tests.ViewModels;

public sealed class MainViewModelTests
{
    private static HealthStatusResponse SampleResponse() => new()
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

    [Fact]
    public void Construct_StartsNotConnected()
    {
        var sut = new MainViewModel(new FakeHealthIpcClient(), TimeProvider.System);

        sut.ConnectionStatus.Should().Be("Not connected");
        sut.BotState.Should().BeNull();
    }

    [Fact]
    public async Task RefreshAsync_OnSuccess_PopulatesFieldsFromResponse()
    {
        var client = new FakeHealthIpcClient { ResponseToReturn = SampleResponse() };
        var sut = new MainViewModel(client, TimeProvider.System);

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

    [Theory]
    [MemberData(nameof(RecoverableExceptions))]
    public async Task RefreshAsync_OnRecoverableConnectionFailure_SetsDisconnectedStatus(Exception exception)
    {
        var client = new FakeHealthIpcClient { ExceptionToThrow = exception };
        var sut = new MainViewModel(client, TimeProvider.System);

        await sut.RefreshAsync();

        sut.ConnectionStatus.Should().StartWith("Disconnected");
        sut.BotState.Should().BeNull();
        sut.IsHealthy.Should().BeNull();
        sut.IsLive.Should().BeNull();
        sut.IsReady.Should().BeNull();
        sut.CpuUsagePercent.Should().BeNull();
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
        // Only the specific, expected connection-failure exceptions are treated as a normal
        // "Service not reachable" state; anything else is a real bug and must not be hidden.
        var client = new FakeHealthIpcClient { ExceptionToThrow = new InvalidOperationException("unexpected") };
        var sut = new MainViewModel(client, TimeProvider.System);

        Func<Task> act = sut.RefreshAsync;

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task RefreshAsync_CalledTwice_QueriesTheClientEachTime()
    {
        var client = new FakeHealthIpcClient { ResponseToReturn = SampleResponse() };
        var sut = new MainViewModel(client, TimeProvider.System);

        await sut.RefreshAsync();
        await sut.RefreshAsync();

        client.CallCount.Should().Be(2);
    }

    [Fact]
    public void RefreshCommand_IsBoundToRefreshAsync()
    {
        var client = new FakeHealthIpcClient { ResponseToReturn = SampleResponse() };
        var sut = new MainViewModel(client, TimeProvider.System);

        sut.RefreshCommand.CanExecute(null).Should().BeTrue();
    }
}
