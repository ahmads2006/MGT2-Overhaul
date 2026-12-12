# Phase 7D-H6-C2-A4 — Settlement Reconciliation Audit

**Status: PASS WITH CONDITIONS**

**Scope:** Read-only audit of current source. No source, test, schema, project, or runtime behavior was changed. No builds or tests were run for this audit.

## Executive Summary

The A3 runtime bridge currently accepts a ModelTraining work event as a linked pair under `AIModelManager`'s lock: one legacy `AIModelTrainingContribution` for Phase 6 and one task-bound `AIModelTrainingTaskContribution` with an initial pending settlement. Both records have the same `ContributionId` and `SourceEventId`. The Phase 6 weekly processor reads only the legacy collection and maintains actual cumulative consumption in a separate ledger keyed by `ContributionId`.

Phase 6 does **not** reconcile the task-bound settlement. After any amount of Phase 6 consumption, the in-memory settlement remains at its initial state unless some caller explicitly invokes `TryRecordTrainingSettlement`. There is no production caller for that method, and the task-bound contribution and settlements are not captured by the current `AIModelManagerState` or `AIModelManagerPersistence`. On reload the legacy contribution, actual consumption, and processed-week identity survive, but the typed task provenance and settlement do not.

**A3 can safely remain active only as a training-only compatibility path while Phase 6 remains the sole consumer.** Its typed provenance is not durable today, so it must not be used by a future joint processor after reload as if the exact task destination were recoverable. The exact Phase 6 consumed amount must be used to protect against consuming the same work again.

**Recommendation:** Reconcile inside the Phase 6 manager transaction (Approach A), using the cumulative Phase 6 consumption ledger as the authority and setting settlement state to an absolute, verified value—not incrementing settlement by an assumed or replayable amount. Stage the task-bound settlement changes alongside progress and consumption, then publish all manager state as one exception-safe commit. Persist the typed contribution provenance and settlement (or a fully reconstructible equivalent) under the existing `AIModels` owner in H6-D.

## Source Files and Methods Inspected

| File | Methods / data inspected |
|---|---|
| `Patches/AIResearch/AIResearchWorkPatches.cs` | `AIResearchWorkForschungPatch.Prefix`, `ProcessModelTrainingWork` |
| `Systems/AIResearch/Work/AIResearchWorkService.cs` | `EnterResearchWork`, `ShouldRunWorkForschung`, `CanExecuteDirectAIWork`, `IsValidProfession` |
| `Systems/AIModels/AIModelTrainingContributionProcessor.cs` | `ProcessWorkContribution`, `SafeRevalidate`, `CreateSourceEventId` |
| `Systems/AIModels/AIModelTrainingWorkRouter.cs` | `Route`, explicit TechnologyDevelopment rejection |
| `Systems/AIModels/AIModelTaskContribution.cs` | `AIModelTaskContribution`, `AIModelTrainingTaskContribution`, `CreateLegacyUnbound` |
| `Systems/AIModels/AIModelTrainingContribution.cs` | `AIModelTrainingContribution` |
| `Systems/AIModels/AIModelContributionSettlement.cs` | `CreateInitial`, `WithTrainingConsumed`, `WithTerminalUnapplied`, conservation invariant |
| `Systems/AIModels/AIModelManager.cs` | paired and single-record `TryAcceptTaskContribution` overloads, `TryAppendTrainingContribution`, validation and duplicate sets, `ProcessTrainingWeek`, `GetConsumedContributionWork`, `TryRecordTrainingSettlement`, `CaptureState`, `PublishState` |
| `Systems/AIModels/AIModelDepartmentAssignmentManager.cs` | active-task routing, `CaptureAssignments`, `PublishAssignments` |
| `Systems/AIModels/AIModelTrainingProgressionProcessor.cs` | `OnDayPassed` dispatch to `ProcessTrainingWeek` |
| `Systems/AIModels/AIModelManagerPersistence.cs` | StateVersion 6 serialization, legacy contributions, consumption ledger, load validation |
| `Systems/AIModels/CampaignIdentityManager.cs` | sole `SaveKey == "AIModels"`, `SaveData`, `LoadData` |
| `Systems/AIModels/AIModelTaskAssignment.cs` | task revision transition |
| `Tests/AIModelTrainingContributionTests.cs` | A3 bridge, duplicate, Phase 6 legacy visibility, atomic rejection tests |
| `Tests/AIModelTaskContributionTests.cs` | task identity immutability, room/task isolation, settlement transitions |
| `Tests/AIModelTrainingProgressionTests.cs` | Phase 6 capacity, partial consumption, idempotency, rollback, persistence |

## Current Lifecycle and Data Flow

```text
characterScript.WORK_Forschung
  -> AIResearchWorkForschungPatch.Prefix
     -> AIResearchWorkService.EnterResearchWork / frame and workstation checks
     -> ProcessModelTrainingWork
        -> AIModelTrainingContributionProcessor.ProcessWorkContribution
           -> AIModelTrainingWorkRouter.Route
              -> AIModelDepartmentTaskWorkRouter / manager task resolution
           -> existing weighted specialization skill calculation
           -> create legacy and task-bound records with shared IDs
           -> AIModelManager.TryAcceptTaskContribution(task, legacy, room, ...)
              -> validate task record and legacy record under manager lock
              -> append both records and create initial settlement

AIModelTrainingProgressionProcessor.OnDayPassed
  -> AIModelManager.ProcessTrainingWeek
     -> stage projects, cumulative legacy-consumption ledger,
        and assignments under manager lock
     -> consume legacy AIModelTrainingContribution records only
     -> publish project progress, consumption ledger, assignments,
        and processed-week identity
     -> [no task-bound settlement reconciliation]
```

`AIResearchWorkForschungPatch` invokes the model processor before calculating and publishing the separate direct AI research work contribution. The model contribution value remains the existing weighted skill value; the Phase 6 training calculation and project-work semantics are unchanged. The training-only router still rejects a TechnologyDevelopment task rather than accepting a technology contribution.

## Contribution Identity and Linkage

### Findings

1. **Shared `ContributionId`: Yes.** The processor creates the legacy record first, then constructs the task-bound record with that exact ID.
2. **Shared `SourceEventId`: Yes.** The same source string is supplied to both records.
3. **Settlement identity:** `AIModelContributionSettlement` is keyed by `ContributionId`. It is also the key used by `_trainingContributionConsumption`; the shared ID is the join between legacy consumption and task-bound settlement.
4. **Successful A3 intake in memory:** The paired manager overload validates both records, then inserts both and the settlement while holding the same manager lock. Ordinary validation failures leave neither accepted. The method attempts rollback if an insertion throws.
5. **Independent acceptance API surfaces:** The generic public single-record `TryAcceptTaskContribution(AIModelTaskContribution, ...)` can accept a task-bound record without a legacy counterpart. `TryAppendTrainingContribution` is internal and can accept a legacy record alone. Source search found no production call sites for those single-record paths; the A3 processor uses the paired overload. They remain callable by other code in the assembly / future production code, so one-to-one pairing is not enforced globally by API shape.
6. **Cross-representation duplicate prevention:** The manager validation checks both task and legacy source-event and contribution-ID sets. The paired intake keeps both records in the same `lock (_lock)` section. A duplicate accepted source event is rejected even if a new GUID is supplied.
7. **Retry after a rejected/ordinary partial bridge failure:** The paired method tracks inserted list/set/map entries and removes them in its catch path. It does not leave a normal validation rejection as an orphan. As with any in-memory transaction, catastrophic process termination or allocation failure during collection mutation is not a durable transactional guarantee.
8. **Different task/revision for one accepted logical event:** `CreateSourceEventId` is based on campaign, company, game year/month/week, department, and employee; it does not include task ID or revision. Once that source event succeeds, the manager-wide source set blocks a retry under a different task or revision. If the first attempt was rejected and no record was accepted, a later attempt can bind that same deterministic source key to the then-current active task; there is no previously accepted work to reassign in that case.
9. **One-to-one mapping:** The current paired path uses one shared ID/source event and explicitly compares the other material fields and skill snapshot before accepting. There is no separate persisted bridge/link table. The single-record API surfaces and omission of task-bound data from persistence mean the broader system does not guarantee a durable one-to-one mapping.

### Acceptance and duplicate locking boundary

`TryAcceptTaskContribution(task, legacy, ...)` validates the active task, room, destination, identity, and revision, then validates the legacy project record while holding `AIModelManager._lock`. It checks duplicate IDs and sources against both representations before inserting. The assignment manager methods shown in the route/publish path use the manager's same `SyncRoot`; this is one reentrant monitor, not a second assignment-manager lock.

The generic single-record intake overload also checks task duplicate sets and legacy duplicate sets. The separate internal legacy append method is not used by the current runtime processor.

## Phase 6 Consumption Semantics

### Distinct values

- **AcceptedWork:** The immutable accepted `ContributionValue` recorded by both representations.
- **ActualPhase6ConsumedWork:** The cumulative `_trainingContributionConsumption[ContributionId]` amount, or zero when absent.
- **RemainingUnconsumedWork:** `ContributionValue - ActualPhase6ConsumedWork`, subject to validation that consumption is between zero and the accepted value.
- **TaskBoundPendingWork:** Currently the initial task settlement's `PendingWork`; it remains the full accepted amount because Phase 6 never updates it. It is therefore **not** equivalent to remaining unconsumed work after Phase 6 runs.

### Consumption algorithm

`ProcessTrainingWeek` operates under the manager lock. It rejects a repeated campaign/company/game-week identity and rejects a stale older week. It calculates available compute, then stages project progress and a copy of the consumption dictionary. Projects in `Training` state are processed in stable project-ID order. For each project:

1. If its full per-week compute requirement exceeds remaining capacity, the project is skipped for that week; it receives no contribution work and no consumption-ledger change.
2. Otherwise, available contribution records for the matching `TrainingProjectId` with contribution date no later than the current week are processed in date/source-event order.
3. For each record, Phase 6 computes `contributionRemaining = ContributionValue - alreadyConsumed`, then consumes `min(contributionRemaining, project work remaining)`.
4. The staged ledger stores the new cumulative amount under `ContributionId`. The project cannot consume beyond required work; partial consumption can persist across weeks.

Thus a contribution of 80 may be consumed as 1, 80, 0, or another partial amount in an individual week, depending on remaining project work and compute eligibility. It is not assumed to be fully consumed on intake. Compute is a throughput gate for a project's full weekly allocation; it does not create contribution work.

After processing, the method checks that campaign/company identity has not changed, then publishes staged projects, staged consumption, assignment updates, and the processed-week identity. Normal failures during staging occur before publication and leave the staged changes unpublished. **Exception-safety caveat:** publication is a sequence of reference assignments, not a rollback-capable aggregate swap. If `PublishAssignments` throws after `_projects` and `_trainingContributionConsumption` have been replaced, the catch returns failure without restoring those references or setting the week marker. For example, task transitions use a checked revision increment. The consumption ledger prevents consuming the same amount twice, but a failed commit at that point can leave manager state (notably progress/assignments/week identity) only partially published; do not extend this transaction without addressing that publication boundary.

The weekly marker prevents a normal duplicate callback from processing a committed week twice. The cumulative ledger prevents previously consumed work from being consumed again on a later week. It does not make settlement updates idempotent: `TryRecordTrainingSettlement` accepts an amount and adds it to the settlement's current consumed amount; it has no week ID or reconciliation idempotency key.

### Completion and unused work

Projects are processed only while their project state is `Training`. Completion requires the training project's own work and minimum-week rules. Once work is complete, extra accepted contribution value can remain unconsumed: the ledger is less than the sum of accepted contributions, and the records remain in the collection. There is no automatic terminal-unapplied settlement for that surplus. Pausing or replacing a department task does not itself stop Phase 6 from processing an otherwise-`Training` project: weekly consumption is project-based and reads the legacy records by `TrainingProjectId`; it does not re-check each contribution's task ID, revision, or current department task. The work still goes to its accepted training project, not to the replacement project.

## Settlement State Today

`AIModelContributionSettlement.CreateInitial` sets:

```text
AcceptedWork             = ContributionValue
PendingWork              = ContributionValue
TrainingConsumedWork     = 0
TechnologyCommittedWork  = 0
ExplicitTerminalUnappliedWork = 0
```

This satisfies the conservation invariant at intake. It becomes stale after Phase 6 consumes any amount. `TryRecordTrainingSettlement` can manually add positive amounts up to current pending work, but source search found no production caller. No current production processor consumes `_taskContributions` or uses a settlement to drive training or technology progression. Consequently, the current settlement is a **non-authoritative shadow/provenance record**, not an actual Phase 6 accounting record. The public setter surface could be misused by a future caller; it does not itself check the Phase 6 ledger.

## Reconciliation Approaches

| Approach | Guarantees and risks | Assessment |
|---|---|---|
| **A — Mirror during Phase 6 commit** | Stage settlement updates with project and cumulative consumption changes under the same manager lock. Derive each target consumed amount from the staged authoritative ledger, verify the task/legacy records match, and publish the settlement together. Retries start from the same authoritative cumulative value and must not add the same week's delta twice. Partial consumption is represented exactly. Missing/mismatched counterparts must fail closed or be explicitly classified legacy-only. Requires including typed records and settlement in the `AIModels` save snapshot. Must fix/strengthen exception-safe publication before calling the whole operation atomic. | **Recommended for materialized settlements** because it removes the commit-to-reconcile crash window. Keep Phase 6 selection, ordering, compute, and work calculation unchanged. |
| **B — Reconcile after Phase 6 commit** | A separate post-commit update has a gap: failure or save after the Phase 6 commit leaves an outdated settlement; replay can double-add if the operation is additive. It can be made recoverable only if reconciliation is an absolute idempotent projection from persisted cumulative ledger values, task provenance is durable, the joint processor is blocked while dirty, and startup/retry always repairs before use. A durable outbox/dirty marker would also be needed if repair is not guaranteed on every load. These protections largely recreate an atomic manager-owned reconciliation boundary. | Not recommended as the primary design. A best-effort call after `ProcessTrainingWeek` returns is not crash-safe. |
| **C — Derive training settlement from the consumption ledger** | For training, calculate `TrainingConsumedWork` from the cumulative ledger by shared `ContributionId`, and calculate pending as accepted minus actual consumed (after checking conservation). This avoids a second mutable training-consumed counter and is naturally idempotent. It still requires persisting task-bound provenance, accepted work, the ledger, and week identity. Derivation must not invent an exact task for legacy records that have no counterpart. Terminal-unapplied and future technology accounting still need explicit state. | Strongest source-of-truth model for the Phase 6 consumed component. It can be used as the basis for Approach A's staged/materialized settlement or as a pure query projection. |
| **D — Post-load repair / hybrid** | Rebuild a training settlement projection from the persisted ledger on load, with exact immutable task-bound records and strict identity checks. This can repair a B-style gap if all relevant data is persisted and repair runs before any downstream consumer. It cannot restore task ID/revision for saves written before typed provenance was persisted. | Useful as migration/recovery support, not a substitute for atomic weekly commit or exact provenance. |

### Recommended invariant and commit shape

For each linked training contribution, under the manager lock:

```text
targetTrainingConsumed = stagedTrainingConsumption[ContributionId] (or 0)
targetPending = AcceptedWork - targetTrainingConsumed
```

Before publication, require that the task-bound and legacy records share the same ID/source, amount, owner, project/destination, model/specialization/source version, and that actual consumption is within `[0, AcceptedWork]`. Apply the target as an absolute value or compare it against the previous ledger value; do not call `WithTrainingConsumed` with the full cumulative total repeatedly. If exact provenance is absent or mismatched, do not route the contribution into joint progression or technology evidence. Preserve it as Phase 6-only history or fail the joint transaction, according to an explicit migration policy.

The logical commit must include progress, cumulative consumption, task settlement/projection, assignment updates, and processed-week identity. All validation and potentially throwing state construction should happen before publishing; the manager should publish a complete prepared state or restore all old references on a commit exception. Do not introduce a new save owner or acquire locks in an order opposite to existing manager/department access.

## Failure-Scenario Matrix

| # | Scenario | Correct behavior | Current guarantee |
|---:|---|---|---|
| 1 | Phase 6 consumes all accepted work | `TrainingConsumedWork = AcceptedWork`; pending is zero. | **No settlement guarantee.** Ledger records the actual amount; settlement remains fully pending. |
| 2 | Phase 6 consumes only part | Record the exact cumulative consumed amount; pending is the remainder. | **Ledger yes; settlement no.** The ledger stores partial cumulative work; settlement remains initial. |
| 3 | Zero work due to insufficient compute | Consumed stays unchanged; accepted work remains pending. | **Phase 6 yes; settlement initially agrees** only if it has not already become stale. |
| 4 | Work remains across several weekly callbacks | Continue from cumulative consumption, never from original amount. | **Ledger yes.** Work is consumed from remaining contribution amount in later eligible weeks. Settlement is not reconciled. |
| 5 | Same weekly callback is retried | Do not consume the same committed week again. | **Normal path yes.** `_lastProcessedTrainingWeek` rejects the same campaign/company/week. Partial publication exception caveat above remains. |
| 6 | Save after consumption but before possible reconciliation | Persist actual consumption and ensure reconciliation can be replayed. | Legacy and consumption are saved; there currently is no reconciliation. Task-bound record/settlement are not saved. |
| 7 | Reload after that save | Restore the same consumption and recover typed provenance without guessing. | Legacy record, ledger, and week identity restore. Task-bound record and settlement do not; exact task ID/revision cannot be recovered from current persisted legacy shape. |
| 8 | Project completes with unused contribution work | Preserve remainder as pending or explicitly settle it terminally under policy; never silently lose it. | Legacy contribution and partial ledger remain. There is no terminal-unapplied update; settlement remains stale/pending. |
| 9 | Department pauses/replaces task before weekly callback | Keep accepted work with its original destination; do not redirect it. | Phase 6 consumes by original `TrainingProjectId` if that project is still `Training`; it does not re-check task lifecycle. In-memory task provenance remains unchanged. |
| 10 | Department resumes original task | Preserve original accepted provenance; current revision must not rewrite history. | Task-bound record is immutable in memory. Phase 6 continues to use the original project record. Persistence currently loses the typed provenance. |
| 11 | Department starts a different task | Old contribution must not be consumed by the new task. | Phase 6 filters by original project ID, not room's replacement task; it is not redirected to a different project. |
| 12 | Task/project cancelled or invalidated before weekly callback | Do not consume into an invalid destination; retain or explicitly terminally settle outstanding work. | A non-`Training` project is skipped. Legacy remainder stays stored with no explicit terminal settlement. Task lifecycle does not rewrite records. |
| 13 | Joint processor is introduced with old A3 work pending | Subtract already consumed Phase 6 amounts; require exact destination identity; never replay consumed work. | Not supported. In-memory task record may exist until reload; after reload it is absent. Joint processing must remain blocked for records without persisted typed identity. |
| 14 | Same contribution is reconciled more than once | Idempotent no-op at the same target state. | Not guaranteed by settlement API. `TryRecordTrainingSettlement` adds an amount and has no reconciliation event/week idempotency key. |
| 15 | No valid task-bound counterpart exists | Do not infer a task from current room assignment or convert training work to technology evidence. | Phase 6 can still consume a valid legacy contribution. There is no current paired counterpart after reload; a future joint processor must classify/fail closed rather than fabricate attribution. |

## Persistence and Save/Load Boundary

- `CampaignIdentityManager` is the current sole `IModSaveData` owner for `SaveKey == "AIModels"`. It serializes the manager state through `AIModelManager.SaveState`; no second SaveKey owner is appropriate.
- `AIModelManagerPersistence` is at state version 6. It serializes `TrainingContributions`, `TrainingContributionConsumption`, models/projects, capacity, and `LastProcessedTrainingWeek`.
- Deserialization validates duplicate legacy IDs/source events, consumption references, consumption bounds, and that project progress agrees with summed consumed legacy work.
- Current `AIModelManagerState` includes legacy training contributions and the cumulative consumption dictionary, but not `_taskContributions` or `_taskContributionSettlements`. `CaptureState`, `PublishState`, and persistence serialization/deserialization therefore do not preserve either typed task records or settlements.
- Under the manager lock, save capture observes a coherent manager snapshot relative to a normal weekly callback. The persisted snapshot nevertheless omits the task-bound side of a successfully accepted A3 pair. It persists one representation (legacy) and its actual consumption, not the pair.
- Legacy source-event identity and `ContributionId` survive reload, so the existing A3 paired intake will reject a replay using the same source event against the restored legacy set. That prevents Phase 6 duplicate intake, but does not restore the task ID, revision, destination snapshot, or settlement.
- Reconciliation after reload is **not safely resumable with current persistence**. Project ID in the legacy record is insufficient to reconstruct the exact active task ID/revision or its historical department binding. Do not attach legacy-only history to the room's current task.
- H6-D must retain the existing single `AIModels` owner and include the exact task-bound provenance (including task ID/revision, room, destination, source event, ContributionId, accepted amount, and processor/version identity) plus the Phase 6 cumulative ledger and processed-week identity in the same manager save boundary. If a materialized settlement is retained, serialize it and validate it against the ledger on load. Migrations must mark prior legacy-only contributions as unbound/Phase 6-only; they must not invent task identity.

## Final Recommendations and Prerequisites

1. **A3 status:** Safe to remain active as a training-only Phase 6 compatibility path, provided Phase 6 remains the only consumer and typed records are not treated as durable or joint-processor-ready. Existing weekly contribution calculation, ordering, compute allocation, and consumption behavior remain authoritative.
2. **Settlement role:** The current settlement is a shadow/provenance record. No current production processor consumes task-bound records or reads the settlement to allocate work. The manual settlement mutator is not production-wired and is not tied to the Phase 6 ledger.
3. **Double-consumption protection:** Use the Phase 6 ledger's cumulative amount keyed by the shared `ContributionId`. A future joint processor may only see the accepted amount minus this actual consumed amount. Validate the matching task-bound provenance and exact original training destination first. Never use full `ContributionValue` as newly available work after Phase 6 may have consumed it.
4. **Reconciliation choice:** Use Approach A for atomic manager publication, with Approach C's ledger-authoritative absolute target. This keeps the settlement aligned with actual work, makes duplicate reconciliation idempotent, and avoids a post-commit crash gap. Do not change Phase 6's selection, ordering, compute, or consumption semantics.
5. **Before H6-C2 joint weekly progression:** Complete H6-D persistence of task-bound records and settlement/projection; define legacy-only migration behavior; validate task/legacy/ledger conservation; implement an exception-safe single manager commit for progress, consumption, settlement/projection, assignments, and week marker; make reconciliation absolute/idempotent; and add retry, reload, partial-consumption, completed-project, cancellation, and missing-counterpart tests. Joint processing must remain disabled until these are verified.
6. **H6-D persistence:** Continue using the `CampaignIdentityManager`'s existing `AIModels` SaveKey. Persist contribution linkage and exact task provenance, cumulative Phase 6 consumption, settlement state if materialized, and week marker as one validated snapshot. Reject inconsistent state rather than silently reset or reconstruct current-task identity.
7. **Phase 6 invariants:** Keep the existing eligible training project set, project ordering, contribution date/source ordering, compute capacity gating, work caps, and cumulative ledger semantics unchanged. Only reconcile metadata from the already staged actual consumption result.
8. **TechnologyDevelopment:** Keep runtime intake explicitly disabled until joint progression and its persistence are implemented. Training work and consumed-training evidence must not be redirected into technology settlement/evidence.

**Blockers:** Typed A3 provenance and settlements are not persisted; settlement reconciliation is absent; the existing Phase 6 commit does not roll back already-published references if a later commit step throws; and legacy-only saves cannot safely recover exact task identity. These block reliable joint progression and crash-safe task settlement, but do not require disabling the current Phase 6-only training path.
