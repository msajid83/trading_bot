using TradingBot.Contracts.Process;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Diagnostics;
using TradingBot.Service;

// Single-instance guard runs before any hosting/DI work: if another instance already holds the
// mutex, fail fast without spinning up the host, the IPC pipe, or touching the startup marker.
using var singleInstanceGuard = new SingleInstanceGuard("TradingBot.Service");

if (!singleInstanceGuard.IsPrimaryInstance)
{
    Console.Error.WriteLine("Another instance of the TradingBot Service is already running. Exiting.");
    return;
}

// TimeProvider is the deterministic clock abstraction mandated by the coding standards.
// Production code must never call DateTime.Now / DateTimeOffset.Now / DateTime.UtcNow directly;
// everything past this bootstrap point resolves TimeProvider from DI so tests can substitute a
// fake clock. This is the composition root's one allowed direct read of the real clock, needed
// to timestamp the startup marker before the DI container exists to hand out TimeProvider itself.
TimeProvider timeProvider = TimeProvider.System;
Instant startedAtUtc = Instant.FromUtc(timeProvider.GetUtcNow());

var markerStore = new StartupMarkerStore(StartupMarkerStoreOptions.Default);
StartupMarker? previousMarker = await markerStore.LoadAsync(CancellationToken.None).ConfigureAwait(false);
bool recoveredFromUncleanShutdown = StartupMarker.DetermineIfPreviousShutdownWasUnclean(previousMarker);

string processVersion = typeof(Worker).Assembly.GetName().Version?.ToString() ?? "unknown";
StartupMarker startupMarker = StartupMarker.CreateForStartup(startedAtUtc, processVersion);
await markerStore.SaveAsync(startupMarker, CancellationToken.None).ConfigureAwait(false);

var botStateMachine = BotStateMachine.CreateInitializing(startedAtUtc);

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(options => options.ServiceName = "TradingBot");

builder.Services.AddSingleton(timeProvider);
builder.Services.AddSingleton(botStateMachine);
builder.Services.AddSingleton(startupMarker);
builder.Services.AddSingleton(markerStore);
builder.Services.AddSingleton(new StartupRecoveryInfo(recoveredFromUncleanShutdown));

builder.Services.AddHostedService<Worker>();
builder.Services.AddHostedService<IpcHealthHostedService>();

var host = builder.Build();
await host.RunAsync().ConfigureAwait(false);
