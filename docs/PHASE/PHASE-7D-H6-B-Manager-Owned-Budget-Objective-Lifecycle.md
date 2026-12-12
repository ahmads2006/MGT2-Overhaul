# Phase 7D-H6-B — Manager-Owned Work Budget & Technology Objective Lifecycle

**Status:** Implemented as a pre-integration foundation. Automatic allocation is not active, and Phase 6 behavior is unchanged.  
**Runtime verification:** Not performed. The game was not launched and no save files were accessed.

## 1. Files inspected

### Training, work identity, manager, and persistence

- `Systems/AIModels/AIModelManager.cs`
- `Systems/AIModels/AIModelTrainingContribution.cs`
- `Systems/AIModels/AIModelTrainingContributionProcessor.cs`
- `Systems/AIModels/AIModelTrainingProgressionProcessor.cs`
- `Systems/AIModels/AIModelTrainingProject.cs`
- `Systems/AIModels/AIModelTrainingWeekIdentity.cs`
- `Systems/AIModels/AIModelVersion.cs`
- `Systems/AIModels/AIModelManagerPersistence.cs`
- `Systems/AIModels/CampaignIdentityManager.cs`

### Technology and allocation contracts

- H1-H4 technology definitions, requirements, state transitions, objectives, evidence, project state, and progression records under `Systems/AIModels/`
- `Systems/AIModels/AIModelAutomaticWorkAllocation.cs`
- H6-A receipts and policy contracts under `Systems/AIModels/`
- `PHASE-7D-H5-Technology-Development-Integration-Audit.md`
- `PHASE-7D-H6-A-Authoritative-Evidence-Automatic-Allocation.md`

### Tests and integration context

- `Tests/AIModelTrainingProgressionTests.cs`
- `Tests/AIModelProjectTechnologyTests.cs`
- `Tests/TestRunner.cs`
- `Tests/TestRunner.csproj`
- `Mgt2Mod.csproj`
- Existing campaign/company ownership validation and lifecycle integration used by the manager.

## 2. Files created and modified

### Created

- `Systems/AIModels/AIModelWorkBudget.cs`
- `Systems/AIModels/AIModelTechnologyObjectiveLifecycle.cs`
- `PHASE-7D-H6-B-Manager-Owned-Budget-Objective-Lifecycle.md`

### Modified

- `Systems/AIModels/AIModelManager.cs`
- `Systems/AIModels/AIModelAutomaticWorkAllocation.cs`
- `Systems/AIModels/AIModelTechnologyDevelopmentObjective.cs`
- `Systems/AIModels/AIModelProjectTechnologyStatus.cs`
- `Systems/AIModels/AIModelProjectTechnologyResult.cs`
- `Systems/AIModels/AIModelProjectTechnologyState.cs`
- `Systems/AIModels/AIModelTechnologyProgressionPolicy.cs`
- `Tests/AIModelTrainingProgressionTests.cs`
- `Tests/AIModelProjectTechnologyTests.cs`

No Phase 6 weekly processor behavior, persistence schema, SaveKey ownership, game files, or save data were changed.

## 3. Work-budget source and accounting semantics

The budget source is the manager's accepted `AIModelTrainingContribution` registry, not a consumed-work receipt. An accepted contribution's `ContributionValue` is finite work in the same units used by the existing training processor. Consumption is read from the manager-owned cumulative `_trainingContributionConsumption` ledger; it is not reconstructed from the contribution value or from historical receipts.

The manager captures an immutable, deterministically ordered budget snapshot only for contributions dated no later than its requested week and tied to a currently training project. While holding the manager lock it validates the current player campaign/company, accepted contribution ID, project/model linkage, campaign/company identity, specialization, project source version, model version history, and exact source-version ID. Contributions for closed or otherwise non-training projects are not returned as allocatable entries.

Each entry reconciles exactly:

`ContributionValue = AvailableWork + ReservedWork + ConsumedTrainingWork`

`AvailableWork` is computed as accepted contribution value minus authoritative training consumption minus allocations already present in the manager-owned allocation ledger. Negative, inconsistent, or overflowing totals fail the capture rather than being clamped. Amounts remain `decimal`.

A snapshot is a view, not a reservation. The training weekly transaction may still consume its apparent available amount after capture. The consumption-ledger revision and allocation-ledger revision are carried with snapshots and inputs; staging rechecks current manager state and rejects stale revisions. Budget capture was deliberately not wired into the Phase 6 weekly processor.

## 4. Canonical allocation-ledger architecture

`AIModelManager` now owns the canonical `AIModelWorkAllocationLedger` instance and serializes budget capture and allocation staging under its manager lock. The immutable ledger records contribution/allocation/operation identity, destination type and project/objective, amount, campaign/company/model identity, policy ID/version, canonical week/date, and deterministic revision/order. It tracks operation fingerprints for duplicate detection and idempotent retry behavior.

Automatic policy evaluation receives immutable input resolved and checked against accepted manager contributions and the current budget. The manager rejects foreign contribution objects, mismatched identities or source lineage, stale budget/ledger revisions, unsupported policy versions, invalid policy output, and staging decisions that violate offer, destination capacity, or cumulative allocation limits.

**Publication boundary:** An independent commit is intentionally unavailable. `TryCommitWorkAllocationCandidate` returns `WeeklyIntegrationRequired`; the candidate cannot be published outside a future joint weekly transaction. This preserves Phase 6 consumption behavior and prevents a reservation from being bypassed by the existing training processor. The manager-owned canonical ledger therefore remains empty in normal H6-B execution; no cross-destination allocation is yet live or claimed as committed.

The ledger is reset when manager state is reset or restored. It is not persisted in H6-B.

## 5. Technology objective lifecycle and invalidation

Objectives now have explicit `Active`, `Blocked`, `Completed`, `Cancelled`, and `Invalidated` states and typed lifecycle reasons. State changes produce immutable aggregate/objective copies. Current reasons distinguish explicit cancellation, unavailable or unsupported policy, unavailable baseline, closed project, changed project/model identity, and stale source version.

Live-project entry points validate the captured objective against the live project and model before creation, refresh, or completion. Improvement objectives remain pinned to their exact source-version number and ID; a stale source is invalidated and never redirected to the model's newer current version. Missing policy versions block an objective; a later refresh can activate a nonterminal blocked objective once the exact version is available. Cancellation is terminal. Completion, cancellation, and invalidation preserve existing progression records; no legacy technology state is inferred.

Aggregate-only mutation entry points are no longer public. H6-C must route gameplay operations through live identity-validated APIs and include the resulting technology state in its joint transaction. Lifecycle status and reason are immutable current state; there is not yet a separate persisted lifecycle-transition event log.

## 6. Policy registration and exact-version behavior

Technology policies are registered under an exact `(ID, version)` key. Duplicate registrations are rejected. Resolution verifies that a policy object has not changed its registered ID or version; missing IDs and unsupported versions fail closed. Objective refresh records whether the policy is unavailable or the registered ID exists but the requested version is unsupported.

Evaluation continues to use immutable objective/definition/state/evidence inputs and validates proposed technology states against H1-H3 definitions and H4 objective constraints before publishing any candidate change. Invalid proposals and policy failures remain atomic failures. No production policy, conversion rate, threshold, ratio, or balancing value was added. Registration lifecycle and production policy selection remain future integration work.

## 7. Phase 6 compatibility and atomicity boundary

Phase 6 contribution intake and weekly work consumption are unchanged. Existing consumed evidence remains historical training consumption and cannot be recreated as available work. H6-B uses the manager's accepted contribution value less authoritative consumption to describe the pre-consumption remainder; it does not treat consumed receipts as a technology budget.

Manager locking serializes snapshot validation and staging, and failed staging does not mutate the canonical manager ledger. However, because Phase 6 currently consumes training work independently, H6-B cannot safely publish technology reservations or allocations. Joint atomicity across training, technology, allocation ledger, progression records, and weekly idempotency is deferred to H6-C. No independent post-week processor or temporary double-spend route was added.

`CampaignIdentityManager` remains the sole owner of the `AIModels` SaveKey. There are no H6-B persistence changes.

## 8. Tests and build results

Focused validation:

- Project technology and objective lifecycle tests: **36 passed, 0 failed**.
- Training progression and work-budget tests: **60 passed, 0 failed**.

Full validation:

- Release TestRunner: **1,620 passed, 0 failed**. This includes the existing Phase 5/6, AI Studio, H1-H5, persistence, and regression suites.
- `dotnet build Mgt2Mod.csproj --configuration Release --no-restore`: **succeeded**, 0 warnings, 0 errors.
- `dotnet build Tests\TestRunner.csproj --configuration Release --no-restore`: **succeeded**, 0 warnings, 0 errors.

No in-game verification was performed.

## 9. Remaining H6-C through H6-E work

- **H6-C — Joint weekly progression:** Coordinate the manager-owned pre-consumption budget, automatic policy decisions, training work, technology objective progression, allocations, weekly idempotency, and all staged state under one serialized transaction and one publish point. Failed weeks must remain retryable without changing prior committed weeks.
- **H6-D — Persistence:** Extend the existing inner AIModels payload/sidecar schema for objective lifecycle state, candidate/baseline technology state, allocations and progression records, canonical allocation entries and revision, operation IDs/fingerprints, exact policy IDs/versions, destination and ownership/source-version identities, week identity, and any required validated evidence provenance. Preserve the outer sidecar envelope, keep `CampaignIdentityManager` as sole SaveKey owner, and do not invent technology history for legacy saves.
- **H6-E — Production policy and end-to-end hardening:** Define approved production policy registration and lifecycle without inventing balance values; validate deterministic behavior and policy-version migration/availability; complete manager-to-gameplay routing and end-to-end retry, concurrency, save/load, and regression coverage. Exact task boundaries should be confirmed by the corresponding approved phase request.

## Recommendation

The manager-owned budget representation and guarded objective lifecycle are ready to be used as inputs to H6-C, but they are **not yet safe for live allocation or joint weekly progression**. H6-C must add the single atomic weekly transaction before any allocation candidate can be published or consumed.
