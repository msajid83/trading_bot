using System.IO;
using TradingBot.Contracts.Ipc;
using TradingBot.Desktop.ViewModels;

namespace TradingBot.Desktop.Tests.ViewModels;

public sealed class LiveGatingViewModelTests
{
    private static readonly (string SubjectId, string DisplayName) TestIdentity = ("S-1-5-21-TEST", "test\\operator");

    private static LiveGatingViewModel BuildSut(FakeLiveGatingIpcClient client) => new(client, TestIdentity);

    // ---- Normal ----

    [Fact]
    public void Construct_StartsNotFetched()
    {
        LiveGatingViewModel sut = BuildSut(new FakeLiveGatingIpcClient());

        sut.StatusMessage.Should().Be("Not fetched yet");
        sut.IsUnlocked.Should().BeFalse();
        sut.ReadinessStatus.Should().Be("Not fetched yet");
    }

    [Fact]
    public async Task RefreshAsync_OnSuccess_PopulatesUnlockStatus()
    {
        var client = new FakeLiveGatingIpcClient
        {
            ResponseToReturn = new LiveGatingResponse
            {
                Success = true, IsUnlocked = true, UnlockExpiresAtUtc = DateTimeOffset.UtcNow.AddHours(1),
                UnlockIssuedToDisplayName = "test\\owner",
            },
        };
        LiveGatingViewModel sut = BuildSut(client);

        await sut.RefreshAsync();

        sut.StatusMessage.Should().Be("Success");
        sut.IsUnlocked.Should().BeTrue();
        sut.UnlockIssuedToDisplayName.Should().Be("test\\owner");
        client.LastRequest!.Operation.Should().Be("GetUnlockStatus");
        client.LastRequest.SubjectId.Should().Be(TestIdentity.SubjectId);
    }

    [Fact]
    public async Task RequestUnlockAsync_ValidDuration_SendsRequestUnlockWithParsedMinutes()
    {
        var client = new FakeLiveGatingIpcClient { ResponseToReturn = new LiveGatingResponse { Success = true, IsUnlocked = true } };
        LiveGatingViewModel sut = BuildSut(client);
        sut.DurationMinutesInput = "45";
        sut.ReasonInput = "Manual unlock for micro-size validation.";

        await sut.RequestUnlockAsync();

        sut.IsUnlocked.Should().BeTrue();
        client.LastRequest!.Operation.Should().Be("RequestUnlock");
        client.LastRequest.DurationMinutes.Should().Be(45);
        client.LastRequest.Reason.Should().Be("Manual unlock for micro-size validation.");
    }

    [Fact]
    public async Task RevokeUnlockAsync_OnSuccess_ClearsUnlockStatus()
    {
        var client = new FakeLiveGatingIpcClient { ResponseToReturn = new LiveGatingResponse { Success = true, IsUnlocked = false } };
        LiveGatingViewModel sut = BuildSut(client);
        sut.ReasonInput = "Safety trip.";

        await sut.RevokeUnlockAsync();

        sut.IsUnlocked.Should().BeFalse();
        client.LastRequest!.Operation.Should().Be("RevokeUnlock");
        client.LastRequest.Reason.Should().Be("Safety trip.");
    }

    [Fact]
    public async Task GetReadinessReportAsync_OnUnavailableReport_SetsReasonAsStatus()
    {
        var client = new FakeLiveGatingIpcClient
        {
            ResponseToReturn = new LiveGatingResponse
            {
                Success = true, ReadinessReportAvailable = false,
                ReadinessReportUnavailableReason = "No live orchestration history exists yet.",
            },
        };
        LiveGatingViewModel sut = BuildSut(client);

        await sut.GetReadinessReportAsync();

        sut.ReadinessStatus.Should().Be("No live orchestration history exists yet.");
        client.LastRequest!.Operation.Should().Be("GetRolloutReadiness");
    }

    // ---- Boundary ----

    [Fact]
    public async Task RequestUnlockAsync_NonNumericDuration_DoesNotCallClient()
    {
        var client = new FakeLiveGatingIpcClient();
        LiveGatingViewModel sut = BuildSut(client);
        sut.DurationMinutesInput = "not-a-number";

        await sut.RequestUnlockAsync();

        sut.StatusMessage.Should().Contain("Invalid input");
        client.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task RequestUnlockAsync_ZeroDuration_DoesNotCallClient()
    {
        var client = new FakeLiveGatingIpcClient();
        LiveGatingViewModel sut = BuildSut(client);
        sut.DurationMinutesInput = "0";

        await sut.RequestUnlockAsync();

        sut.StatusMessage.Should().Contain("Invalid input");
        client.CallCount.Should().Be(0);
    }

    // ---- Failure ----

    [Fact]
    public async Task RefreshAsync_ServerRejects_SetsRejectedStatus()
    {
        var client = new FakeLiveGatingIpcClient
        {
            ResponseToReturn = new LiveGatingResponse { Success = false, ErrorMessage = "not authorized" },
        };
        LiveGatingViewModel sut = BuildSut(client);

        await sut.RefreshAsync();

        sut.StatusMessage.Should().Be("Rejected: not authorized");
    }

    [Fact]
    public async Task RefreshAsync_ClientThrowsTimeout_SetsDisconnectedStatus()
    {
        var client = new FakeLiveGatingIpcClient { ExceptionToThrow = new TimeoutException("Timed out.") };
        LiveGatingViewModel sut = BuildSut(client);

        await sut.RefreshAsync();

        sut.StatusMessage.Should().StartWith("Disconnected:");
    }

    [Fact]
    public async Task GetReadinessReportAsync_ClientThrowsIoException_SetsDisconnectedReadinessStatus()
    {
        var client = new FakeLiveGatingIpcClient { ExceptionToThrow = new IOException("Pipe broken.") };
        LiveGatingViewModel sut = BuildSut(client);

        await sut.GetReadinessReportAsync();

        sut.ReadinessStatus.Should().StartWith("Disconnected:");
    }
}
