# Phase 7D H6-D A5 — Persistence Architecture Audit

## Scope and status

This is a source-only persistence architecture audit. No runtime, test, project, or schema files were changed, and this report does not implement H6-D or enable joint weekly progression.

**Status: audit complete; implementation is not started.**

## Executive summary

The existing persistence boundary is `CampaignIdentityManager` under the `AIModels` save key. It wraps a campaign identity and model payload, stages model data before publishing it, and delegates model serialization to `AIModelManagerPersistence` (currently inner `StateVersion = 6`). Preserve that owner and key; do not introduce a second save owner for model, technology, task, contribution, or settlement state.

The current inner payload covers models, training projects, legacy department-to-project assignments, legacy training contributions, their Phase 6 consumption ledger, base compute capacity, the last processed training week, and embedded AIStudio data. It does **not** capture technology project snapshots, typed task assignments/history, task-bound contributions, settlements, or the work-allocation ledger. `PublishState` clears the omitted state and reconstructs only legacy model-training assignments. A load/save round trip can therefore discard H6-D state even though the envelope write itself is atomic.

Adopt inner schema version 7 as one manager-owned aggregate. Treat Phase 6's cumulative consumption ledger as authoritative for training-consumed work; derive that settlement projection rather than persisting a second independently mutable copy. Persist other accepted task contribution provenance and any non-derived settlement facts. Make save capture and load publication coherent, and ensure failures abort rather than produce a success-shaped partial save or restore.

## Persistence ownership and current inventory

| State component | Current owner / location | Current persistence | H6-D disposition |
|---|---|---|---|
| Campaign identity and model payload envelope | `CampaignIdentityManager`; `SaveKey = "AIModels"` | Persisted as the existing outer payload | Keep this owner/key and outer format. Continue to bind payload identity to the active campaign/company. |
| Model registry, sequences, training projects, evaluation/version history, base compute capacity, last processed week | `AIModelManager` / `AIModelManagerPersistence` | Persisted in inner schema v6 | Preserve and migrate. Validate all cross-references and exact evaluation/version provenance. |
| Legacy room-to-training-project assignments | `AIModelDepartmentAssignmentManager` | Persisted as `Assignments`; restored with `RestoreLegacyAssignments` | Keep as compatibility input during migration. Do not treat it as a substitute for typed task state. |
| Registered physical AI Research department identities | `AIResearchDepartmentManager`; separate `SaveKey = "AIResearchDepartments"` | Persisted separately; reconciled against live rooms after load | Keep the existing owner. Persist only stable room references in AIModels state and validate them after all keys have loaded. Do not duplicate department records. |
| Selected research node per department | `AIResearchDepartmentSelectionManager`; separate `SaveKey = "AIResearchDepartmentSelections"` | Persisted separately | Leave under its existing owner; it is not model-task persistence. |
| AIStudio assignments | `AIStudioAssignmentManager`, embedded in the AIModels payload | Persisted in schema v6 and staged separately under its own lock | Preserve its existing payload compatibility. Coordinate its snapshot/publication with the AIModels aggregate; a separate lock currently permits a cross-manager snapshot gap. |
| Technology project state: baseline/candidate states, objectives, evidence allocations/limits, progression records | `AIModelManager._technologyProjects` / `AIModelProjectTechnologyState` | Not persisted; `PublishState` clears it | Persist exact state in schema v7, including project/model/campaign/company/specialization/source-version identity and every objective/evidence/progression record required to resume. Validate against current runtime catalogs and project history. |
| Typed task identity, active/paused/completed/invalidated lifecycle, revisions, and history | `AIModelDepartmentAssignmentManager` and task types | Not persisted as typed task state | Persist current state and lifecycle history, including stable task identity, department, revision, transition reason, and dates/operation identity. Validate task targets against the restored model/project/technology state. |
| Legacy training contributions and Phase 6 cumulative consumption | `AIModelManager` | Persisted in schema v6 as `TrainingContributions` and `TrainingContributionConsumption` | Preserve exact contribution provenance and ledger amounts. This cumulative ledger is authoritative for training work already consumed. |
| Task-bound contributions and source deduplication | `AIModelManager._taskContributions`, `_taskContributionSources`, `_taskContributionIds` | Not persisted | Persist accepted task-bound contribution records, source-event identity, processor version, task revision/identity, immutable employee/department/date/skill/work provenance, and deduplication identity. Restore deduplication indexes from validated records rather than treating them as unrelated state. Preserve legacy-unbound records as explicitly unbound; never infer a typed task retroactively. |
| Contribution settlements | `AIModelManager._taskContributionSettlements` | Not persisted | Reconstruct the training-consumed component from the Phase 6 ledger. Persist any independently committed technology work or explicit terminal-unapplied disposition only if those transitions become durable; validate conservation before publication. |
| Work-allocation ledger and revision | `AIModelManager._workAllocationLedger` | Not persisted; reset on publish | Persist accepted allocation intent and its revision if it affects future allocation decisions. Do not persist temporary weekly calculations; derive those from the saved intent and the authoritative task/contribution ledgers. The implementation must distinguish these two meanings explicitly. |
| Evidence/consumption/technology registry revisions and evidence authority epoch | `AIModelManager` | Not persisted | Treat as runtime concurrency tokens, not durable identity. Rebuild revisions/epochs on load after publishing the durable snapshot; never serialize a process-local epoch as provenance. |
| Runtime catalogs and policies | Registered code/runtime providers | Not persisted | Persist stable IDs and the applicable policy/catalog version or fingerprint with dependent state. Reject or quarantine unknown/incompatible references; never invent definitions during restore. |

### Schema history and migration implications

`AIModelManagerPersistence` accepts inner state versions 1–6:

1. **v1:** core models/projects/assignments; no persisted contribution history.
2. **v2:** adds legacy training contributions.
3. **v3:** requires contribution `SourceVersionNumber` to match the associated project.
4. **v4:** adds base compute capacity, last processed training-week identity, and per-contribution cumulative consumption.
5. **v5:** adds the current evaluation-state representation, including evaluation identity/criterion data.
6. **v6:** adds the embedded AIStudio payload.

For versions before v4, the current migration reconstructs contribution consumption by sorting a project's contributions by date and source event and assigning enough work to match `TrainingWorkCompleted`. That is deterministic accounting reconstruction, **not** proof of which contribution was historically consumed. Preserve this distinction in migration metadata/logging. For v4–v6, retain the exact persisted cumulative consumption values and week identity. Existing migration/validation rejects a project when its progress cannot be reconciled with accepted contribution work.

## Proposed schema v7

The following is illustrative JSON for the **inner** `AIModels` state; it is not a new sidecar or second save owner. Existing v6 fields remain compatible unless explicitly superseded.

```json
{
  "StateVersion": 7,
  "ModelSequence": 12,
  "ProjectSequence": 18,
  "BaseComputeCapacity": 1.0,
  "LastProcessedTrainingWeek": {
    "CampaignId": "campaign-guid",
    "OwnerCompanyId": "42",
    "Date": { "Year": 3, "Month": 6, "Week": 2 }
  },
  "Models": [],
  "Projects": [],
  "Assignments": [],
  "TrainingContributions": [],
  "TrainingContributionConsumption": [],
  "Tasks": [
    {
      "Identity": {
        "TaskId": "technology-development:objective-id",
        "Type": "TechnologyDevelopment",
        "CampaignId": "campaign-guid",
        "OwnerCompanyId": "42",
        "DepartmentId": 7,
        "ProjectId": "project-id",
        "ModelId": "model-id",
        "SpecializationId": "specialization-id",
        "SourceVersionNumber": 1,
        "SourceVersionId": "model-id:v1",
        "ObjectiveId": "objective-id"
      },
      "State": "Active",
      "Revision": 4,
      "History": []
    }
  ],
  "TechnologyProjects": [],
  "TaskContributions": [],
  "SettlementFacts": [],
  "WorkAllocations": {
    "Revision": 3,
    "Entries": []
  },
  "AIStudio": {}
}
```

Arrays and maps must have deterministic serialization order. Validate exact identity, ownership, revisions, source-event uniqueness, amounts/ranges, enum values, and all references before creating a publishable state. Do not serialize runtime object graphs, locks, caches, event handlers, or process-local revisions.

## Snapshot, lock, and commit design

### Save snapshot

- `SaveManager.SaveCurrent` holds its own registry lock while calling each subsystem's `SaveData`, but it does not freeze subsystem mutations. Each system is captured sequentially; atomic replacement protects the **file**, not a consistent cross-system point-in-time snapshot.
- `AIModelManager.CaptureState` holds the manager lock while copying core collections, but its state DTO currently omits technology/task/settlement/allocation state. The embedded AIStudio state is captured afterward under a different lock.
- Use a save snapshot barrier or equivalent version-validated snapshot protocol for all H6-D inputs. Capture one immutable manager aggregate (including typed tasks and their ledgers) and coordinate the AIStudio/department references without introducing reverse lock acquisition. If snapshots use revisions, retry or fail explicitly when any participating revision changes during capture.
- Preserve the established lock order: manager operations already consult department identity while holding manager state, whereas department invalidation notifies subscribers after releasing the department lock. Do not add a department-lock-to-manager-lock path. Avoid holding multiple manager locks at once where possible; use a coordinator/revision check rather than a new opposing lock order.
- Fix the save collector's failure semantics as part of persistence hardening: `SaveManager` currently logs an exception from one `SaveData` call and continues building/writing the envelope without that system's payload. A failed AIModels capture must fail the save (or retain a provably safe prior payload under an explicit policy), not write a success-shaped envelope that silently omits it.

### Restore and publication

1. Reset systems for the target slot as today; read and validate the envelope.
2. Let the existing `CampaignIdentityManager` validate outer payload version, campaign identity, and ownership.
3. Parse v1–v6 through explicit migration steps into the v7 in-memory aggregate. Parse all v7 model, technology, task, contribution, settlement, allocation, and embedded AIStudio inputs without mutating live state.
4. Validate internal references and invariants: model/project/version ownership; exact contribution-source identities and deduplication; task-to-department/project/objective references; technology objective/evidence allocations against contribution limits; weekly identity; consumption/progress equality; settlement conservation; and work-allocation bounds.
5. Validate external references against the loaded department records and registered catalogs/policies. Because department identity and selection use separate save keys, perform this cross-key check only after those systems have loaded; `OnSaveLoaded` is already a post-load lifecycle point.
6. Prepare replacement maps, indexes, caches, and the staged AIStudio state fully. Do not partially mutate live manager state while validating.
7. Publish the entire durable AIModels aggregate at one commit boundary. Prefer an immutable aggregate/reference swap or prebuilt replacement collections under the manager lock; assignment state, ledger state, and processed-week identity must not be published in separate failure-prone steps. Coordinate AIStudio publication with this boundary so readers cannot observe one half. Rebuild ephemeral epochs/revisions and derived settlement projections only after the durable state is accepted.
8. If validation or preparation fails, reject the complete AIModels state, log the precise reason, preserve the rejected payload according to the existing campaign-identity policy, and leave the manager in a known empty/reset state. Do not publish valid-looking subsets. SaveManager's per-system load isolation may continue loading other keys, but the AIModels key itself must be all-or-nothing.

The existing `CampaignIdentityManager` already stages AIModel data before calling `PublishState`, and rejects an invalid AIModels payload rather than adopting it. Keep that transaction boundary and extend it. Its AIStudio restoration currently permits model state to stage while substituting empty AIStudio state and retaining the payload on AIStudio validation failure; preserve or deliberately tighten that existing compatibility behavior, but test it explicitly and never silently discard the preserved payload.

## Settlement decision

Use the **cumulative Phase 6 contribution-consumption ledger as the source of truth** for ModelTraining consumed work. Do not independently persist a second training-consumed counter in `SettlementFacts`: a crash or migration could make it disagree with project progress or consumption. On restore, derive the training settlement view from accepted contribution amount minus ledger consumption, with conservation checks. Keep settled work and pending work mathematically tied to the same contribution ID.

Technology commitment and explicit terminal-unapplied work are not derivable from the Phase 6 ledger. If/when either becomes durable, persist the exact transition fact (amount, reason where terminal, source contribution, task identity/revision, and idempotency operation identity) and reconstruct the settlement projection from those facts. The current additive `TryRecordTrainingSettlement` API is not idempotent on its own; its callers must supply stable operation identity or the transition must be guarded by a revision/ledger transaction. Do not persist both an authoritative settlement and an independently mutable mirror.

Legacy contributions lacking a task binding remain phase-6/legacy accounting only. Never assign them to a typed task during load just because a current project or room mapping appears to match.

## Exception-safe weekly commit plan

The weekly processor must treat project progress, per-contribution consumption, task progress/settlement facts, assignments or task lifecycle changes, work-allocation revision, and `LastProcessedTrainingWeek` as one logical commit:

1. Validate campaign/company/week identity and reject a duplicate or out-of-order week before changing state.
2. Under a stable manager snapshot/revision, compute all training and technology work against available contribution remainder, task targets, project requirements, compute capacity, and allocation limits. Build replacement state and settlement facts in temporary collections; perform checked arithmetic and all validation before publication.
3. Ensure retries are idempotent by week identity plus stable contribution/operation IDs. Phase 6 consumption remains cumulative and authoritative.
4. Reacquire the commit boundary and verify the source revision has not changed. If stale, discard the prepared candidate and return an explicit stale/conflict result.
5. Publish the complete prepared aggregate in one no-fail swap. Advance the last-processed-week marker in that same swap.
6. On any failure before publication, retain all old live state and report the failure. Do not advance the week marker, update some assignments, or leave partially consumed contribution values behind.

The current training processor stages project and consumption calculations, but publication still includes multiple state changes. A failure during later publication can leave earlier assignments or writes applied. H6-D must not rely on a sequence of potentially throwing setters as a substitute for aggregate commit.

## Migration and compatibility policy

- Write only v7 after successful load/validation; retain the existing outer campaign identity and AIModels save owner.
- Migrate v1–v6 through explicit, testable version steps, then run one v7 validator. Preserve the current v1–v3 deterministic consumption reconstruction only as an explicitly marked inferred migration; do not claim exact historical provenance.
- Preserve v4–v6 cumulative consumption and processed-week identity exactly. Never reset a valid consumed amount to pending or replay an already processed week.
- Convert existing room/project assignments into legacy-compatible active model-training assignment state using current behavior. Do not fabricate typed lifecycle history or technology assignments that were never saved.
- Mark migrated historical contributions as legacy/unbound when no typed task provenance exists. Preserve source IDs and accepted values; reject duplicates/conflicts rather than merging them.
- Unknown technology IDs, unsupported policy/catalog versions, malformed objective evidence, or invalid department references must fail/quarantine the affected AIModels aggregate with explicit diagnostics. Do not synthesize technology state from current defaults or current released model state.
- Keep AIStudio v6 migration and its existing preservation semantics. Test missing/malformed embedded AIStudio separately from invalid core model state.
- Reject unsupported future schema versions without overwriting the unknown payload. Do not perform destructive “best effort” partial restores.

## Required verification matrix

| Area | Required cases and assertions |
|---|---|
| Current round trip | Save/load all v7 state and compare stable IDs, provenance, task revisions/history, technology snapshots, allocations, consumption, settlement projection, and processed-week marker. Confirm derived runtime epochs are recreated, not copied. |
| Legacy migrations | Fixtures for v1 through v6; verify defaults, evaluation/version preservation, AIStudio behavior, assignment compatibility, and exact v4–v6 ledger preservation. For v1–v3, assert reconstructed consumption is marked/instrumented as inferred. |
| Migration invariants | Completed project without enough accepted work fails; project progress must equal consumed work; no consumed amount becomes pending; duplicate IDs/source events fail; malformed version/date/decimal/enum fails. |
| Ownership/references | Wrong campaign/company, missing model/project/version/department/objective, stale source version, invalid specialization, unknown technology/policy ID, and incompatible catalog version are rejected before publication. |
| Task lifecycle | Round-trip active, paused, completed, invalidated tasks and their revision/history; validate one active task constraints, department identity, lifecycle reason, and stale-revision behavior. Legacy assignments must not create fabricated task history. |
| Contribution provenance | Round-trip training and task-bound records including employee, department, task revision, source version, processor version, source event, date, skill snapshot, accepted value, and deduplication; legacy-unbound inputs remain unbound. |
| Settlement | Derive training consumption from the cumulative ledger; test conservation at zero, partial, and fully consumed; persist/reconstruct technology and terminal facts; duplicate operation IDs cannot settle twice; invalid task type or over-settlement fails. |
| Technology | Round-trip baseline/candidate states, objectives, policies, evidence limits and allocations, progression records, source-version identity, and operation identity. Invalid or missing catalog references fail atomically. |
| Allocation ledger | Persist/rebuild accepted allocation intent and revision; verify limits and task identities. Confirm ephemeral weekly calculations are recomputed, not restored as committed work. |
| AIStudio and departments | Preserve existing AIStudio fixtures and malformed-payload retention behavior. Load/save the three existing save keys in varied registration order; remove stale department references only at the documented reconciliation point; do not duplicate department identity. |
| Atomic load | Inject failures during parse, validation, staging, allocation, and pre-publication preparation; assert the old/reset aggregate is unchanged and no subset is visible. Assert logs/status identify the failure and the rejected payload is preserved. |
| Atomic weekly processing | Inject failure at each calculation/preparation stage and stale-revision conflict; assert projects, ledgers, assignments, settlements, allocations, and week marker are all unchanged. Retry a successful week and assert exactly-once effect. |
| Snapshot/save failure | Mutate manager/AIStudio/department state during capture; assert coherent snapshot or explicit retry/failure. Make a registered `SaveData` throw; assert no envelope is written without its payload and the save reports failure. |
| Regression/build | Run focused persistence and manager/progression tests, then the full TestRunner suite and Release builds for the mod and relevant test/probe projects. |

## Recommended implementation sequence

1. Specify the v7 durable-state DTO and settle whether accepted work allocations are durable user intent (recommended) or a derivable cache. Define catalog/policy compatibility identifiers and source-event idempotency.
2. Add immutable capture objects and exact serializers/parsers for technology projects, typed task assignments/history, task contributions, settlement facts, and allocation intent. Keep them under the existing AIModels owner.
3. Add cross-state validation and v1–v6 migration to a complete staged aggregate. Make unknown references and invalid conservation fail before live mutation.
4. Refactor restore/publication to one prepared aggregate commit and coordinate AIStudio without reverse lock order. Rebuild transient indexes, epochs, and derived settlement projections from the validated state.
5. Refactor weekly processing to stage and atomically publish all related state, including the processed-week marker; retain Phase 6 cumulative consumption as authoritative.
6. Harden `SaveManager` collection semantics so a subsystem serialization exception cannot result in a partial envelope being written as a successful save; add a consistent-snapshot mechanism for cross-key captures.
7. Add migration, round-trip, fault-injection, concurrency/snapshot, and regression tests from the matrix. Only after these pass should joint progression be considered as a separate gated task.

## Blockers and boundaries

- The work-allocation ledger's durable semantics must be made explicit before choosing its final wire contract. This audit recommends persisting committed allocation intent and deriving weekly calculations.
- Technology definitions and policy compatibility are supplied at runtime; their stable IDs/versioning must be available to validators before the v7 serializer can safely restore state.
- SaveManager currently captures independent keys sequentially and continues after an individual `SaveData` exception. Atomic disk replacement alone does not provide an atomic application snapshot; save coordination and failure propagation are required.
- AIStudio has an independent lock and publication path. It must participate in a coherent snapshot/commit or be governed by a shared coordinator.
- The legacy v1–v3 migration cannot recover exact historical contribution consumption. Keep its deterministic reconstruction labeled as inferred and do not fabricate task-bound provenance.

## Final status

**A5 audit complete.** The current save path is insufficient for H6-D task/technology/contribution/settlement continuity. The recommended design is schema v7 under the existing `AIModels` owner, with staged validation, preserved Phase 6 consumption, explicit typed provenance, derived training settlement, coordinated snapshots, and exception-safe aggregate publication. This report is the only requested A5 deliverable; no runtime behavior or joint progression was changed.
