using Microsoft.EntityFrameworkCore;
using TradingBot.Application.Persistence;
using TradingBot.Contracts.Process;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Primitives;
using TradingBot.Persistence;
using TradingBot.Persistence.Audit;
using TradingBot.Persistence.Backup;
using TradingBot.Persistence.Options;
using TradingBot.Persistence.StartupMarkers;
using TradingBot.Service;

// Single-instance guard runs before any hosting/DI work: if another instance already holds the
// mutex, fail fast without spinning up the host, the database, or the IPC pipe.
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

PersistenceOptions persistenceOptions = PersistenceOptions.Default;
DbContextOptions<TradingBotDbContext> dbContextOptions = new DbContextOptionsBuilder<TradingBotDbContext>()
    .UseSqlite(persistenceOptions.ConnectionString)
    .Options;

// Apply any pending migrations before anything else touches the database.
await using (var migrationContext = new TradingBotDbContext(dbContextOptions))
{
    await migrationContext.Database.MigrateAsync().ConfigureAwait(false);
}

// Reused for both the bootstrap repositories below and the DI-registered ones later, so
// everything shares one factory instance.
var dbContextFactory = new TradingBotDbContextFactory(dbContextOptions);

var startupMarkerRepository = new StartupMarkerRepository(dbContextFactory);
var auditLogRepository = new AuditLogRepository(dbContextFactory);

StartupMarker? previousMarker = await startupMarkerRepository.GetMostRecentAsync(CancellationToken.None).ConfigureAwait(false);
bool recoveredFromUncleanShutdown = StartupMarker.DetermineIfPreviousShutdownWasUnclean(previousMarker);

string processVersion = typeof(Worker).Assembly.GetName().Version?.ToString() ?? "unknown";
StartupMarker startupMarker = StartupMarker.CreateForStartup(startedAtUtc, processVersion);
await startupMarkerRepository.AppendAsync(startupMarker, CancellationToken.None).ConfigureAwait(false);

var botStateMachine = BotStateMachine.CreateInitializing(startedAtUtc);

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(options => options.ServiceName = "TradingBot");

builder.Services.AddSingleton(timeProvider);
builder.Services.AddSingleton(botStateMachine);
builder.Services.AddSingleton(startupMarker);
builder.Services.AddSingleton(new StartupRecoveryInfo(recoveredFromUncleanShutdown));
builder.Services.AddSingleton(persistenceOptions);
builder.Services.AddSingleton<IDbContextFactory<TradingBotDbContext>>(dbContextFactory);
builder.Services.AddSingleton<IStartupMarkerRepository>(startupMarkerRepository);
builder.Services.AddSingleton<IAuditLogRepository>(auditLogRepository);
builder.Services.AddSingleton<SqliteBackupService>();

builder.Services.AddHostedService<Worker>();
builder.Services.AddHostedService<IpcHealthHostedService>();

var host = builder.Build();
await host.RunAsync().ConfigureAwait(false);
