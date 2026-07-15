using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.Configuration;
using TradingBot.Application.Execution;
using TradingBot.Application.Notifications;
using TradingBot.Application.Security;
using TradingBot.Application.TradeControl;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;
using TradingBot.Domain.Security;
using TradingBot.Domain.ValueObjects;
using TradingBot.Contracts.Ipc;
using TradingBot.Infrastructure.Diagnostics;
using TradingBot.Service;

namespace TradingBot.EndToEnd.Tests;

/// <summary>
/// Stands up the real <see cref="IpcPolicyHostedService"/> and <see cref="IpcTradeControlHostedService"/>
/// — the exact classes the Service process hosts, not a reimplementation of their routing —
/// against a real Application-layer service graph. This is the smallest slice of the Service that
/// lets a test drive a genuine multi-channel operator scenario end-to-end: apply a policy change
/// on one channel, observe it, then act on the trade-control channel and observe the resulting
/// <see cref="BotStateMachine"/>/<see cref="SafetyStateMachine"/> state and dispatched
/// <see cref="Alert"/>.
///
/// Neither hosted service accepts a pipe-name override (each constructs its
/// <c>PolicyIpcServer</c>/<c>TradeControlIpcServer</c> with the same fixed
/// <see cref="IpcPipeNames"/> constant the real Service process binds — exactly the production
/// shape), so only one fixture instance may be listening at a time per machine; scenario tests in
/// this suite therefore run sequentially against one shared-per-test fixture rather than in
/// parallel, matching xUnit's default of serializing test methods within one class.
///
/// <see cref="OrderExecutionCoordinator"/> is wired with a gateway client that always throws —
/// no scenario in this suite submits a real order (every operation here is pause/resume/emergency
/// stop/reauth, none of which reach the gateway for an empty open-orders/positions list), so a
/// working fake would be untested dead code; a throwing one fails loudly if that assumption ever
/// stops holding.
/// </summary>
internal sealed class EndToEndServiceFixture : IAsyncDisposable
{
    private readonly CancellationTokenSource _cts = new();
    private readonly List<Task> _hostedServiceTasks = [];

    public static string PolicyPipeName => IpcPipeNames.Policy;

    public static string TradeControlPipeName => IpcPipeNames.TradeControl;

    public PolicyEngine PolicyEngine { get; }

    public UserDirectory UserDirectory { get; } = new();

    public FakeOwnerCredentialVerifier CredentialVerifier { get; } = new();

    public BotStateMachine BotStateMachine { get; }

    public SafetyStateMachine SafetyStateMachine { get; } = SafetyStateMachine.CreateNormal(Instant.FromUtc(DateTimeOffset.UtcNow));

    public RecordingNotificationChannel NotificationChannel { get; } = new();

    public TimeProvider TimeProvider { get; } = TimeProvider.System;

    private EndToEndServiceFixture()
    {
        Instant startedAt = Instant.FromUtc(DateTimeOffset.UtcNow);
        PolicyEngine = new PolicyEngine(SafetyCeilings.Default, OperatingMode.Simulation, startedAt);
        BotStateMachine = BotStateMachine.CreateInitializing(startedAt);
        BotStateMachine.MarkRunning(startedAt);
    }

    public static async Task<EndToEndServiceFixture> StartAsync()
    {
        var fixture = new EndToEndServiceFixture();
        await fixture.StartHostedServicesAsync().ConfigureAwait(false);
        return fixture;
    }

    private async Task StartHostedServicesAsync()
    {
        var correlationIdAccessor = new AsyncLocalCorrelationIdAccessor();

        var policyService = new IpcPolicyHostedService(
            new PolicySettingsService(PolicyEngine),
            TimeProvider,
            NullLogger<IpcPolicyHostedService>.Instance,
            correlationIdAccessor);

        var reauthenticationService = new OwnerReauthenticationService(CredentialVerifier);
        var authorizationService = new AuthorizationService(reauthenticationService);
        var executionCoordinator = new OrderExecutionCoordinator(new ThrowingOrderGatewayClient());
        var approvalQueue = new TradeApprovalQueue();
        var tradeControlService = new TradeControlService(executionCoordinator, approvalQueue, BotStateMachine, SafetyStateMachine);
        var notificationDispatcher = new NotificationDispatcher(
            [NotificationChannel], new AlertDeduplicator(), new AlertHistory(), suppressWindow: TimeSpan.FromMinutes(15));

        var tradeControlHostedService = new IpcTradeControlHostedService(
            tradeControlService,
            authorizationService,
            reauthenticationService,
            UserDirectory,
            BotStateMachine,
            notificationDispatcher,
            TimeProvider,
            NullLogger<IpcTradeControlHostedService>.Instance,
            correlationIdAccessor);

        await StartAndWaitUntilListeningAsync(policyService).ConfigureAwait(false);
        await StartAndWaitUntilListeningAsync(tradeControlHostedService).ConfigureAwait(false);
    }

    /// <summary>Starts a <see cref="BackgroundService"/> and gives its named-pipe server a brief
    /// moment to reach <c>WaitForConnectionAsync</c> before the first client connects — mirrors
    /// every existing <c>*IpcClientServerTests</c>'s implicit assumption that the server task is
    /// scheduled promptly, made explicit here since two servers start back-to-back.</summary>
    private async Task StartAndWaitUntilListeningAsync(Microsoft.Extensions.Hosting.BackgroundService service)
    {
        await service.StartAsync(_cts.Token).ConfigureAwait(false);
        _hostedServiceTasks.Add(service.ExecuteTask ?? Task.CompletedTask);
        await Task.Delay(50).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);

        foreach (Task task in _hostedServiceTasks)
        {
            try
            {
                await task.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected: cancelling the shared token unblocks each server's WaitForConnectionAsync.
            }
        }

        _cts.Dispose();
    }

    private sealed class ThrowingOrderGatewayClient : IOrderGatewayClient
    {
        public Task<ExchangeOrderAck> PlaceOrderAsync(OrderPlacementRequest request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No E2E scenario in this suite should reach the order gateway.");

        public Task<ExchangeOrderAck?> TryGetOrderAsync(Symbol symbol, ClientOrderId clientOrderId, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No E2E scenario in this suite should reach the order gateway.");

        public Task<ExchangeOrderAck> CancelOrderAsync(Symbol symbol, ClientOrderId clientOrderId, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No E2E scenario in this suite should reach the order gateway.");
    }
}
