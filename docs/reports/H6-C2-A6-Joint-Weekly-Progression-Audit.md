# H6-C2-A6 — Joint Weekly Progression Architecture Audit

## Executive verdict

**READY WITH CONDITIONS**

The existing Phase 6 training processor provides a useful weekly identity, deterministic project/contribution ordering, an authoritative cumulative consumption ledger, and staged calculations. The v7 task and technology contracts also provide stable task, contribution, objective, and evidence identities. These are viable foundations, but they are not a joint progression system.

Implementation must wait for the following conditions:

1. Supply the runtime technology catalog to `AIModelManager` before enabling nonempty technology state. The production composition currently supplies none, so the existing strict v7 restore rejects such state.
2. Define the durable accounting contract for accepted task-bound work, especially pending work when a task is paused, superseded, or completed. Current settlement APIs are in-memory only, while legacy Phase 6 contributions must remain explicitly unbound.
3. Implement a single staged weekly candidate and publication boundary for training, technology, allocation, settlement, and the processed-week identity. Existing APIs do not commit these as one transaction.
4. Decide how freshly generated but unassigned room work is retained, if the requirement is that it remain available for a later task. The current intake path creates no AI Model contribution without an active training task.
5. Account for the existing SaveManager limitation: it can omit a failed SaveKey and still write the remaining envelope. No persistence transaction across SaveKeys is provided.

**Smallest next task:** produce the joint-week transaction contract/design, including contribution conservation and the task-revision/unassigned-work policy. Do not start gameplay activation until the technology catalog restore dependency and the durable facts required for replay are resolved.

This is a read-only audit. No production code, tests, schemas, persistence formats, or runtime behavior were changed. No tests or builds were run.

## Scope and evidence

The audit traced weekly lifecycle dispatch, `WORK_Forschung` contribution intake, Phase 6 training progression, typed task and technology evidence contracts, work-allocation staging, persistence capture/restore, and relevant lock ordering.

Key source paths:

- Weekly dispatch: [`TimeProgressionPatch`](../../Patches/Lifecycle/TimeProgressionPatch.cs#L59), [`GameLifecycleCoordinator.OnDayPassed`](../../Core/Lifecycle/GameLifecycleCoordinator.cs#L310), and [`ModManager.OnDayPassed`](../../Core/ModManager.cs#L228).
- AI Research work intake: [`AIResearchWorkPatches`](../../Patches/AIResearch/AIResearchWorkPatches.cs#L272), [`ProcessModelTrainingWork`](../../Patches/AIResearch/AIResearchWorkPatches.cs#L370), and [`AIModelTrainingContributionProcessor.ProcessWorkContribution`](../../Systems/AIModels/AIModelTrainingContributionProcessor.cs#L61).
- Training routing and progression: [`AIModelTrainingWorkRouter.Route`](../../Systems/AIModels/AIModelTrainingWorkRouter.cs#L61), [`AIModelTrainingProgressionProcessor.OnDayPassed`](../../Systems/AIModels/AIModelTrainingProgressionProcessor.cs#L41), and [`AIModelManager.ProcessTrainingWeek`](../../Systems/AIModels/AIModelManager.cs#L3755).
- Allocation staging: [`AIModelAutomaticWorkAllocation`](../../Systems/AIModels/AIModelAutomaticWorkAllocation.cs#L412) and [`AIModelManager.TryCommitWorkAllocationCandidate`](../../Systems/AIModels/AIModelManager.cs#L3442).
- Technology evidence: [`AIModelProjectTechnologyState.TryAllocateEvidence`](../../Systems/AIModels/AIModelProjectTechnologyState.cs#L519) and [`AIModelTechnologyEvidence`](../../Systems/AIModels/AIModelTechnologyEvidence.cs#L1).
- Persistence: [`AIModelManagerPersistence`](../../Systems/AIModels/AIModelManagerPersistence.cs#L15), [`AIModelManagerPersistenceV7`](../../Systems/AIModels/AIModelManagerPersistenceV7.cs#L1), and [`CampaignIdentityManager.SaveData`](../../Systems/AIModels/CampaignIdentityManager.cs#L245).
- Prior persistence findings: [H6-D1 report](./H6-D1-Persistence-v7-Implementation.md) and [H6-D2 report](./H6-D2-Persistence-Hardening.md).

## Current call flow

1. The Harmony postfix for the game's `WochenUpdates()` dispatches the new calendar tuple after vanilla weekly updates. `GameLifecycleCoordinator` deduplicates the tuple for that coordinator instance, then `ModManager` dispatches systems by priority.
2. `AIModelTrainingProgressionProcessor` (priority 11) converts the tuple to an `AIModelGameDate` and calls `AIModelManager.ProcessTrainingWeek`. The manager's persisted `LastProcessedTrainingWeek` separately rejects a repeated or stale campaign/company week.
3. During employee `WORK_Forschung`, the Harmony prefix first attempts model-training intake. That path requires a routable active model-training task. It then separately computes and publishes vanilla-equivalent AI Research work through `AIResearchWorkService`; `AIResearchProgressProcessor` applies that event to the selected AI Research node. This separate AI Research path is not a technology-development contribution and is not part of Phase 6 training settlement.
4. The model-training processor snapshots weighted employee skills, makes a source event ID and contribution ID, creates a typed task-bound training record plus its Phase 6 compatibility record, and submits both to `TryAcceptTaskContribution`. The manager validates and inserts the paired records under its lock, rolling back partial insertion on failure.
5. Weekly Phase 6 processing uses eligible training projects and their Phase 6 contribution records. Technology tasks are explicitly rejected by the training-only router with `TechnologyTaskNotConsumable`; there is no production technology-intake caller.

The weekly callback therefore performs Phase 6 training only. It does not collect a shared work pool, perform a joint training/technology allocation, or reconcile task-bound settlements.

## Accounting and source of truth

### Phase 6 training

`ProcessTrainingWeek` derives an `AIModelTrainingWeekIdentity` from campaign, company, and game date. It checks repeat/stale identity and computes available compute. Training projects are processed in stable project-ID order; project contributions are processed by date and source event ID.

For each project, compute capacity gates whether a weekly slot is available; it creates no work. The processor stages project results and per-contribution consumption, applying at most the remaining required training work. The cumulative `_trainingContributionConsumption` dictionary remains the authoritative source for actual Phase 6 consumption. Partial consumption is represented by a cumulative value lower than the accepted contribution value.

The current completion path may leave accepted contribution value unused after the project reaches its required work. That residual is not automatically transferred to another project or to technology. The internal work-budget snapshot subtracts Phase 6 consumption and allocation-ledger reservations, but its offers are based on current training-project contributions.

### Technology and task settlements

Typed task contributions carry stable task ID/revision, destination, source event and contribution IDs, ownership, room/employee, work date, skill snapshot, and processor version. Task identity and current lifecycle state are persisted by v7. The task lifecycle revision advances on transitions, including pause/resume.

Technology state is represented immutably by technology project states, objectives, evidence allocations, and progression records. However:

- There is no production caller for the technology task contribution/evidence flow.
- Existing `AIModelTechnologyEvidence` is constructed from a Phase 6 training contribution and an amount already consumed by Phase 6. It is not a technology-task work-intake record.
- No production caller to `TryAllocateEvidence` was found in the weekly path.
- `AIModelContributionSettlement` and its manager mutation methods represent accepted, pending, training-consumed, technology-committed, and terminal-unapplied amounts, but no production caller reconciles them. They are not included in the persisted manager state.
- The immutable work-allocation ledger supports operation IDs and fingerprints, but `TryCommitWorkAllocationCandidate` returns `WeeklyIntegrationRequired`; the candidate is not committed in normal flow and that ledger is not in the v7 payload.

Consequently, do not treat technology commitment, terminal-unapplied work, or exactly-once joint settlement as currently durable facts.

### Required conservation rule for a future joint transaction

For each **new task-bound** accepted contribution, the future transaction should preserve:

`AcceptedWork = Phase6Consumed + TechnologyCommitted + ExplicitTerminalUnapplied + Pending`

with no overlap between destinations. Phase 6 consumed work must be read from the existing cumulative consumption ledger; do not introduce a second mutable training-consumed counter. Legacy-unbound records are excluded from task settlement and retain their existing Phase 6-only behavior. Do not assign task IDs to them.

## Actual failure windows and integration risks

### 1. Phase 6 currently stages calculations, but publication is sequential

The calculation builds staged project, consumption, and assignment values, then revalidates campaign/company context. Publication assigns `_projects` and `_trainingContributionConsumption`, invokes `_assignments.PublishAssignments`, then records `_lastProcessedTrainingWeek` and advances the consumption-ledger revision.

This is not a fully staged multi-section swap: an exception in task publication or a later checked revision increment can occur after some live manager fields have changed but before the method returns success or records its week identity. The catch reports a failed weekly operation, but the code path does not roll back already assigned fields. Task revision increments are checked; a valid positive revision at its numeric maximum can make a transition throw. This is a concrete exception-safety gap for the future joint operation, not evidence that ordinary processing routinely fails.

### 2. Cross-manager lock inversion is possible under concurrency

`CampaignIdentityManager.SaveData` holds its identity lock while calling `AIModelManager.SaveState`, which captures the model manager and embedded AI Studio state using the established manager-then-studio order. Some model manager operations re-resolve campaign/company context while holding the model-manager lock. The context resolver reads campaign identity.

If save capture and such a manager operation run concurrently, the lock order can be identity → model for capture and model → identity for context revalidation. This is a possible deadlock path; the audit did not establish that the normal Unity callback schedule runs these paths concurrently. Any joint implementation must preserve the D2 AIModels/AI Studio order and avoid adding another reverse lock dependency.

Department invalidation notifications inspected here are emitted after the department manager releases its lock, so that notification path does not show the same nested reversal.

### 3. Technology restore is not runtime-complete

`Plugin` constructs `AIModelManager` without the optional technology-catalog provider. The v7 parser explicitly rejects a nonempty technology section when the catalog needed to interpret its definitions is absent. This validation must not be bypassed or replaced with speculative catalog entries.

### 4. Persistence is atomic per envelope write, not per SaveKey collection

H6-D2 stages and publishes the AIModels plus embedded AI Studio candidate safely, and captures those sections under their existing locks. That does not make the weekly manager operation durable or coordinate it with other SaveKeys.

`SaveManager.SaveCurrent` catches an individual system's `SaveData()` exception, continues collecting other payloads, and may write the envelope without that SaveKey. The global save can therefore report a successful envelope write even though AIModels was omitted. This is a system-level data-preservation limitation; changing the global SaveManager is outside this audit's scope.

### 5. Unassigned and stale-revision work has no durable pool

When no active training task is routable, the model contribution processor returns without creating an AI Model contribution. The independent AI Research work path can still publish its own research work. There is no retained room-work record that can later be assigned to an AI Model task.

Accepted task-bound contributions preserve their original task ID and acceptance revision. Phase 6 progression currently consumes by training project, not by the contribution's task revision or active assignment. A joint allocator must define whether work accepted before a pause/resume revision remains eligible for that same task, and must never implicitly rebind it to a different task. For the requirement that unassigned work remain available, a separate unbound pending-room-work contract is required; the legacy-unbound Phase 6 wrapper is not a safe substitute.

## Required transaction architecture

The implementation should keep policy evaluation, calculation, and publication separate:

1. **Capture immutable input:** under the manager lock, capture campaign/company/week identity, manager revision, active typed tasks and revisions, eligible contributions, authoritative Phase 6 consumption, current project and technology states, capacity, and current operation/ledger revision. Resolve runtime policy/catalog dependencies before publication.
2. **Validate and allocate:** outside live-state mutation, validate task/room ownership and lifecycle, contribution identity and destination, source-version and objective availability, and policy version. Order all candidates deterministically. Enforce that total assignments for each contribution do not exceed its accepted value minus Phase 6 consumption and prior durable allocation/commit facts.
3. **Stage complete candidate state:** calculate Phase 6 project progress and cumulative consumption, technology evidence/progression candidates, allocation facts, task lifecycle changes, settlement projections, revisions, and the joint-week operation identity. Stage any explicit terminal-unapplied facts; do not silently discard residuals. Fail closed if policy, catalog, task, or source state is unavailable.
4. **Revalidate and publish once:** revalidate the captured identity and revisions, then swap complete prebuilt replacement state under the manager's existing lock. `LastProcessedTrainingWeek` or a future joint-week marker and all operation facts must be part of the same publication. Exceptions before the swap leave active state unchanged; no reported success until all candidate sections are published.
5. **Persist and replay:** save the joint facts as one AIModels state under the existing SaveKey, with deterministic serialization. A stable operation identity should be tied to campaign/company/week and the chosen policy/input fingerprint. Repeating the same identity and fingerprint is idempotent; same identity with different input must be rejected, not applied as a second operation. Do not rely only on process-local callback deduplication.

The existing v7 `LastProcessedTrainingWeek` is persisted but currently means Phase 6 training was processed. Reusing or changing its meaning for a joint transaction needs an explicit compatibility decision. The work-allocation ledger and settlement map are not in v7 persistence, so crash/reload-safe allocation facts cannot currently be obtained from those APIs alone. This audit does not prescribe a speculative schema version; the implementation task must decide whether to add durable facts or derive them losslessly from existing persisted evidence and progression records.

## Eighteen behavior scenarios to resolve and verify

| # | Scenario | Current behavior / required invariant |
|---|---|---|
| 1 | No active task in a room | Model intake creates no contribution. The independent AI Research contribution may still proceed. No AI Model work is buffered for later. |
| 2 | Active model-training task | Paired task-bound and Phase 6 records are accepted. Phase 6 alone consumes training work through its cumulative ledger. |
| 3 | Active technology task | The training-only router rejects it; no technology task contribution is produced by the production work path. |
| 4 | Paused or invalidated task | Task routing does not accept work for it. A future weekly allocator must allocate zero while it is ineligible and preserve pending value or record an explicit terminal fact. |
| 5 | Task pause/resume revision changes | Revision advances. The future allocator must define old accepted contribution eligibility for the same task and must not silently rebind it to a different task/revision. |
| 6 | Task or room reassigned during intake | The route checks room/department assignment and revalidates it before paired acceptance. Stale assignment must reject both records together. |
| 7 | Multiple departments/projects compete for compute | Phase 6 uses stable project-ID order and fully reserves a project's weekly compute or skips it. The joint policy must make cross-destination priority explicit and deterministic. |
| 8 | Insufficient or zero compute capacity | Capacity creates no work. A project without its full weekly compute requirement is skipped. The processed-week identity may still be recorded, so the same week is not a later retry after capacity changes. |
| 9 | Contribution is only partially consumed | The Phase 6 cumulative ledger records the actual amount; residual stays unconsumed. No technology use occurs today. |
| 10 | Several eligible contributions feed one training project | Phase 6 orders by contribution date then source event ID and stops at remaining required work. Joint allocations must preserve deterministic ordering and value caps. |
| 11 | Project has compute but no available contribution work | A fully reserved compute week can increment completed training weeks with zero processed work; required work remains authoritative for completion. |
| 12 | Training project completes with contribution residual | Unused accepted value is not transferred by Phase 6. Current settlement remains pending/in-memory; future behavior must explicitly retain or terminally settle it. |
| 13 | Technology objective has eligible work/evidence | Objective and evidence state APIs exist, but the weekly production path does not call technology evidence allocation or progression. |
| 14 | Technology requirements or policy/catalog are unavailable | Do not invent fallback definitions or claim success. Candidate evaluation must fail before publication, preserving active state. |
| 15 | Duplicate/replayed employee event | Work-cycle guards and manager source/contribution identity checks protect current intake in-process. Stable operation identity and durable facts are still needed for joint weekly replay. |
| 16 | Weekly callback repeats or arrives stale | Coordinator deduplicates calendar tuples; manager's persisted week identity rejects duplicate/stale Phase 6 processing. A joint marker must cover all destination state. |
| 17 | Failure after candidate calculations or during publication | Phase 6 stages calculations but publishes some fields before assignment/revision updates. Joint implementation must prepare all replacements first and have no partial-failure publication path. |
| 18 | Save/load/crash around weekly completion | AIModels v7 persists model/project/task/contribution/technology state, Phase 6 consumption, compute capacity, and the training week marker. It does not persist the settlement map or allocation ledger. Nonempty technology state also cannot currently restore through Plugin composition without a catalog provider. |

## Staged implementation plan

1. **Contract and dependency closure (next task):** define contribution conservation, pending/unassigned room-work identity, task-revision eligibility after pause/resume, terminal residual semantics, operation identity, and deterministic priority. Provide the production technology catalog to restore before enabling technology state.
2. **Technology intake only:** add a route that accepts technology-task contributions using the same stable source/contribution identity discipline as training. Keep the existing Harmony/vanilla AI Research behavior separate. Do not advance objectives yet.
3. **Prepared joint candidate:** create a pure candidate builder that consumes captured Phase 6 capacity/ledger facts and typed task-bound contributions, stages training and technology decisions together, and returns complete replacement state without mutation.
4. **Atomic manager publication and idempotency:** add a single manager commit boundary that checks identity/revisions and publishes all AIModels-owned weekly state and the joint-week operation identity together. Keep the existing Phase 6 consumption ledger authoritative.
5. **Durable settlement and persistence:** preserve stable allocation/operation identities and any terminal facts required for conservation in the AIModels SaveKey. Retain v6/v7 compatibility and legacy-unbound behavior. Do not claim crash-safe joint replay until these facts restore and validate.
6. **Enable lifecycle dispatch last:** register the joint processor only after restore dependencies and the transaction boundary work. Avoid changing weekly dispatch order until the operation owns all state it must commit.

## Invariant-based test matrix for implementation

- **Routing:** training and technology destinations are mutually exclusive per accepted work record; active task ID/revision, room binding, campaign/company, project/objective, and source version must match; stale candidates reject without mutation.
- **Conservation:** for each task-bound contribution, accepted amount equals Phase 6 consumed + technology committed + explicit terminal-unapplied + pending. No part can be consumed by both destinations. Legacy-unbound contributions never acquire task settlement.
- **Phase 6 authority:** recomputed training settlement equals the existing cumulative consumption ledger; changing allocation or technology code does not change Phase 6 consumption semantics, compute capacity, or ordering.
- **Capacity and deterministic priority:** total reserved compute does not exceed available capacity; capacity alone creates no work; equal inputs/policy versions produce byte-stable or structurally identical results and stable operation fingerprints.
- **Lifecycle:** paused, invalidated, stale-source, completed, and cancelled tasks follow explicit eligibility/terminal rules; accepted work never moves to an unrelated task. Verify unassigned work retention or explicitly reject that requirement before implementation.
- **Failure atomicity:** injected failures during dependency resolution, policy evaluation, arithmetic, candidate construction, revalidation, and pre-publication leave projects, consumption, technology state, tasks, settlements, operation markers, and AI Studio unchanged.
- **Idempotency/replay:** duplicate callback, same week after reload, and same operation/input fingerprint produce no second application; same operation ID with changed inputs is rejected. Crash-before-save and save-after-commit both have defined outcomes.
- **Persistence:** round-trip joint operation/allocation/settlement facts, Phase 6 ledger, task provenance/revisions, technology evidence/progression, and AI Studio; test v6/v7 migration and missing/invalid runtime catalog without partial publication.
- **Save boundary:** explicitly test/report that a SaveKey capture failure is not made safe by the current global SaveManager's continue-and-write behavior; do not infer global transactional guarantees.
- **Regression:** preserve the existing separate AI Research work path and its selected-node application; no change to the vanilla save format.

## Limitations and unresolved design questions

- Runtime technology catalog registration is absent from `Plugin`; the existing v7 validator must continue rejecting nonempty technology state until the real catalog is available.
- The contract does not define whether accepted contributions from an earlier revision become eligible when that same task resumes, nor how work produced while no task is active remains available without inventing a task ID.
- Settlement state and work-allocation operation fingerprints are not persisted by v7. No current production caller makes them durable.
- SaveManager can write an envelope after an individual SaveKey capture failure. Correcting that global behavior is out of scope; the joint task must not claim stronger save durability.
- Lock inversion is possible if campaign identity capture and manager context revalidation are concurrent; actual runtime concurrency was not proven. Avoid relying on a new broad lock to conceal it.
- The task lifecycle stores current state/revision, not transition history. The future system must use the represented state and stable revision; it must not fabricate historical transitions.
- No game launch, in-game verification, tests, or builds were performed for this read-only audit.

## Scope confirmation

This deliverable is an architecture audit only. No production code, tests, schemas, DTOs, runtime registration, SaveManager behavior, weekly progression, technology intake, technology activation, or Phase 6 consumption behavior was changed.
