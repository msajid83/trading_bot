# Test Strategy

Use unit, contract, integration, Testnet, deterministic simulation, backtest validation, restart/recovery, concurrency, property-based financial, performance/soak, security, chaos and installer tests.

Critical invariants: no duplicate order; no risk bypass; no unsafe balance race; no live action in Simulation/Testnet; no stale-data order; no secret in logs; all state changes audited; restart cannot abandon unresolved exposure.
