# 41 Final End to End Validation and Handover

## Objective

Execute end-to-end scenarios and complete user/admin/developer guides, runbooks, traceability, security evidence, limitations and release checklist.


## Mandatory Stage Instructions

- Read `00_Master_Prompt_for_Claude_Code.md` and every file under `docs_governance`.
- Inspect completed stages and repository state.
- Implement only this stage and preserve compatibility.
- Create/update ADRs for architectural decisions.
- Add normal, boundary, failure, concurrency and recovery tests where applicable.
- Run build and tests; fix failures.
- Update traceability and changelog.
- Provide the master prompt's stage completion report.
- Do not enable unrestricted live trading.

## Deliverables

- Production-quality implementation
- Tests and test evidence
- Configuration/migrations where applicable
- Architecture and implementation documentation
- Updated traceability and changelog

## Acceptance Criteria

- Objective fully implemented
- No safety invariant weakened
- No credentials exposed
- No required placeholder or pseudocode
- Existing and new tests pass
