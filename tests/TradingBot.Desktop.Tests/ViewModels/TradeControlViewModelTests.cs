using System.IO;
using TradingBot.Contracts.Ipc;
using TradingBot.Desktop.ViewModels;

namespace TradingBot.Desktop.Tests.ViewModels;

public sealed class TradeControlViewModelTests
{
    private static readonly (string SubjectId, string DisplayName) TestIdentity = ("S-1-5-21-TEST", "test\\operator");

    private static TradeControlViewModel BuildSut(FakeTradeControlIpcClient client) => new(client, TestIdentity);

    // ---- Normal ----

    [Fact]
    public void Construct_StartsNotFetched()
    {
        TradeControlViewModel sut = BuildSut(new FakeTradeControlIpcClient());

        sut.StatusMessage.Should().Be("Not fetched yet");
        sut.PendingApprovals.Should().BeEmpty();
    }

    [Fact]
    public async Task RefreshAsync_OnSuccess_PopulatesPendingApprovals()
    {
        var client = new FakeTradeControlIpcClient
        {
            ResponseToReturn = new TradeControlResponse
            {
                Success = true,
                PendingApprovals =
                [
                    new PendingApprovalDto
                    {
                        TradeIntentId = Guid.NewGuid(), StrategyName = "TestStrategy", Symbol = "BTCUSDT", Side = "Buy",
                        RequestedQuantity = 0.01m, Rationale = "Test.", CreatedAtUtc = DateTimeOffset.UtcNow,
                    },
                ],
            },
        };
        TradeControlViewModel sut = BuildSut(client);

        await sut.RefreshAsync();

        sut.StatusMessage.Should().Be("Success");
        sut.PendingApprovals.Should().ContainSingle();
        client.LastRequest!.Operation.Should().Be("GetPendingApprovals");
        client.LastRequest.SubjectId.Should().Be(TestIdentity.SubjectId);
    }

    [Fact]
    public async Task PauseAsync_OnSuccess_UpdatesBotState()
    {
        var client = new FakeTradeControlIpcClient { ResponseToReturn = new TradeControlResponse { Success = true, BotState = "Paused" } };
        TradeControlViewModel sut = BuildSut(client);
        sut.PauseReasonInput = "operator break";

        await sut.PauseAsync();

        sut.BotState.Should().Be("Paused");
        client.LastRequest!.Operation.Should().Be("Pause");
        client.LastRequest.Reason.Should().Be("operator break");
    }

    [Fact]
    public async Task EmergencyStopAsync_OnSuccess_UpdatesBotState()
    {
        var client = new FakeTradeControlIpcClient { ResponseToReturn = new TradeControlResponse { Success = true, BotState = "EmergencyStopped" } };
        TradeControlViewModel sut = BuildSut(client);

        await sut.EmergencyStopAsync();

        sut.BotState.Should().Be("EmergencyStopped");
        client.LastRequest!.Operation.Should().Be("EmergencyStop");
    }

    // ---- Approve/Reject ----

    [Fact]
    public async Task ApproveAsync_ValidGuidInput_SendsApproveRequest()
    {
        var client = new FakeTradeControlIpcClient { ResponseToReturn = new TradeControlResponse { Success = true } };
        Guid tradeIntentId = Guid.NewGuid();
        TradeControlViewModel sut = BuildSut(client);
        sut.TradeIntentIdInput = tradeIntentId.ToString();

        await sut.ApproveAsync();

        client.LastRequest!.Operation.Should().Be("ApproveTradeIntent");
        client.LastRequest.TradeIntentId.Should().Be(tradeIntentId);
        sut.StatusMessage.Should().Be("Success");
    }

    [Fact]
    public async Task ApproveAsync_MalformedGuidInput_ReportsErrorWithoutSendingRequest()
    {
        var client = new FakeTradeControlIpcClient();
        TradeControlViewModel sut = BuildSut(client);
        sut.TradeIntentIdInput = "not-a-guid";

        await sut.ApproveAsync();

        sut.StatusMessage.Should().StartWith("Invalid input");
        client.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task RejectAsync_ValidGuidInput_SendsRejectRequestWithReason()
    {
        var client = new FakeTradeControlIpcClient { ResponseToReturn = new TradeControlResponse { Success = true } };
        Guid tradeIntentId = Guid.NewGuid();
        TradeControlViewModel sut = BuildSut(client);
        sut.TradeIntentIdInput = tradeIntentId.ToString();
        sut.RejectReasonInput = "too risky";

        await sut.RejectAsync();

        client.LastRequest!.Operation.Should().Be("RejectTradeIntent");
        client.LastRequest.Reason.Should().Be("too risky");
    }

    // ---- Re-authentication flow ----

    [Fact]
    public async Task RequestReauthChallengeAsync_OnSuccess_StoresChallengeId()
    {
        Guid challengeId = Guid.NewGuid();
        var client = new FakeTradeControlIpcClient { ResponseToReturn = new TradeControlResponse { Success = true, ChallengeId = challengeId } };
        TradeControlViewModel sut = BuildSut(client);

        await sut.RequestReauthChallengeAsync();

        sut.ReauthStatus.Should().Contain(challengeId.ToString());
        client.LastRequest!.Operation.Should().Be("RequestReauthChallenge");
        client.LastRequest.ForPermission.Should().Be("ApproveTradeIntent");
    }

    [Fact]
    public async Task VerifyReauthChallengeAsync_WithoutRequestingFirst_ReportsErrorWithoutSendingRequest()
    {
        var client = new FakeTradeControlIpcClient();
        TradeControlViewModel sut = BuildSut(client);

        await sut.VerifyReauthChallengeAsync();

        sut.ReauthStatus.Should().Be("Request a challenge first.");
        client.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task VerifyReauthChallengeAsync_AfterRequestingChallenge_SendsVerifyRequestAndClearsSecret()
    {
        Guid challengeId = Guid.NewGuid();
        var client = new FakeTradeControlIpcClient
        {
            ResponseToReturn = new TradeControlResponse { Success = true, ChallengeId = challengeId },
        };
        TradeControlViewModel sut = BuildSut(client);
        await sut.RequestReauthChallengeAsync();

        client.ResponseToReturn = new TradeControlResponse { Success = true, ChallengeVerified = true };
        sut.ReauthSecretInput = "hunter2";

        await sut.VerifyReauthChallengeAsync();

        client.LastRequest!.Operation.Should().Be("VerifyReauthChallenge");
        client.LastRequest.ChallengeId.Should().Be(challengeId);
        client.LastRequest.SuppliedSecret.Should().Be("hunter2");
        sut.ReauthSecretInput.Should().BeEmpty("the supplied secret must never linger in the view model after use");
        sut.ReauthStatus.Should().Contain("Verified");
    }

    [Fact]
    public async Task VerifyReauthChallengeAsync_IncorrectCredential_ReportsIncorrect()
    {
        Guid challengeId = Guid.NewGuid();
        var client = new FakeTradeControlIpcClient { ResponseToReturn = new TradeControlResponse { Success = true, ChallengeId = challengeId } };
        TradeControlViewModel sut = BuildSut(client);
        await sut.RequestReauthChallengeAsync();

        client.ResponseToReturn = new TradeControlResponse { Success = true, ChallengeVerified = false };

        await sut.VerifyReauthChallengeAsync();

        sut.ReauthStatus.Should().Be("Incorrect credential.");
    }

    // ---- Failure: recoverable connection errors ----

    [Theory]
    [MemberData(nameof(RecoverableExceptions))]
    public async Task RefreshAsync_OnRecoverableConnectionFailure_SetsDisconnectedStatus(Exception exception)
    {
        var client = new FakeTradeControlIpcClient { ExceptionToThrow = exception };
        TradeControlViewModel sut = BuildSut(client);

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
        var client = new FakeTradeControlIpcClient { ExceptionToThrow = new InvalidOperationException("unexpected") };
        TradeControlViewModel sut = BuildSut(client);

        Func<Task> act = sut.RefreshAsync;

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    // ---- Failure: server-side rejection ----

    [Fact]
    public async Task EmergencyStopAsync_ServerRejects_ReportsReason()
    {
        var client = new FakeTradeControlIpcClient { ResponseToReturn = new TradeControlResponse { Success = false, ErrorMessage = "not authorized" } };
        TradeControlViewModel sut = BuildSut(client);

        await sut.EmergencyStopAsync();

        sut.StatusMessage.Should().Be("Rejected: not authorized");
    }

    // ---- Recovery ----

    [Fact]
    public async Task RefreshAsync_CalledTwice_QueriesTheClientEachTime()
    {
        var client = new FakeTradeControlIpcClient { ResponseToReturn = new TradeControlResponse { Success = true } };
        TradeControlViewModel sut = BuildSut(client);

        await sut.RefreshAsync();
        await sut.RefreshAsync();

        client.CallCount.Should().Be(2);
    }
}
