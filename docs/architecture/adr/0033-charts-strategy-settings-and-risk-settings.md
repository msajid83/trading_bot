# ADR 0033: Charts, Strategy Settings, and Risk Settings

## Status

Accepted

## Context

Stage 32's objective names eight concerns: charts, trade markers, setting editors, strategy/risk
thresholds, policy-source display, validation, history, and rollback. Unlike stage 31's dashboard,
most of the backing logic this stage needs already existed, unused, from stage 06:
`Application.Configuration.PolicyEngine` already tracks an append-only, versioned change history
(`ConfigurationChangeRecord`) and already supports both applying an operator override
(`ApplyUserOverride`) and rolling back to any prior version (`Rollback`). `EffectiveSetting<T>`'s
own doc comment already names the exact requirement this stage delivers: "Surfaced to the UI so an
operator can see... whether a limit is the conservative built-in default, a mode-specific profile,
their own override, or was silently pulled back to a safety ceiling." Stage 31 registered
`PolicyEngine` in the Service host for the first time but built no UI around it. This stage is
that UI.

Charts are different: nothing in the codebase renders a candlestick chart yet, and — as
established in stage 31's ADR 0032 — no persisted trade history exists anywhere, so "trade
markers" has no real data source to draw from yet either.

## Decision

### `PolicySettingsService` is a thin facade; `PolicyEngine` does the real work

`Application.Configuration.PolicySettingsService` adds nothing to `PolicyEngine`'s own logic — it
converts raw operator input (a decimal, a comma-separated symbol list) into the Domain value
objects an override needs (`Percentage`, `Symbol`), catches the `ArgumentException` that
construction or a nonexistent rollback target can throw, and reports a `PolicyChangeResult`
instead of letting the exception propagate. Every clamping decision (a risk percent over the
ceiling, live trading outside a real-order mode) still happens entirely inside `PolicyEngine`,
unchanged — this stage never duplicates that logic.

### One policy pipe, three operations, not three pipes

`PolicyRequest.Operation` ("Query", "ApplyOverride", "Rollback") dispatches to
`PolicySettingsService` from a single `PolicyIpcServer`/`PolicyIpcClient` pair, rather than one
pipe per operation. All three share the same response shape (a snapshot or an error) and are never
issued concurrently by one operator action, so the transport-per-operation split stage 31 used for
Health vs. Dashboard (genuinely different latency profiles) doesn't apply here.

### Charts are real, on-demand OHLCV; trade markers are honestly always empty

`Application.Charting.ChartDataService` fetches real historical candles via the already-wired
`IKlineHistoryClient` for whatever symbol the operator requests — the same port
`Dashboard.DashboardSnapshotService`'s scanner panel already uses. `ChartResponse.TradeMarkers` is
always an empty list with `TradeMarkersAvailable = false` and an explanatory reason, composed
directly in `IpcChartHostedService` rather than threaded through an Application-level type that
would only ever hold one value — the same "honest, minimal contract" reasoning ADR 0032 already
established for the dashboard's exposure/P&L panels, applied identically here. The DTO shape
(`TradeMarkerDto`) is nonetheless complete, so a future stage that adds persisted trade history
only needs to populate this field, not design it.

### Candlestick rendering is hand-written pixel geometry, not a charting library

`Desktop.Charting.ChartRenderer.BuildCandleShapes` is a pure, static, unit-testable function that
converts a candle series into pixel-space `CandleShape`s (X/Y/Width/Height for a body rectangle and
a wick) for a fixed-size WPF canvas. This follows the same precedent `Mvvm/ObservableObject` and
`Mvvm/RelayCommand` already set in stage 07 — hand-written MVVM plumbing rather than a new
third-party dependency — extended here to charting: the Desktop project's actual charting need (one
simple OHLC candlestick view) doesn't justify a new package dependency, and keeping the geometry
computation in a plain static class (not code-behind) satisfies the coding standards' "no WPF
business logic in code-behind" rule while remaining fully testable without a UI thread.

### `MainWindow` becomes a `TabControl`; each tab gets its own view model

`MainViewModel` (Dashboard, stage 31) is unchanged. `ChartViewModel` and `SettingsViewModel` are
new, independent view models, each owning its own IPC client and refresh command, wired to their
own `TabItem`'s root element via `MainWindow`'s constructor rather than folded into
`MainViewModel`. Continuing to grow one view model indefinitely (it already had ~25 properties
after stage 31) trades short-term wiring simplicity for long-term unmaintainability; splitting now,
while there are only three natural concerns (dashboard, chart, settings), keeps each view model
focused and independently testable.

### Client-side parsing failures never reach the wire; server-side failures never throw

`SettingsViewModel` parses every numeric text-box input before constructing a `PolicyRequest` —
a malformed number is reported immediately (`"Invalid input: ..."`) without a round trip. A
request that *is* sent but fails validation (e.g. a malformed symbol, a rollback target that
doesn't exist) comes back as `PolicyResponse.Success = false` with `ErrorMessage`, surfaced the
same way — an operator never sees a raw exception from either failure mode.

## Consequences

- New `TradingBot.Application.Configuration` types (3 files): `PolicyOverrideRequest`,
  `PolicyChangeResult`, `PolicySettingsService`.
- New `TradingBot.Application.Charting` namespace (3 files): `ChartCandle`, `ChartSnapshot`,
  `ChartDataService`.
- New Contracts.Ipc types (11 files): `EffectiveSettingDto`, `PolicyChangeRecordDto`,
  `PolicySnapshotDto`, `PolicyRequest`, `PolicyResponse`, `IPolicyIpcClient`/`PolicyIpcClient`/
  `PolicyIpcServer`; `ChartRequest`, `ChartCandleDto`, `TradeMarkerDto`, `ChartResponse`,
  `IChartIpcClient`/`ChartIpcClient`/`ChartIpcServer`; two new pipe names
  (`IpcPipeNames.Policy`, `IpcPipeNames.Chart`).
- `TradingBot.Service`: new `IpcPolicyHostedService`/`IpcChartHostedService` (mirror
  `IpcDashboardHostedService`'s Application-result-to-wire-DTO mapping pattern);
  `Program.cs` registers `PolicySettingsService`/`ChartDataService` as thin facades over the
  already-registered `PolicyEngine`/`IKlineHistoryClient`.
- `TradingBot.Desktop`: new `ChartViewModel`, `SettingsViewModel`, `Charting.ChartRenderer`,
  `Charting.CandleShape`, `Charting.BullishToBrushConverter`; `MainWindow` restructured into a
  three-tab `TabControl` (Dashboard/Chart/Settings); `MainWindow`'s constructor now takes all
  three view models, wired in `App.xaml.cs`.
- No changes to any Domain type; `PolicyEngine` itself is completely unchanged — this stage is
  purely a UI/IPC layer over logic that already existed and was already tested.
- 46 new tests across four projects (`PolicySettingsServiceTests` — Application, 7;
  `ChartDataServiceTests` — Application, 4; `PolicyIpcClientServerTests`/`ChartIpcClientServerTests`
  — Contracts, 7; `ChartRendererTests`/`ChartViewModelTests`/`SettingsViewModelTests` — Desktop, 28),
  covering normal, boundary, failure, concurrency, and recovery scenarios with hand-verified
  candlestick geometry. Full solution: 1552 tests passing, 0 warnings, 0 errors;
  `TradingBot.ArchitectureTests` unchanged at 9 tests.

## Alternatives Considered

- **Three separate pipes for query/apply-override/rollback** — rejected: all three share the same
  response shape and are never issued concurrently within one operator action; one pipe with an
  `Operation` discriminator is less transport boilerplate for no loss of clarity.
- **A third-party WPF charting library** — rejected: the actual need (one OHLC candlestick view,
  no zoom/pan/indicator-overlay requirements yet) doesn't justify a new dependency, and the
  codebase already has a precedent (`Mvvm/ObservableObject`/`RelayCommand`) for hand-writing small,
  focused UI plumbing instead of pulling in a package for it.
- **Fabricating placeholder trade markers (e.g., synthetic markers derived from candle extremes)**
  so the chart "looks complete"** — rejected: this would misrepresent what actually happened,
  directly violating "no fake production logic"; an honest, structurally-complete-but-empty
  `TradeMarkerDto` list is the same choice ADR 0032 already made for every other not-yet-available
  dashboard panel.
- **Folding Chart/Settings into the existing `MainViewModel`** — rejected: `MainViewModel` already
  grew to ~25 properties after stage 31; three genuinely separate concerns (dashboard, chart,
  settings) are clearer and more testable as three view models than one that keeps expanding.
- **Having `PolicySettingsService` re-implement clamping/validation instead of delegating to
  `PolicyEngine`** — rejected: `PolicyEngine`'s clamping logic is already built, tested (stage 06),
  and the sole source of truth for what's safe; duplicating any part of it here would risk the two
  copies silently drifting apart.
