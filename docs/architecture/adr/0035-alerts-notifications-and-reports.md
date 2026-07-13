# ADR 0035: Alerts, Notifications, and Reports

## Status

Accepted

## Context

Stage 34's objective — "Windows, email, Telegram, webhook and optional WhatsApp adapters plus
P&L/risk reports and alert deduplication" — is five new adapters, a report builder, and a
dedup mechanism, none of which existed anywhere in the codebase before this stage. Unlike stage 33,
there was no pre-existing, unused Domain machinery to wire up: this is genuinely new capability,
though it reuses several established shapes rather than inventing new ones — the "one pipe, one
`Operation`-discriminated request/response" IPC pattern (Health/Dashboard/Policy/TradeControl), the
"honest, minimal contract" convention (report unavailable with a reason string rather than a
fabricated value), and stage 28's `Backtesting.BacktestTrade`/`EquityCurvePoint` types, which
already expose exactly the shape a P&L report needs.

## Decision

### `AlertDeduplicator` is a time-windowed suppressor, not an exact-value dedup — deliberately a
### different mechanism from `Account.UserDataEventDeduplicator`

A repeatedly-firing alert condition (e.g. "daily loss limit exceeded" on consecutive ticks) is
expected and desirable to observe once, then suppress for a while — not deduplicate by exact
structural equality the way `UserDataEventDeduplicator` deduplicates literal repeated exchange
events. `AlertDeduplicator.ShouldSend` keys on `Alert.DedupeKey` (a stable string identifying the
underlying condition, not the specific occurrence) and tracks only the last-allowed timestamp per
key; two alerts sharing a `DedupeKey` are suppressed until `suppressWindow` has elapsed since the
last one was let through, which is measured from the last *allowed* send, not the first — so the
window slides forward with the operator's actual notification cadence.

### `NotificationDispatcher.DispatchAsync` fans out to every channel; one failure never blocks the
### rest — the same pattern `TradeControlService.TriggerEmergencyStopAsync` already established

Every `INotificationChannel` is attempted regardless of whether an earlier channel threw or
returned a failure result; results are collected into `AlertDispatchResult` rather than short-
circuiting on the first problem. An alert is recorded into `AlertHistory` unconditionally —
including when it is suppressed by the deduplicator — so the Alerts tab's history view reflects
every alert actually raised, not only the ones that reached a channel.

### Every notification channel option defaults to disabled; a missing credential returns a graceful
### `NotificationSendResult.Failed`, never a thrown exception

`WebhookNotificationOptions.Disabled`/`TelegramNotificationOptions.Disabled`/
`EmailNotificationOptions.Disabled`/`WhatsAppNotificationOptions.Disabled` are the hard defaults
registered in `Program.cs` — nothing sends anywhere until an operator explicitly configures a real
destination. Unlike `Binance.BinanceApiCredentialReader` (which throws
`AccountCredentialsNotConfiguredException` when Binance credentials are missing, since Binance
connectivity is core to the platform functioning at all), the new `TelegramBotCredentialReader`
and `SmtpCredentialReader` return `null` on a missing/blank credential: a notification channel is
inherently best-effort auxiliary infrastructure, and `INotificationChannel.SendAsync` must never
let a configuration gap become an unhandled exception that could interrupt anything else in the
dispatch fan-out.

### BCL over third-party packages, consistent with this codebase's established preference

`SmtpEmailNotificationChannel` uses `System.Net.Mail.SmtpClient` (built into the BCL) rather than
MailKit or another NuGet package, despite Microsoft's own documentation nudging toward MailKit for
new code; `TelegramNotificationChannel` and `WhatsAppWebhookNotificationChannel` use plain
`HttpClient.PostAsJsonAsync` against each provider's plain HTTPS API rather than a vendor SDK. This
mirrors ADR 0032's decision to hand-roll WPF chart rendering instead of taking a charting library
dependency: the BCL is genuinely sufficient for a POST request and an SMTP send, and every new
package is a new supply-chain surface and version to track.

### A dedicated `HttpClient` for notification channels, not the Binance-configured one

`Program.cs` already registers exactly one bare `HttpClient` singleton
(`AddSingleton(binanceHttpClient)`), timeout-tuned for Binance's API. Registering
`WebhookNotificationChannel`/`TelegramNotificationChannel`/`WhatsAppWebhookNotificationChannel` via
a bare `AddSingleton<INotificationChannel, X>()` would have resolved each constructor's `HttpClient`
parameter from that same Binance-specific instance — a layering violation, since an operator's
webhook/Telegram/WhatsApp endpoint has nothing to do with Binance's connectivity requirements. A
separate `notificationHttpClient` is constructed and passed via explicit factory-lambda
registrations for the three HTTP-based channels instead.

### `PerformanceReportBuilder` takes raw `BacktestTrade`/`EquityCurvePoint` lists, not a higher-level
### result type

Both `Backtesting.BacktestResult` (stage 28) and `PaperTrading.SimulatedLedgerSnapshot` (stage 30)
already expose exactly the `IReadOnlyList<BacktestTrade>`/`IReadOnlyList<EquityCurvePoint>` shape a
P&L report needs. `PerformanceReportBuilder.Build` takes those raw types directly rather than
either higher-level result type, so it has zero dependency on either and works identically for a
backtest result or a paper-trading snapshot without an adapter. Its max-drawdown computation is a
deliberate duplication of `BacktestResult.MaxDrawdownPercent`'s own logic — the same formula, since
`PerformanceReportBuilder` has no `BacktestResult` instance to delegate to when called from a
`SimulatedLedgerSnapshot`.

### `"GenerateReport"` always reports unavailable — the same honest-minimal-contract gap ADR 0032/
### 0033/0034 already documented, extended to this stage's own new case

No live orchestration loop or persisted trade/order/position history exists anywhere in this
codebase yet (confirmed again for this stage). `IpcAlertsHostedService`'s `GenerateReport` handler
always returns `ReportAvailable = false` with a specific reason string rather than fabricating a
report from nothing — `PerformanceReportBuilder` itself is real, complete, and fully tested
directly; it simply has no live trade history to build from until a future stage adds one.

### `IpcTradeControlHostedService.EmergencyStop` raises the one genuine, live-triggered `Alert` in
### this build

Every other alert source in this stage is a real but currently unfired mechanism — there is no
live risk/circuit-breaker/reconciliation loop yet to raise alerts from. A successful emergency stop
is the one action in the current codebase that is both live and already wired to a real trigger
path (an operator's IPC request), so `HandleEmergencyStopAsync` constructs an
`Alert.Create(AlertSeverity.Critical, AlertCategory.TradeControl, ...)` and dispatches it through
`NotificationDispatcher` after the stop completes, mirroring how stage 33's `EmergencyStopResult`
was "real but empty" until this stage gave it exactly one live caller to demonstrate the full path
end to end.

### `WindowsToastNotifier` lives entirely on the Desktop side

A Windows Service running in Session 0 has no desktop to show a toast on. `WindowsToastNotifier`
(`System.Windows.Forms.NotifyIcon.ShowBalloonTip`) is instantiated only in `App.xaml.cs`, and
`AlertsViewModel` calls it once per newly-seen alert (tracked by `AlertId`, never re-toasting an
alert already shown across repeated `RefreshAsync` polls) — the same "hasn't seen this specific
occurrence yet" bookkeeping `TradeControlViewModel` does for pending approvals, applied here to
alert notifications instead. `TradingBot.Desktop.csproj` enables `UseWindowsForms`, which
implicitly global-usings `System.Windows.Forms`/`System.Drawing` and collides with WPF's
`System.Windows`/`System.Windows.Media` for several type names (`Application`, `MessageBox`,
`Brush`); rather than qualifying every WPF call site across the project, those two implicit usings
are removed for this project (`<Using Remove="System.Windows.Forms" />` /
`<Using Remove="System.Drawing" />`), so only `WindowsToastNotifier.cs` — the sole WinForms
consumer — needs its own explicit `using` directives.

## Consequences

- New `Domain.Alerts` namespace: `AlertSeverity`, `AlertCategory`, `AlertId`, `Alert`,
  `AlertDeduplicator`.
- New `Domain.Reporting` namespace: `PerformanceReport`, `PerformanceReportBuilder`.
- New `Application.Notifications` namespace: `NotificationSendResult`, `INotificationChannel`,
  `AlertDispatchResult`, `AlertHistory`, `NotificationDispatcher`.
- New `Infrastructure.Notifications` namespace (10 files): options + credential readers + channel
  implementations for webhook, Telegram, email (SMTP), and WhatsApp.
- New Contracts.Ipc types: `AlertDto`, `PerformanceReportDto`, `AlertsRequest`, `AlertsResponse`,
  `IAlertsIpcClient`/`AlertsIpcClient`/`AlertsIpcServer`; one new pipe (`IpcPipeNames.Alerts`).
- `TradingBot.Service`: new `IpcAlertsHostedService`; `Program.cs` registers a dedicated
  `notificationHttpClient`, all four notification channel options (disabled by default), all four
  `INotificationChannel` implementations, `AlertDeduplicator`, `AlertHistory`,
  `NotificationDispatcher` (15-minute suppress window), and hosts `IpcAlertsHostedService`.
  `IpcTradeControlHostedService` gains a `NotificationDispatcher` dependency and raises a
  `Critical`/`TradeControl` alert on every successful `EmergencyStop`.
- `TradingBot.Desktop`: new `AlertsViewModel`, `Notifications.WindowsToastNotifier`,
  `Converters.NullToVisibilityConverter`, and a fifth `MainWindow` tab (recent-alerts grid,
  performance-report panel). `TradingBot.Desktop.csproj` enables `UseWindowsForms` and removes the
  two implicit usings that collide with WPF.
- 82 new tests across five projects (`AlertTests`/`AlertDeduplicatorTests`/
  `PerformanceReportBuilderTests` — Domain; `NotificationDispatcherTests`/`AlertHistoryTests` —
  Application; `AlertsIpcClientServerTests` — Contracts; six notification-channel/credential-reader
  test classes — Infrastructure; `AlertsViewModelTests` — Desktop), covering normal, boundary,
  failure, concurrency, and recovery scenarios. Full solution: 1683 tests passing, 0 warnings, 0
  errors; `TradingBot.ArchitectureTests` unchanged at 9 tests.

## Alternatives Considered

- **Exact-value alert deduplication, reusing `UserDataEventDeduplicator`'s mechanism** — rejected: a
  recurring alert condition firing on every tick is the expected case a notification system must
  suppress, not treat as a set of distinct events; a time-windowed suppressor keyed on a stable
  condition identifier is the correct mechanism, not exact structural-equality dedup.
- **`TelegramBotCredentialReader`/`SmtpCredentialReader` throwing on a missing credential, mirroring
  `BinanceApiCredentialReader`** — rejected: Binance connectivity is core to the platform; a missing
  notification credential is a configuration gap in optional, best-effort auxiliary infrastructure
  and must resolve to a graceful `NotificationSendResult.Failed`, never an unhandled exception that
  could interrupt the rest of a `NotificationDispatcher` fan-out.
  - **A vendor SDK (MailKit, a Telegram Bot SDK, a WhatsApp Business SDK)** — rejected: each channel
  is a single, simple HTTPS request the BCL already covers (`SmtpClient`, `HttpClient`); a package
  dependency is unjustified supply-chain surface for functionality this thin.
- **Reusing the Binance `HttpClient` singleton for the new HTTP-based channels** — rejected: a
  layering violation (an operator's arbitrary webhook/Telegram/WhatsApp endpoint has no relationship
  to Binance's own timeout/retry tuning); a dedicated `HttpClient` is registered instead.
- **`PerformanceReportBuilder` taking a `BacktestResult` or `SimulatedLedgerSnapshot` parameter**
  — rejected: both already expose the exact raw-list shape the builder needs; taking either directly
  would create an unnecessary dependency on one specific result type and require an adapter for the
  other.
- **Fabricating a synthetic report when no live trade history exists, "so the UI has something to
  show"** — rejected: directly contradicts the established honest-minimal-contract convention;
  `ReportAvailable = false` with a specific reason is the same pattern every other panel in this
  codebase already uses for a genuinely absent live data source.
- **Hosting `WindowsToastNotifier` in the Service instead of the Desktop** — rejected: a Windows
  Service runs in Session 0 with no desktop to display a toast on; only the interactive Desktop
  process can show one, so the Service's responsibility ends at recording/dispatching the alert.
