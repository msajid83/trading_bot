using System.ComponentModel;
using System.Globalization;
using System.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;
using TradingBot.Application.Account;
using TradingBot.Application.Audit;
using TradingBot.Application.Charting;
using TradingBot.Application.Configuration;
using TradingBot.Application.Dashboard;
using TradingBot.Application.Deployment;
using TradingBot.Application.Diagnostics;
using TradingBot.Application.Exchange;
using TradingBot.Application.Execution;
using TradingBot.Application.Futures;
using TradingBot.Application.MarketData;
using TradingBot.Application.Notifications;
using TradingBot.Application.Persistence;
using TradingBot.Application.Security;
using TradingBot.Application.TradeControl;
using TradingBot.Contracts.Process;
using TradingBot.Domain.Alerts;
using TradingBot.Domain.Bot;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.Deployment;
using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Futures;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Safety;
using TradingBot.Domain.Security;
using TradingBot.Infrastructure.Binance;
using TradingBot.Infrastructure.Diagnostics;
using TradingBot.Infrastructure.Diagnostics.Logging;
using TradingBot.Infrastructure.Notifications;
using TradingBot.Infrastructure.Security;
using TradingBot.Persistence;
using TradingBot.Persistence.Audit;
using TradingBot.Persistence.Backup;
using TradingBot.Persistence.Diagnostics;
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

// Stage 40: supported-Windows validation, defense-in-depth alongside the installer's own launch
// condition (which blocks installation on an unsupported OS in the first place) — copying files
// onto an unsupported machine by hand, bypassing the installer entirely, must not silently
// succeed. Checked before any hosting/DI work, the same "fail fast, before anything else" posture
// the single-instance guard above already establishes.
OperatingSystem currentOs = Environment.OSVersion;
WindowsVersionInfo currentWindowsVersion = WindowsVersionInfo.Create(currentOs.Version.Major, currentOs.Version.Minor, currentOs.Version.Build);
WindowsSupportValidationResult windowsSupport = WindowsSupportValidator.Validate(currentWindowsVersion, SupportedWindowsPolicy.Default);

if (!windowsSupport.Supported)
{
    Console.Error.WriteLine($"Unsupported Windows version: {windowsSupport.Explanation}");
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

string appDataDirectory = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TradingBot");
string logDirectory = Path.Combine(appDataDirectory, "logs");
string diagnosticsDirectory = Path.Combine(appDataDirectory, "diagnostics");
Directory.CreateDirectory(logDirectory);

// Shared with the DI container below so Worker/IpcHealthHostedService push scopes onto the exact
// accessor instance CorrelationIdEnricher reads from.
var correlationIdAccessor = new AsyncLocalCorrelationIdAccessor();

Log.Logger = CreateLogger(includeEventLog: true);

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddSerilog(dispose: true);

builder.Services.AddWindowsService(options => options.ServiceName = "TradingBot");

DbContextOptions<TradingBotDbContext> dbContextOptions = new DbContextOptionsBuilder<TradingBotDbContext>()
    .UseSqlite(persistenceOptions.ConnectionString)
    .Options;

// Reused for both the bootstrap repositories below and the DI-registered ones later, so
// everything shares one factory instance.
var dbContextFactory = new TradingBotDbContextFactory(dbContextOptions);

// Stage 40: safe update workflow — an existing database (an upgrade, not a first-ever install)
// is backed up and independently verified before any migration touches it, closing the gap the
// pre-stage-40 startup path left open (SqliteBackupService existed since stage 07 but nothing
// called it automatically). A fresh install has no existing database yet, so there is nothing
// worth backing up — skipping it avoids cluttering first-run installs with a backup of nothing.
if (File.Exists(persistenceOptions.DatabasePath))
{
    var preMigrationBackupService = new SqliteBackupService(dbContextFactory, persistenceOptions);
    string preMigrationBackupPath = preMigrationBackupService.GetDefaultBackupPath(timeProvider.GetUtcNow());
    await preMigrationBackupService.BackupAsync(preMigrationBackupPath, CancellationToken.None).ConfigureAwait(false);
}

// Apply any pending migrations before anything else touches the database.
await using (var migrationContext = new TradingBotDbContext(dbContextOptions))
{
    await migrationContext.Database.MigrateAsync().ConfigureAwait(false);
}

var startupMarkerRepository = new StartupMarkerRepository(dbContextFactory);
var auditLogRepository = new AuditLogRepository(dbContextFactory);

StartupMarker? previousMarker = await startupMarkerRepository.GetMostRecentAsync(CancellationToken.None).ConfigureAwait(false);
bool recoveredFromUncleanShutdown = StartupMarker.DetermineIfPreviousShutdownWasUnclean(previousMarker);

string processVersion = typeof(Worker).Assembly.GetName().Version?.ToString() ?? "unknown";
StartupMarker startupMarker = StartupMarker.CreateForStartup(startedAtUtc, processVersion);
await startupMarkerRepository.AppendAsync(startupMarker, CancellationToken.None).ConfigureAwait(false);

var botStateMachine = BotStateMachine.CreateInitializing(startedAtUtc);
var safetyStateMachine = SafetyStateMachine.CreateNormal(startedAtUtc);

// Below this threshold DiskSpaceReadinessCheck reports Unhealthy; below twice this, Degraded.
const long minimumFreeDiskBytes = 500L * 1024 * 1024;

// Clock drift thresholds against Binance's server time: 1s is comfortably inside the 5s
// recvWindow Binance recommends for signed requests (stage 10), so drift approaching that
// budget is worth flagging as Degraded well before a signed request would actually be rejected.
const double clockDriftDegradedMilliseconds = 1_000;
const double clockDriftUnhealthyMilliseconds = 5_000;

BinanceRestClientOptions binanceOptions = BinanceRestClientOptions.Default;
var binanceHttpClient = new HttpClient { Timeout = binanceOptions.RequestTimeout };

builder.Services.AddSingleton(timeProvider);
builder.Services.AddSingleton(botStateMachine);
builder.Services.AddSingleton(safetyStateMachine);
builder.Services.AddSingleton(startupMarker);
builder.Services.AddSingleton(new StartupRecoveryInfo(recoveredFromUncleanShutdown));
builder.Services.AddSingleton(persistenceOptions);
builder.Services.AddSingleton<IDbContextFactory<TradingBotDbContext>>(dbContextFactory);
builder.Services.AddSingleton<IStartupMarkerRepository>(startupMarkerRepository);
builder.Services.AddSingleton<IAuditLogRepository>(auditLogRepository);
builder.Services.AddSingleton<SqliteBackupService>();

builder.Services.AddSingleton<ICorrelationIdAccessor>(correlationIdAccessor);
builder.Services.AddSingleton<HeartbeatTracker>();
builder.Services.AddSingleton<ResourceSnapshotTracker>();
builder.Services.AddSingleton<IResourceMonitor>(new ProcessResourceMonitor(persistenceOptions.DatabasePath));
builder.Services.AddSingleton<IReadinessCheck, DatabaseReadinessCheck>();
builder.Services.AddSingleton<IReadinessCheck>(
    new DiskSpaceReadinessCheck(persistenceOptions.DatabasePath, minimumFreeDiskBytes));
builder.Services.AddSingleton<ReadinessService>();
builder.Services.AddSingleton<DiagnosticsManifestBuilder>();
builder.Services.AddSingleton<IDiagnosticsBundleWriter>(new DiagnosticsBundleWriter(logDirectory, diagnosticsDirectory));

builder.Services.AddSingleton(binanceOptions);
builder.Services.AddSingleton(binanceHttpClient);
builder.Services.AddSingleton<RateLimitUsageTracker>();
builder.Services.AddSingleton<ResilientHttpRequestExecutor>();
builder.Services.AddSingleton<IExchangeTimeClient, BinanceExchangeTimeClient>();
builder.Services.AddSingleton<IExchangeInfoClient, BinanceExchangeInfoClient>();
builder.Services.AddSingleton<IReadinessCheck>(sp => new ExchangeClockDriftReadinessCheck(
    sp.GetRequiredService<IExchangeTimeClient>(), clockDriftDegradedMilliseconds, clockDriftUnhealthyMilliseconds));

// Ready for later stages (market data normalization, strategies) to consume; nothing subscribes
// to a live stream at startup — a WebSocket connection is only opened once a caller enumerates
// IMarketDataStreamClient.SubscribeAsync.
builder.Services.AddSingleton<IMarketDataStreamClient, BinanceMarketDataWebSocketClient>();
builder.Services.AddSingleton<IDepthSnapshotClient, BinanceDepthSnapshotClient>();
builder.Services.AddSingleton<OrderBookSynchronizer>();

// The DPAPI-backed vault (ADR 0005) has existed since stage 04 but had no consumer until this
// stage's signed Binance calls need one; an operator populates the two credential keys via the
// existing CredentialVaultService.StoreCredentialAsync (see BinanceApiCredentialReader for the
// exact vault key names) — no new storage UI/API is added here.
builder.Services.AddSingleton(SecretVaultOptions.Default);
builder.Services.AddSingleton<ISecretVault, DpapiSecretVault>();

builder.Services.AddSingleton<IAccountClient, BinanceAccountClient>();
builder.Services.AddSingleton<IUserDataStreamClient, BinanceUserDataStreamClient>();
builder.Services.AddSingleton<UserDataEventDeduplicator>();
builder.Services.AddSingleton<IReadinessCheck, AccountPermissionReadinessCheck>();

// Ready for later stages (strategies, indicators) to consume via CandleEngine.RunAsync; nothing
// auto-subscribes at startup, matching the same "registered but dormant until called" pattern
// already used above for IMarketDataStreamClient.
builder.Services.AddSingleton<IKlineHistoryClient, BinanceKlineHistoryClient>();
builder.Services.AddSingleton(CandleEngineOptions.Default);
builder.Services.AddSingleton<CandleEngine>();

// Stage 25: order execution against Binance Spot Testnet only. This is a deliberately separate
// HttpClient/options/executor from the mainnet wiring above — BinanceRestClientOptions.Testnet
// points exclusively at https://testnet.binance.vision, uses its own credential pair
// (BinanceTestnetApiCredentialReader) read from the same DPAPI vault, and no production
// order-placement client is registered anywhere in this file, per the master prompt's "do not
// enable unrestricted live trading" rule.
BinanceRestClientOptions binanceTestnetOptions = BinanceRestClientOptions.Testnet;
var binanceTestnetHttpClient = new HttpClient { Timeout = binanceTestnetOptions.RequestTimeout };

builder.Services.AddSingleton<IOrderGatewayClient>(sp =>
{
    var testnetExecutor = new ResilientHttpRequestExecutor(
        binanceTestnetHttpClient, sp.GetRequiredService<TimeProvider>(), new RateLimitUsageTracker(),
        sp.GetRequiredService<ILoggerFactory>().CreateLogger<ResilientHttpRequestExecutor>(), binanceTestnetOptions);
    return new BinanceTestnetOrderGatewayClient(
        testnetExecutor, binanceTestnetOptions, sp.GetRequiredService<ISecretVault>(), sp.GetRequiredService<TimeProvider>());
});
builder.Services.AddSingleton<OrderExecutionCoordinator>();

// Stage 31: the dashboard needs an operating mode/policy to report and a symbol watchlist to
// scan. PolicyEngine (Application, built stage 06) has had no consumer in the Service host until
// now; it starts from the conservative base default profile (OperatingMode.Simulation, live
// trading disabled, an empty AllowedSymbols list) — the same safe-by-default posture every other
// stage in this codebase defaults to. An operator configures a real watchlist through the
// existing ConfigurationImporter/PolicyEngine.ApplyUserOverride path, not through anything new
// added in this stage.
builder.Services.AddSingleton(new PolicyEngine(SafetyCeilings.Default, OperatingMode.Simulation, startedAtUtc));
builder.Services.AddSingleton<DashboardSnapshotService>();

// Stage 32: settings editor and chart panels. PolicySettingsService/ChartDataService are thin
// facades over the already-registered PolicyEngine/IKlineHistoryClient — no new I/O ports.
builder.Services.AddSingleton<PolicySettingsService>();
builder.Services.AddSingleton<ChartDataService>();

// Stage 33: trade control, emergency actions, and approvals. UserDirectory/AuthorizationService/
// OwnerReauthenticationService (Application, built stage 09) and WindowsIdentityProvider/
// WindowsLogonOwnerCredentialVerifier (Infrastructure, built stage 09) have had no Service-host
// consumer until now, the same "wire up an already-built but previously unregistered service"
// pattern stage 31 already applied to PolicyEngine. UserDirectory starts empty — an unrecognized
// subject is denied by design (fail closed); onboarding the first Owner is a future stage's setup
// flow, not something this stage auto-provisions.
builder.Services.AddSingleton<UserDirectory>();
builder.Services.AddSingleton<IWindowsIdentityProvider, WindowsIdentityProvider>();
builder.Services.AddSingleton<IOwnerCredentialVerifier, WindowsLogonOwnerCredentialVerifier>();
builder.Services.AddSingleton<OwnerReauthenticationService>();
builder.Services.AddSingleton<AuthorizationService>();
builder.Services.AddSingleton<TradeApprovalQueue>();
builder.Services.AddSingleton<TradeControlService>();

// Stage 34: alerts, notifications, and reports. Every notification channel option defaults to
// disabled — an operator opts in by configuring a real destination (webhook URL, Telegram chat
// id, SMTP settings) and, where applicable, a credential in the DPAPI vault; nothing sends a
// message anywhere until that happens. Windows notifications are handled entirely on the Desktop
// side (Session 0 services cannot show interactive toasts), not registered here.
// A dedicated HttpClient, deliberately separate from the Binance-configured one already
// registered above (whose timeout/behavior is tuned for Binance's API, not arbitrary
// operator-supplied webhook/Telegram/WhatsApp endpoints).
var notificationHttpClient = new HttpClient();

builder.Services.AddSingleton(WebhookNotificationOptions.Disabled);
builder.Services.AddSingleton(TelegramNotificationOptions.Disabled);
builder.Services.AddSingleton(EmailNotificationOptions.Disabled);
builder.Services.AddSingleton(WhatsAppNotificationOptions.Disabled);
builder.Services.AddSingleton<INotificationChannel>(sp => new WebhookNotificationChannel(
    notificationHttpClient, sp.GetRequiredService<WebhookNotificationOptions>()));
builder.Services.AddSingleton<INotificationChannel>(sp => new TelegramNotificationChannel(
    notificationHttpClient, sp.GetRequiredService<ISecretVault>(), sp.GetRequiredService<TelegramNotificationOptions>()));
builder.Services.AddSingleton<INotificationChannel>(sp => new SmtpEmailNotificationChannel(
    sp.GetRequiredService<ISecretVault>(), sp.GetRequiredService<EmailNotificationOptions>()));
builder.Services.AddSingleton<INotificationChannel>(sp => new WhatsAppWebhookNotificationChannel(
    notificationHttpClient, sp.GetRequiredService<WhatsAppNotificationOptions>()));
builder.Services.AddSingleton<AlertDeduplicator>();
builder.Services.AddSingleton<AlertHistory>();
builder.Services.AddSingleton(sp => new NotificationDispatcher(
    sp.GetServices<INotificationChannel>(), sp.GetRequiredService<AlertDeduplicator>(), sp.GetRequiredService<AlertHistory>(),
    suppressWindow: TimeSpan.FromMinutes(15)));

// Stage 35: security hardening. TrustedSignerRegistry starts empty — fail closed, the same
// "deny by default" posture UserDirectory established for role resolution — so no strategy
// plugin or application update package verifies against it until an operator explicitly adds a
// signer. AuditIntegrityMonitor wires the audit chain's own tamper-evidence check (built in
// stage 07, never called until now) to the alerts pipeline built in stage 34.
builder.Services.AddSingleton<TrustedSignerRegistry>();
builder.Services.AddSingleton<AuditIntegrityMonitor>();

// Stage 36: resilience/chaos/performance/soak testing. ClockJumpDetector flags any backward
// movement at all, or a forward jump exceeding 5 minutes (VM resume, large NTP correction, manual
// clock change) — legitimate causes exist, but the platform should raise an alert rather than
// silently treat a multi-minute gap as a normal one-second heartbeat tick.
builder.Services.AddSingleton(new ClockJumpDetector(maxForwardJump: TimeSpan.FromMinutes(5)));
builder.Services.AddSingleton<ClockJumpMonitor>();

// Stage 37: Testnet readiness and live gating. MachineBoundUnlockRegistry starts empty — no
// unlock exists until an operator explicitly requests one through IpcLiveGatingHostedService,
// which authorizes every RequestUnlock against Permission.ActivateLiveMode before ever calling
// LiveTradingUnlockService (the same "authorize once, in the hosted service" separation
// IpcTradeControlHostedService already established for TradeControlService).
builder.Services.AddSingleton<IMachineIdentityProvider, MachineIdentityProvider>();
builder.Services.AddSingleton<MachineBoundUnlockRegistry>();
builder.Services.AddSingleton<LiveTradingUnlockService>();
builder.Services.AddSingleton<LiveTradingAutoRevocationMonitor>();

// Stage 38: Optional USDS-M Futures Testnet foundation — market-data/account read adapters
// only. This is a deliberately separate HttpClient/options/executor from every wiring above,
// pointed exclusively at BinanceRestClientOptions.FuturesTestnet
// (https://testnet.binancefuture.com) with its own credential pair
// (BinanceFuturesTestnetApiCredentialReader) read from the same DPAPI vault. No futures
// order-execution client is registered anywhere in this file — SafetyCeilings.
// FuturesTradingPermitted stays hard-coded false (see SafetyCeilings.cs), so
// FuturesTradingGateEvaluator always denies, and no code path in this codebase can submit a
// futures order, per the master prompt's "futures remain disabled until separately approved"
// rule. The executor is shared, lazily constructed on first resolution, across all four
// read-only futures clients below, the same manual-construction idiom stage 25's Testnet order
// gateway already established for a second BinanceRestClientOptions/ResilientHttpRequestExecutor
// pairing that can't be registered as its own unkeyed DI singleton.
BinanceRestClientOptions binanceFuturesTestnetOptions = BinanceRestClientOptions.FuturesTestnet;
var binanceFuturesTestnetHttpClient = new HttpClient { Timeout = binanceFuturesTestnetOptions.RequestTimeout };
ResilientHttpRequestExecutor? binanceFuturesTestnetExecutor = null;

ResilientHttpRequestExecutor GetBinanceFuturesTestnetExecutor(IServiceProvider sp) => binanceFuturesTestnetExecutor ??= new ResilientHttpRequestExecutor(
    binanceFuturesTestnetHttpClient, sp.GetRequiredService<TimeProvider>(), new RateLimitUsageTracker(),
    sp.GetRequiredService<ILoggerFactory>().CreateLogger<ResilientHttpRequestExecutor>(), binanceFuturesTestnetOptions);

builder.Services.AddSingleton<IFuturesExchangeInfoClient>(sp => new BinanceFuturesExchangeInfoClient(
    GetBinanceFuturesTestnetExecutor(sp), binanceFuturesTestnetOptions,
    sp.GetRequiredService<ILoggerFactory>().CreateLogger<BinanceFuturesExchangeInfoClient>()));
builder.Services.AddSingleton<IFuturesMarkPriceClient>(sp => new BinanceFuturesMarkPriceClient(
    GetBinanceFuturesTestnetExecutor(sp), binanceFuturesTestnetOptions));
builder.Services.AddSingleton<IFuturesFundingRateClient>(sp => new BinanceFuturesFundingRateClient(
    GetBinanceFuturesTestnetExecutor(sp), binanceFuturesTestnetOptions));
builder.Services.AddSingleton<IFuturesOpenInterestClient>(sp => new BinanceFuturesOpenInterestClient(
    GetBinanceFuturesTestnetExecutor(sp), binanceFuturesTestnetOptions));
builder.Services.AddSingleton<IFuturesAccountClient>(sp => new BinanceFuturesAccountClient(
    GetBinanceFuturesTestnetExecutor(sp), binanceFuturesTestnetOptions, sp.GetRequiredService<ISecretVault>(), sp.GetRequiredService<TimeProvider>()));
builder.Services.AddSingleton(SafetyCeilings.Default);
builder.Services.AddSingleton<FuturesTradingGateService>();

// Stage 39: Optional futures risk and execution — leverage caps, liquidation distance,
// maintenance margin, reduce-only exits, funding-aware edge, and futures circuit breakers.
// FuturesRiskParameters/FuturesCircuitBreakerParameters use their conservative Default
// instances; no futures order-execution client is registered here either, for the same reason
// stage 38's comment above states — FuturesRiskEvaluationService and FuturesCircuitBreakerService
// exist for a future, separately-approved stage's execution path to call, not for anything in
// this build to call automatically.
builder.Services.AddSingleton(FuturesRiskParameters.Default);
builder.Services.AddSingleton<FuturesRiskEvaluationService>();
builder.Services.AddSingleton(FuturesCircuitBreakerParameters.Default);
builder.Services.AddSingleton<FuturesCircuitBreakerService>();

// Stage 40: installer, upgrade/repair/uninstall/rollback, safe update workflow, and
// supported-Windows validation. SafeUpdateOrchestrator exists for the installer's own custom
// action (or a future update-checker stage) to call before ever applying an update in place — no
// production code in this build calls it automatically, the same "registered but dormant until
// called" posture stage 38/39's futures services already have.
builder.Services.AddSingleton(SupportedWindowsPolicy.Default);
builder.Services.AddSingleton<IDatabaseBackupPort, SqliteBackupDatabasePort>();
builder.Services.AddSingleton(sp => new SafeUpdateOrchestrator(
    sp.GetRequiredService<IDatabaseBackupPort>(), sp.GetRequiredService<TrustedSignerRegistry>(),
    sp.GetRequiredService<SupportedWindowsPolicy>(), typeof(Worker).Assembly.GetName().Version ?? new Version(0, 0, 0)));

builder.Services.AddHostedService<Worker>();
builder.Services.AddHostedService<IpcHealthHostedService>();
builder.Services.AddHostedService<IpcDashboardHostedService>();
builder.Services.AddHostedService<IpcPolicyHostedService>();
builder.Services.AddHostedService<IpcChartHostedService>();
builder.Services.AddHostedService<IpcTradeControlHostedService>();
builder.Services.AddHostedService<IpcAlertsHostedService>();
builder.Services.AddHostedService<AuditIntegrityMonitorHostedService>();
builder.Services.AddHostedService<ClockJumpMonitorHostedService>();
builder.Services.AddHostedService<IpcLiveGatingHostedService>();
builder.Services.AddHostedService<LiveTradingAutoRevocationMonitorHostedService>();

var host = builder.Build();
await host.RunAsync().ConfigureAwait(false);

// Windows Event Log source creation (manageEventSource: true) requires administrator rights the
// first time a given source name is used; normally the stage 40 installer pre-creates it while
// elevated. If this process isn't elevated and the source doesn't exist yet, CreateLogger() below
// throws while materializing the EventLog sink — caught here so a diagnostics nicety can never
// take down the whole Service; file and console logging still capture everything regardless.
Serilog.ILogger CreateLogger(bool includeEventLog)
{
    try
    {
        return BuildLoggerConfiguration(includeEventLog).CreateLogger();
    }
    catch (Exception ex) when (includeEventLog && ex is SecurityException or UnauthorizedAccessException or Win32Exception)
    {
        Console.Error.WriteLine(
            $"Windows Event Log sink unavailable (source creation requires admin rights on first run): {ex.Message}");
        return BuildLoggerConfiguration(includeEventLog: false).CreateLogger();
    }
}

LoggerConfiguration BuildLoggerConfiguration(bool includeEventLog)
{
    LoggerConfiguration configuration = new LoggerConfiguration()
        .MinimumLevel.Information()
        .Enrich.FromLogContext()
        .Enrich.With(new CorrelationIdEnricher(correlationIdAccessor))
        .Enrich.With<RedactingEnricher>()
        .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
        .WriteTo.File(
            new CompactJsonFormatter(),
            Path.Combine(logDirectory, "tradingbot-.log"),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 31);

    return includeEventLog
        ? configuration.WriteTo.EventLog(
            "TradingBot", manageEventSource: true, restrictedToMinimumLevel: LogEventLevel.Warning,
            formatProvider: CultureInfo.InvariantCulture)
        : configuration;
}
