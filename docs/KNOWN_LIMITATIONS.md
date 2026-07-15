# Known Limitations

A consolidated list of gaps already documented in individual ADRs and doc comments across this
codebase, gathered here so they don't have to be rediscovered by reading 42 ADRs one at a time.
None of these are silently accepted — each is a documented, deliberate scope boundary, not an
oversight discovered after the fact.

## Trading scope

- **No futures order-execution path.** `Domain.Futures`/`Application.Futures` (risk engine,
  circuit breaker, trading gate) and the Testnet read-only clients
  (`Infrastructure.Binance.BinanceFutures*Client` — account, exchange-info, mark price, funding
  rate, open interest) are fully built and tested, but there is no futures order-placement gateway
  client anywhere in this codebase. Futures trading is also hard-gated off by
  `Domain.Futures.FuturesTradingGateEvaluator` and remains disabled until separately approved per
  the master prompt, independent of this execution-path gap.
- **No open orders/positions tracking in the Service.** There is no live orchestration loop or
  persisted open-order/open-position store yet — `IpcTradeControlHostedService.HandleEmergencyStopAsync`
  documents this directly: an emergency stop cancels/closes an honestly empty list. The mechanism
  is real and complete; it has nothing to act on yet in this build.
- **`GetRolloutReadiness` always reports unavailable.** `RolloutReadinessService.Evaluate` (the
  pure orchestration of walk-forward/paper/Testnet-soak/shadow-mode gate criteria) is fully built
  and tested, but nothing in `Service/Program.cs` yet collects and persists the live evidence
  (`WalkForwardResult`, `PerformanceReport`, `ShadowDecisionRecord` history) it needs — see
  `IpcLiveGatingHostedService`'s own doc comment.

## Durability

Several stores are in-memory-only for this build — they reset to their startup defaults on every
Service restart:

- `PolicyEngine.History` (configuration change history/rollback) — durable, tamper-evident
  persistence is a future stage.
- `Application.Security.OwnerReauthenticationService`'s pending challenge state.
- `Application.TradeControl.TradeApprovalQueue` (pending operator-approval trade intents).
- `Domain.Security.TrustedSignerRegistry` and `Application.Security.UserDirectory` (both start
  empty on every restart — an Owner must re-onboard every user and re-add every trusted signer
  after a restart; this is the same fail-closed default the platform applies everywhere else, but
  it does mean a restart is operationally disruptive, not just a state reset).

By contrast, the audit log (`Persistence.Audit.AuditLogRepository`), the policy database itself,
and account/order history are all durable EF Core/SQLite-backed stores — only the items listed
above are in-memory.

## Security

- **Installer code signing is development/test-only.** `build/New-DevCodeSigningCertificate.ps1`
  generates a local self-signed certificate; a production release needs a CA-issued code-signing
  certificate instead (documented in that script's own doc comment).
- **`NuGet.config`'s `signatureValidationMode`** is set to a mode documented as a deliberate,
  explicit trade-off in ADR 0036 rather than the strictest possible setting — see that ADR for the
  reasoning.
- **Futures risk calculations use a single-tier maintenance-margin-rate approximation** rather
  than Binance's full tiered margin schedule (`Domain.Futures` risk calculators, stage 39) — safe
  in the conservative direction (tends to overstate required margin, not understate it), but not a
  byte-for-byte replica of Binance's actual tiered schedule.

## Operational

- **Vulnerability scanning depends on network access** to the NuGet advisory feed
  (`build/scan-vulnerabilities.ps1`) and reflects the feed's state only at the moment it was run —
  see [`docs/security/SECURITY_EVIDENCE.md`](security/SECURITY_EVIDENCE.md) for the most recent
  run's results and date.
- **No SAST or container/OS-level scanning** is part of this build's security tooling — out of
  scope for a Windows Service/WPF desktop application (not a containerized service).
- **The end-to-end test suite (`tests/TradingBot.EndToEnd.Tests`) covers two IPC channels**
  (Policy, TradeControl) in cross-channel scenarios, not all seven (Health, Dashboard, Policy,
  Chart, TradeControl, Alerts, LiveGating) — chosen because these two together were sufficient to
  drive a genuine multi-channel operator scenario (policy change → emergency stop → state
  verification) without requiring a full Binance-client-backed `DashboardSnapshotService` in the
  test fixture. Extending coverage to the remaining channels is straightforward given the existing
  `EndToEndServiceFixture` pattern.
