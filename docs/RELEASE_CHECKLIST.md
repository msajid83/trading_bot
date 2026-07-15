# Release Checklist

Run through this before tagging and shipping a release. Each item names the command or artifact
that proves it, not just a checkbox to tick from memory.

## Build and test

- [ ] `dotnet build TradingBot.slnx -c Release` — 0 warnings, 0 errors
      (`TreatWarningsAsErrors` is enabled solution-wide; a warning is a build failure).
- [ ] `dotnet test TradingBot.slnx` — 0 failed, 0 skipped, across every test project (Domain,
      Application, Infrastructure, Persistence, Contracts, Desktop, EndToEnd, ArchitectureTests).
- [ ] `TradingBot.ArchitectureTests` passing confirms layering rules (Domain has no outward
      dependencies, strategies never call Binance, Desktop never bypasses IPC, etc.) still hold.

## Security evidence

- [ ] `build/generate-sbom.ps1` run fresh — `docs/security/sbom.json` regenerated and committed.
- [ ] `build/scan-vulnerabilities.ps1` run fresh — zero High/Critical findings, or every finding
      triaged and documented (do not ship with an untriaged High/Critical finding). Persist the
      run's output under `docs/security/` alongside the date it ran.
- [ ] `docs/security/SECURITY_EVIDENCE.md` updated to reference the fresh SBOM/scan artifacts.

## Installer

- [ ] `build/build-installer.ps1 -Version <version>` produces a real, buildable MSI.
- [ ] The MSI is signed with a **CA-issued production code-signing certificate** — the
      self-signed certificate from `build/New-DevCodeSigningCertificate.ps1` is
      development/test-only and must never ship in a production release (see
      [`docs/KNOWN_LIMITATIONS.md`](KNOWN_LIMITATIONS.md)).
- [ ] Confirm the MSI's version number is strictly greater than the previous release's, so MSI's
      `MajorUpgrade` mechanics correctly block accidental downgrade.
- [ ] Verify install, upgrade-from-previous-version, repair (`msiexec /fa`), and uninstall on a
      clean Windows VM matching `Domain.Deployment.SupportedWindowsPolicy.Default`'s floor.

## Safety and rollout gating

- [ ] Live trading defaults to disabled on a fresh install — confirm via the Dashboard/Settings
      tab immediately after install, before any operator touches policy.
- [ ] Futures trading remains hard-gated off (`FuturesTradingGateEvaluator`) regardless of any
      other setting.
- [ ] If this release changes anything in the rollout ladder (Simulation → ... → Capped autonomous
      live), confirm every existing live-gating unlock is still honored correctly across the
      upgrade — an upgrade must never silently grant or revoke a live-trading unlock.

## Documentation

- [ ] `CHANGELOG.md` has a dated entry for this release.
- [ ] `docs/traceability/requirements_traceability.md` reflects every requirement this release
      touches.
- [ ] Any new ADR for this release exists under `docs/architecture/adr/` with the next sequential
      number.
- [ ] `docs/guides/*.md` and `docs/runbooks/operational-runbook.md` updated if this release
      changes any user-, admin-, or operator-facing behavior they describe.
- [ ] `docs/KNOWN_LIMITATIONS.md` updated — remove anything this release actually closed, add
      anything new it introduced.

## Final sign-off

- [ ] A person with Owner-equivalent authority has reviewed this checklist and the diff since the
      last release before tagging.
- [ ] The release is tagged in version control after all of the above pass — never before.
