# User Guide

Audience: an operator running the TradingBot Desktop control plane day to day. This guide
assumes the Windows Service is already installed and running — see the
[admin guide](admin-guide.md) for installation and configuration.

**This software cannot guarantee profitability.** Live trading is disabled by default and can
only be reached through the mandatory Simulation → Backtest → Walk-forward → Paper → Testnet →
Live shadow → Manual micro-size live → Capped autonomous live progression
(`docs_governance/09_Operational_Safety_Policy.md`). Nothing in the Desktop app can skip that
progression.

## Starting the Desktop app

Launch `TradingBot.Desktop.exe` (via the Start Menu shortcut the installer creates, or directly
from the install directory). The Desktop app never talks to Binance or holds credentials itself —
every screen is a thin view over the Windows Service, reached exclusively through named-pipe IPC
running under your own Windows account. If the Service isn't running, every tab will show
connection errors instead of data; start the Service (see the admin guide) first.

## Dashboard tab

Your at-a-glance operational view: bot state (Initializing/Running/Paused/Halted/
EmergencyStopped), safety posture (Normal/Degraded/Halted/EmergencyStopped/Recovering), data
freshness per symbol (last candle age, staleness flag), account/exchange readiness, and the
currently active operating mode. If anything here shows stale or unhealthy, treat every other
tab's numbers as suspect until it clears — the platform's "fail closed on stale/missing/
conflicting data" rule means degraded readiness here is often *why* an order didn't go out
elsewhere, not a coincidence.

## Chart tab

Candlestick chart with the platform's price-action overlays (support/resistance, structure,
patterns) for the symbols the current policy tracks. Read-only — this tab never places or
modifies an order.

## Settings tab

View and change the effective trading policy: live trading enabled/disabled, futures enabled/
disabled, risk-per-trade %, max daily loss %, max open positions, max order notional, allowed
symbols. Every field shows its *source* (built-in default, mode profile, your own override, or
clamped for safety) — a value showing "ClampedForSafety" means you tried to set something beyond
a hard-coded ceiling (`Domain.Configuration.SafetyCeilings`) and the platform silently refused
the risk-increasing part of your request rather than accepting it. The change history table
below the form shows every prior policy version with who changed it, when, and why, and lets you
roll back to a specific prior version.

Changing risk settings (`Permission.ChangeRiskSettings`) is a "dangerous" action — see
[Owner re-authentication](#owner-re-authentication) below.

## Trade Control tab

- **Pause/Resume** — temporarily stop the bot from acting on new trade intents without a full
  emergency stop. Requires the Operator or Owner role.
- **Emergency Stop** — immediately halts trading, cancels open orders, and closes open positions
  it knows about. This is a one-way latch: once triggered, neither Pause/Resume nor anything else
  in the Desktop app can undo it. Recovery requires an explicit operator action outside normal
  trading flow (see the [operational runbook](../runbooks/operational-runbook.md)) — this is
  deliberate, per the platform's "capital preservation over trade frequency" principle.
- **Pending approvals** — in `LiveManual` operating mode, every risk-approved trade intent waits
  here for you to approve or reject before it reaches the exchange. Approving a trade
  (`Permission.ApproveTradeIntent`) is a dangerous action requiring re-authentication.

## Alerts tab

Live feed of platform alerts (risk breaches, circuit breaker trips, reconciliation mismatches,
emergency stops, system events) with severity and category. Alerts are also pushed to whichever
notification channels an admin has configured (webhook, Telegram, email, WhatsApp) and as Windows
toast notifications — this tab is the durable, searchable record of the same events.

## Live Gating tab

Shows rollout readiness toward live trading: soak-test criteria, shadow-mode gate criteria, and
the machine-bound unlock status. Live trading cannot be unlocked from this tab casually — see the
admin guide's "Unlocking live trading" section for the full procedure and its safeguards.

## Owner re-authentication

Some actions (`ActivateLiveMode`, `ChangeRiskSettings`, `ManageApiCredentials`,
`ManageUserRoles`, `ApproveTradeIntent`) require a fresh re-authentication grant even if you
already hold the Owner role — the Desktop app will prompt you to re-confirm your Windows
credentials before the action proceeds. This grant is short-lived (a few minutes); if it expires
mid-task, you'll be prompted again.

## Roles

| Role | Can do |
|---|---|
| Viewer | View dashboard, chart, and audit log only. |
| Operator | Everything Viewer can, plus export configuration, change operating mode, pause/resume, emergency stop, manage trade execution. |
| Owner | Everything Operator can, plus activate live mode, change risk settings, manage API credentials, manage user roles, approve trade intents — all gated behind re-authentication. |

An unrecognized Windows account is denied every action until an Owner explicitly assigns it a
role — the platform fails closed by default, it never grants access implicitly.
