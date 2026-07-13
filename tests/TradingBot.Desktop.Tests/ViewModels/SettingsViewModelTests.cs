using System.IO;
using TradingBot.Contracts.Ipc;
using TradingBot.Desktop.ViewModels;

namespace TradingBot.Desktop.Tests.ViewModels;

public sealed class SettingsViewModelTests
{
    private static PolicySnapshotDto SampleSnapshot(int version = 1) => new()
    {
        CurrentVersion = version,
        OperatingMode = "Simulation",
        LiveTradingEnabled = new EffectiveSettingDto { Value = "False", Source = "BaseDefault" },
        FuturesEnabled = new EffectiveSettingDto { Value = "False", Source = "BaseDefault" },
        RiskPerTradePercent = new EffectiveSettingDto { Value = "1", Source = "BaseDefault" },
        MaxDailyLossPercent = new EffectiveSettingDto { Value = "2", Source = "BaseDefault" },
        MaxOpenPositions = new EffectiveSettingDto { Value = "1", Source = "BaseDefault" },
        MaxOrderNotional = new EffectiveSettingDto { Value = "1000", Source = "BaseDefault" },
        AllowedSymbols = new EffectiveSettingDto { Value = string.Empty, Source = "BaseDefault" },
        History =
        [
            new PolicyChangeRecordDto { Version = 1, ChangedBy = "system:startup-defaults", Reason = "Initial.", ChangedAtUtc = DateTimeOffset.UtcNow },
        ],
    };

    // ---- Normal ----

    [Fact]
    public void Construct_StartsNotFetched()
    {
        var sut = new SettingsViewModel(new FakePolicyIpcClient());

        sut.StatusMessage.Should().Be("Not fetched yet");
        sut.Snapshot.Should().BeNull();
    }

    [Fact]
    public async Task RefreshAsync_OnSuccess_PopulatesSnapshotAndHistory()
    {
        var client = new FakePolicyIpcClient { ResponseToReturn = new PolicyResponse { Success = true, Snapshot = SampleSnapshot() } };
        var sut = new SettingsViewModel(client);

        await sut.RefreshAsync();

        sut.StatusMessage.Should().Be("Success");
        sut.Snapshot.Should().NotBeNull();
        sut.Snapshot!.CurrentVersion.Should().Be(1);
        sut.History.Should().ContainSingle();
        client.LastRequest!.Operation.Should().Be("Query");
    }

    [Fact]
    public async Task ApplyOverrideAsync_ValidInput_SendsParsedOverride()
    {
        var client = new FakePolicyIpcClient { ResponseToReturn = new PolicyResponse { Success = true, Snapshot = SampleSnapshot(2) } };
        var sut = new SettingsViewModel(client)
        {
            RiskPerTradePercentInput = "1.5",
            MaxOpenPositionsInput = "3",
            AllowedSymbolsInput = "BTCUSDT, ETHUSDT",
            ReasonInput = "widen limits",
        };

        await sut.ApplyOverrideAsync();

        client.LastRequest!.Operation.Should().Be("ApplyOverride");
        client.LastRequest.RiskPerTradePercent.Should().Be(1.5m);
        client.LastRequest.MaxOpenPositions.Should().Be(3);
        client.LastRequest.AllowedSymbols.Should().BeEquivalentTo(["BTCUSDT", "ETHUSDT"]);
        sut.StatusMessage.Should().Be("Success");
        sut.Snapshot!.CurrentVersion.Should().Be(2);
    }

    [Fact]
    public async Task ApplyOverrideAsync_BlankInputs_SendsAllNullFields()
    {
        var client = new FakePolicyIpcClient { ResponseToReturn = new PolicyResponse { Success = true, Snapshot = SampleSnapshot() } };
        var sut = new SettingsViewModel(client);

        await sut.ApplyOverrideAsync();

        client.LastRequest!.RiskPerTradePercent.Should().BeNull();
        client.LastRequest.MaxOpenPositions.Should().BeNull();
        client.LastRequest.AllowedSymbols.Should().BeNull();
    }

    // ---- Boundary/failure: client-side parse failure never sends a request ----

    [Fact]
    public async Task ApplyOverrideAsync_MalformedNumericInput_ReportsErrorWithoutSendingRequest()
    {
        var client = new FakePolicyIpcClient();
        var sut = new SettingsViewModel(client) { RiskPerTradePercentInput = "not-a-number" };

        await sut.ApplyOverrideAsync();

        sut.StatusMessage.Should().StartWith("Invalid input");
        client.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task RollbackAsync_MalformedVersionInput_ReportsErrorWithoutSendingRequest()
    {
        var client = new FakePolicyIpcClient();
        var sut = new SettingsViewModel(client) { RollbackTargetVersionInput = "not-a-version" };

        await sut.RollbackAsync();

        sut.StatusMessage.Should().StartWith("Invalid input");
        client.CallCount.Should().Be(0);
    }

    // ---- Failure: server-side rejection surfaces without throwing ----

    [Fact]
    public async Task ApplyOverrideAsync_ServerRejects_ReportsReasonAndKeepsPriorSnapshot()
    {
        var client = new FakePolicyIpcClient
        {
            ResponseToReturn = new PolicyResponse { Success = false, ErrorMessage = "not a valid symbol" },
        };
        var sut = new SettingsViewModel(client) { AllowedSymbolsInput = "not valid" };

        await sut.ApplyOverrideAsync();

        sut.StatusMessage.Should().Be("Rejected: not a valid symbol");
        sut.Snapshot.Should().BeNull();
    }

    [Fact]
    public async Task RollbackAsync_ValidVersion_SendsRollbackRequest()
    {
        var client = new FakePolicyIpcClient { ResponseToReturn = new PolicyResponse { Success = true, Snapshot = SampleSnapshot(3) } };
        var sut = new SettingsViewModel(client) { RollbackTargetVersionInput = "1", ReasonInput = "undo" };

        await sut.RollbackAsync();

        client.LastRequest!.Operation.Should().Be("Rollback");
        client.LastRequest.RollbackTargetVersion.Should().Be(1);
        sut.StatusMessage.Should().Be("Success");
    }

    // ---- Failure: recoverable connection errors ----

    [Theory]
    [MemberData(nameof(RecoverableExceptions))]
    public async Task RefreshAsync_OnRecoverableConnectionFailure_SetsDisconnectedStatus(Exception exception)
    {
        var client = new FakePolicyIpcClient { ExceptionToThrow = exception };
        var sut = new SettingsViewModel(client);

        await sut.RefreshAsync();

        sut.StatusMessage.Should().StartWith("Disconnected");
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
        var client = new FakePolicyIpcClient { ExceptionToThrow = new InvalidOperationException("unexpected") };
        var sut = new SettingsViewModel(client);

        Func<Task> act = sut.RefreshAsync;

        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
