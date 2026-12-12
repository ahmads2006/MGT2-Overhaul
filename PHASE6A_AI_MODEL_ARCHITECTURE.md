# Phase 6A — AI Model Development Architecture & Feasibility Audit

## Scope and evidence

This report is based on inspection of the current repository implementation. It is an architecture and feasibility audit only: no source code, migrations, game files, or deployment artifacts were changed. No game runtime verification was performed.

Throughout this report:

- **Verified** means directly represented in the inspected repository.
- **Recommendation** describes a proposed Phase 6 design, not existing behavior.
- **Needs runtime verification** identifies an assumption that source inspection or unit tests cannot establish.

Relevant implementation files include:

- `Systems/AIResearch/AIResearchCatalog.cs`
- `Systems/AIResearch/AIResearchManager.cs`
- `Systems/AIResearch/Models/ResearchNodeDefinition.cs`
- `Systems/AIResearch/Models/ResearchNodeState.cs`
- `Systems/AIResearch/Models/ResearchNodeProgressData.cs`
- `Systems/AIResearch/Models/AIResearchSaveData.cs`
- `Systems/AIResearch/Departments/AIResearchDepartmentManager.cs`
- `Systems/AIResearch/Departments/AIResearchDepartmentSelectionManager.cs`
- `Systems/AIResearch/Work/AIResearchWorkService.cs`
- `Systems/AIResearch/Work/AIResearchProgressProcessor.cs`
- `Systems/AIResearch/Work/AIResearchWorkContribution.cs`
- `Systems/AIResearch/Events/AIResearchEvents.cs`
- `Core/ModManager.cs`
- `Core/IModSystem.cs`
- `Core/Events/EventBus.cs`
- `Core/Persistence/SaveManager.cs`
- `Core/Persistence/SaveDataEnvelope.cs`
- `Core/Persistence/IModSaveData.cs`
- `Core/Lifecycle/GameLifecycleCoordinator.cs`
- `Patches/Lifecycle/TimeProgressionPatch.cs`
- `Patches/AIResearch/AIResearchWorkPatches.cs`
- `Plugin.cs`

## 1. Existing Phase 5 architecture (verified)

### Research domain and progression

`AIResearchCatalog` contains immutable `ResearchNodeDefinition` instances with stable string IDs, categories, AI-node prerequisites, vanilla unlock prerequisites, positive work costs, minimum duration in weeks, optional availability dates, and unlock-effect IDs. Catalog construction validates duplicate IDs, invalid costs and references, and cycles in AI prerequisites.

`AIResearchManager` implements `IAIResearchService`, `IModSystem`, and `IModSaveData`. It owns completed node IDs and per-node progress. `ResearchNodeState` is a computed view of a definition and its status/progress; `ResearchNodeProgressData` stores accumulated work, elapsed weeks, and start date fields. Research work is aggregated globally by node, so contributions from separate departments can advance the same node.

Work is accepted through `ApplyResearchWork(nodeId, workAmount, departmentId)`. It validates node existence, availability, completion, and remaining work; clamps accepted work to the remaining cost; updates progress under a lock; and completes a node only after both work cost and minimum elapsed weeks are satisfied. It publishes start, progress, completion, and availability events after leaving the state lock.

`AIResearchProgressProcessor` validates contribution identity, employee assignment, persistent department identity, the immutable published node ID, node definition/state, eligibility, and work amount. It uses that published ID when applying work; it does not redirect an in-flight contribution to a subsequently selected node. It keeps bounded replay protection for sequence IDs. The employee skill side effect is invoked only after successful application.

### Department identity and assignment

`AIResearchDepartmentManager` stores mod-owned department identity by vanilla room ID. The physical room remains type 2 (vanilla Research Room). Identity validation also checks the stored kind/schema and live physical room type; load reconciliation removes missing room records and quarantines conflicting or stale identities.

`AIResearchDepartmentSelectionManager` stores one selected research node ID per room ID and validates the node against the current catalog. It removes selections for invalidated departments and for rooms missing on load. `AIResearchManager` stores node progress globally; the room selection determines the destination of new work, not an isolated per-room research track.

### Employee-work integration

`AIResearchWorkService` maintains per-employee work sessions and thread-local work-frame/cycle scopes, validates/revalidates room assignment, creates unique contribution sequence IDs, snapshots the selected node when publishing, and routes through the EventBus. `AIResearchWorkContribution` carries an immutable target and processing acknowledgement state.

`AIResearchWorkPatches` integrates with `characterScript.UpdateWork`, `WORK_Forschung`, and `taskForschung.Work(float)`. The direct AI route calculates work from the existing vanilla research formula and verified work-result/critic helpers, then publishes directly into the AI progress processor. AI contributions do not call `taskForschung.Work(float)` to create AI progress. Vanilla room/task execution is preserved for ordinary rooms; AI error routing is designed to suppress unintended vanilla research fallthrough.

Current employee work calculation is research-specific: it uses `s_forschen`, workstation quality, vanilla `GetWorkResult`, the vanilla critic path, and the configured Researcher multiplier. The existence of this formula does **not** establish correct model-training productivity across specializations. Profession-to-skill mapping and safe training calculations must be investigated independently before implementation.

### Events and time progression

`EventBus.Publish<T>` is synchronous and invokes a snapshot of subscribers sequentially on the publishing thread; each subscriber exception is logged and isolated. Existing AI research events are `AIResearchStartedEvent`, `AIResearchProgressChangedEvent`, `AIResearchAvailabilityChangedEvent`, and `AIResearchCompletedEvent`. Employee work session start/end and immutable contribution events are defined with the work integration.

`TimeProgressionPatch` dispatches `OnDayPassed` after `mainScript.WochenUpdates()` and `OnMonthPassed` after `mainScript.MonatlicheUpdates()`. Despite the lifecycle interface's “day” naming, the inspected game integration treats the game's week counter as the weekly work-time unit. `GameLifecycleCoordinator` deduplicates calendar callbacks. A training system should use this established weekly callback for time-based upkeep and elapsed-time tracking, not a Unity frame/update loop.

### Registration and persistence

`Plugin.Awake` constructs and registers systems with `ModManager`; registration automatically registers any system implementing `IModSaveData` with `SaveManager`. Systems initialize in stable ascending priority order. The current Phase 5 registration is: departments, research manager, department selections, progress processor, and work service, with their configured priorities controlling lifecycle ordering.

The sidecar envelope is keyed to a `SaveIdentity`, is JSON, and currently uses envelope schema version 1. `SaveManager` resets persistent systems before loading, then loads each registered save key; a missing sidecar resets systems to defaults. Sidecar writes use temporary-file replacement and backup recovery. The root envelope and each subsystem payload have separate versioning responsibilities. `AIResearchManager` payload version 2 migrates its version-1 single-active-node fields into version-2 per-node progress. Department and selection payloads are currently version 1.

On new game, `SaveManager.OnNewGame()` resets all persistent systems and lifecycle callbacks are dispatched. On save load, systems reset before payload loading and then receive `OnSaveLoaded`; department records are reconciled against loaded rooms. Returning to the main menu clears active save identity and calendar guards but does not itself persist or reset all domain state. The normal safety boundary is save/load/new-game lifecycle behavior; a new system must not rely on menu return to save progress.

## 2. Recommended model domain

AI research and AI models should remain separate domains. A completed research node may satisfy a model-development prerequisite, but it must never instantiate a model or mutate model state as a side effect.

### Minimal entities

| Entity | Recommendation and responsibility |
|---|---|
| `AIModelType` | A closed specialization identifier: Graphics, Programming, Audio, Animation, or Game Intelligence. Persist stable string IDs (or explicitly versioned enum values), not localized display labels. |
| `AIModelDefinition` | Static catalog entry describing stable type ID, display/localization key, research-node prerequisite IDs, permitted evaluation metric IDs, and base training/resource requirements. Immutable and validated at initialization. |
| `AIModel` | Persisted company-owned model aggregate: stable model ID, specialization/type ID, lifecycle status, creation metadata, current released version number, and immutable released-version history. |
| `AIModelTrainingProject` | Persisted project aggregate: stable project ID, target model ID (or proposed model ID for initial development), source version for improvements, assigned department ID, progress and elapsed weeks, resource reservation/consumption, and project status. This can represent both initial development and further training; a separate `AIModelTrainingState` class is not required initially. |
| `AIModelVersion` | Immutable release snapshot: monotonically increasing version number, evaluation result, training provenance, and release date. Prior released versions are never overwritten. |
| `ModelEvaluationResult` | Immutable, versioned metrics and evaluation metadata. The metric schema/version must be persisted so future balance or evaluator changes do not reinterpret historical versions. |
| `TrainingResourceRequirements` | A value object on a definition/project for required abstract compute units, cash/upkeep (if approved), or other explicitly modeled resource. Keep it small until game economy and compute rules are verified. |

Do not introduce a separate `AIModelTrainingState` unless it becomes necessary to represent lifecycle states distinct from the project aggregate. Avoid storing derived values (for example “quality so far”) when they can be reliably recomputed from persisted project progress and a versioned evaluator.

### Model ownership

**Recommendation:** persist models and projects in a player-save-scoped `AIModels` payload. This naturally separates campaigns through `SaveIdentity`; do not create a global cross-save model registry. Before implementation, verify the vanilla player-company identity API and whether an additional owner ID is stable/useful across save loads. No inspected Phase 5 model currently establishes an AI model ownership contract.

## 3. Research prerequisites without tight coupling

Model definitions should reference stable research node IDs as prerequisite data, but the model domain should not depend directly on `AIResearchManager` internals or its mutable save model.

**Recommendation:** define a small read-only contract such as `IAIResearchPrerequisiteProvider` with a query for completion of a stable node ID (or a batch immutable set/snapshot). Provide an adapter over `IAIResearchService` in the composition root. The adapter returns false for unknown node IDs and must not infer completion from unlock-effect IDs. Model creation checks all required IDs before reserving resources and again before committing initial project start if the operation can span calls.

Keep the dependency one-way: model systems may query research completion; research systems do not know about model entities or create them. Existing `GetCompletedUnlockEffectIds()` is not an adequate prerequisite API because effects and node IDs are different concepts.

## 4. Training lifecycle and capacity

### Project state transitions

Recommended explicit state machine:

1. **Create request** — validate specialization, unique ID, player-company scope, and research prerequisites.
2. **Project started** — atomically reserve/charge approved start resources and associate the project with a valid department. Initial development creates a draft model identity; further training records the released source version.
3. **Training** — accepted employee work adds project progress. Weekly lifecycle ticks update elapsed weeks and recurring costs only when the project is eligible and has capacity/resources.
4. **Training complete** — work and any minimum duration/resource thresholds are met; project becomes ready for evaluation. This does not release a usable version.
5. **Evaluated** — a versioned deterministic evaluator produces an immutable result.
6. **Released** — the model appends a version snapshot (initial version 1; each improvement increments monotonically) and updates current released version. Training completion and evaluation alone do not mutate a prior release.
7. **Further training** — a new project targets the existing model and records its source version; releasing it appends the next version without altering previous versions.
8. **Cancelled/paused/blocked** — release reservations according to explicit policy; preserve consumed costs and progress as appropriate. Define whether cancellation is allowed before implementing UI.

### Employee contributions

**Recommendation:** reuse the existing valid AI Research Department identity and workstation allocation, but do not conflate AI research work with model training. Add an explicit per-department work assignment/mode and a separate model-training contribution/processor contract. The current selection manager only selects research node IDs, and the current contribution processor only processes research contributions; do not smuggle model project IDs into research node IDs.

A department should have one active work assignment at a time: either its selected research node or one model training project. Keep the existing research selection behavior unchanged when the department is in research mode. A model project may receive work from multiple employees/departments if capacity permits. Use a unique epoch/sequence contribution ID, immutable project/model/version target, assignment revalidation, bounded duplicate protection, and accepted-only side effects analogous to the hardened research flow.

Before sharing the employee work seam, extract or add a narrow dispatch boundary that preserves the validated `UpdateWork` lifecycle and vanilla scheduler checks. Do not copy the full Harmony scheduler patch or create another patch over the same method. The scheduler should route a valid AI department work cycle to the selected AI project domain; an invalid/failed model route must not fall through into vanilla research.

Productivity must use verified employee attributes relevant to each specialization. Do not reuse `s_forschen` as a universal model skill or assume profession names imply model capability. Verify employee generation, skill distributions, `GetWorkSpeed`/`GetWorkResult`, workstation quality, availability, and thread context first. Keep a clear separation between eligibility (any existing profession may be eligible) and contribution amount. If game data does not yield defensible specialization factors, expose a documented/configurable, bounded factor only after deterministic equal-condition tests.

### Abstract compute and resource costs

No abstract compute-capacity subsystem exists in the inspected code. Do not create physical GPU/server room types or furniture.

**Recommendation:** introduce a small company-scoped `ComputeCapacityState`/service with a deterministic capacity budget and explicit project allocation. Initially capacity may be a mod-owned abstract pool, with a future provider interface allowing physical infrastructure integration. Training work is capped by both employee contribution and allocated compute; compute should constrain throughput rather than create progress by itself.

Support multiple persisted projects, but enforce:

- at most one active project assignment per department;
- total active allocations cannot exceed available company compute capacity;
- no project progresses while paused, blocked, unassigned, or underfunded;
- weekly recurring compute upkeep and any cash costs are applied once per unique game week;
- capacity contention uses a deterministic policy (for example explicit player allocation, not nondeterministic iteration order).

Keep initial limits simple and explicit. Avoid hidden arbitrary per-company project caps; available compute and department assignment are clearer constraints. Decide whether projects reserve compute continuously or compete for a shared weekly pool before implementation.

The repository's `IStockFinancialService` is a stock-market-specific abstraction. Its `Pay` method returns `void`, and the vanilla adapter has best-effort reflective fallbacks; it is not an adequate transactional resource-debit contract for model training. If model training consumes player cash, add a narrowly scoped, testable resource/economy boundary with a success/failure result and verified game implementation. Validate insufficient funds and debit/commit ordering; never directly mutate `mainScript.money`.

## 5. Evaluation and versioning

Keep research unlock, training effort, evaluation, and release as separate operations.

**Recommendation for initial measurable metrics:** define common normalized metrics such as `Capability`, `Reliability`, and `Efficiency`, plus specialization-specific dimensions selected by definitions (for example visual fidelity, code correctness, audio quality, animation coherence, or gameplay decision quality). Store numeric metric values with explicit ranges/units and evaluator schema version; do not hardcode localized labels as identifiers.

Evaluation should be a deterministic pure domain service over a frozen training-project snapshot, specialization definition, accepted work/progress, source version (for improvements), and approved research prerequisites. A seeded/random evaluator is not recommended for the first version because it complicates repeatability and save/load tests. Exact scoring formulas, caps, diminishing returns, and balance weights are unresolved and require design calibration; no numbers are asserted here.

Lifecycle distinctions:

- **Initial model creation:** a project may establish a draft model identity after prerequisites and resource checks.
- **Training completion:** project meets work/time/capacity requirements; no release occurs yet.
- **Evaluation:** produces a versioned, immutable result.
- **Version release:** appends version 1 or the next monotonic version number and marks it current.
- **Further training:** references the previous current version; release appends a new version while retaining old metrics and provenance.

Avoid mutating released metrics or “upgrading” a model version in place. Model use by future systems should reference a specific released version ID, not “latest” implicitly, where reproducibility matters.

## 6. Persistence and lifecycle design

**Recommendation:** register one `AIModelManager` (or equivalently named domain manager) as both `IModSystem` and `IModSaveData` with stable `SaveKey = "AIModels"`. It owns model aggregates, training projects, and abstract compute allocations; split into separate systems only when independent lifecycle/state boundaries become justified.

Suggested payload contents:

- payload `Version`;
- models keyed by stable model ID, including type, lifecycle status, current version, and ordered immutable version records;
- training projects keyed by stable project ID, including targets/source version, progress, start metadata, assigned department, project state, and resource state;
- compute capacity/allocation state if it is campaign state;
- deterministic weekly idempotency key such as `(year, month, week)` for recurring training/upkeep processing.

Do not change vanilla serialization. A new system payload is compatible with the current root sidecar envelope schema v1; older sidecars simply have no `"AIModels"` key and should load as an empty system. Use a model-payload version and local migrations if shape changes later. Do not bump the root schema unless the envelope itself changes.

Lifecycle behavior:

- `Initialize`: validate static model definitions, wire the research prerequisite adapter, subscribe to any necessary EventBus events.
- `OnNewGame` / `ResetState`: clear models, projects, allocations, and idempotency markers.
- `LoadData`: validate IDs, enum/type identifiers, project references, version ordering, finite/ranged values, and duplicate records; ignore/quarantine invalid records with explicit logs rather than inventing defaults that look successful.
- `OnSaveLoaded`: reconcile assigned department IDs against live department identities and mark projects unassigned/blocked if their department is gone; do not delete the model or completed versions.
- `OnDayPassed`: process exactly once per unique week for elapsed duration, capacity use, and recurring costs; keep work contribution acceptance separate.
- `OnMonthPassed`: only for explicitly monthly economy/reporting behavior; do not double-charge if weekly accounting already applies.
- `OnSave`: flush in-memory state if needed; `SaveManager` serializes it through the existing atomic sidecar process.
- `OnShutdown`: dispose subscriptions and clear transient employee/work scopes; persistent data remains in the sidecar.
- Main menu: do not count on it to save. Save before menu return through the existing vanilla save callback; rely on sidecar load/new-game reset for slot isolation.

Dependency ordering should be explicit: research and department providers must be registered before the model manager initializes or starts project validation. The manager should tolerate a missing provider by disabling model creation/training with a clear error, not by treating prerequisites as satisfied.

## 7. Event definitions

Use immutable payloads and publish only after state transitions have committed. Include stable IDs, not references to mutable domain objects.

Suggested initial events:

- `AIModelCreatedEvent(modelId, modelTypeId, createdAt)`
- `AIModelTrainingProjectStartedEvent(projectId, modelId, departmentId, sourceVersion)`
- `AIModelTrainingProgressChangedEvent(projectId, previousWork, currentWork, requiredWork)`
- `AIModelTrainingProjectStatusChangedEvent(projectId, previousStatus, currentStatus, reasonCode)`
- `AIModelEvaluationCompletedEvent(projectId, modelId, evaluationSchemaVersion, resultId)`
- `AIModelVersionReleasedEvent(modelId, version, resultId, releasedAt)`
- `AIModelComputeAllocationChangedEvent(projectId, previousAllocation, currentAllocation)`

Do not publish an event for every employee work frame; use accepted contribution/progress aggregation and existing logging patterns. Subscribers should be observational/UI integrations; critical resource transactions and state mutation belong in the domain manager, not a listener whose exception is isolated by EventBus.

## 8. Risks and unresolved decisions

### Must verify before implementation

1. **Company identity and ownership:** exact runtime API for the human player's developer/company ID; validity through new game, save load, and ownership changes.
2. **Employee data by specialization:** actual generated skill fields and profession-primary-skill mappings for all existing professions; whether any existing game API can safely represent graphics/programming/audio/animation/AI work.
3. **Training work execution:** safe extension point in the current `UpdateWork`/department path without stacking competing transpilers, altering normal Research Rooms, or bypassing workstation/availability/pause checks.
4. **Game thread:** confirm contribution acceptance, event callbacks, employee skill/attribute side effects, and resource transactions run on the Unity/game thread.
5. **Compute/resource semantics:** decide whether compute is capacity, a consumable, or both; define reservation/release and save/load reconciliation.
6. **Cash integration:** validate player-money reads and `Pay` behavior and failure conditions. Existing stock-market abstraction does not report debit success.
7. **Time cadence:** confirm one `OnDayPassed` means one complete game week for all supported game modes and speed settings; source docs describe it as such, but no runtime verification was performed for this audit.
8. **Evaluation balance:** define metric scales, work thresholds, caps, and improvement/diminishing-return behavior with deterministic balance tests.
9. **Concurrency policy:** decide player-facing controls for compute allocation, pausing, cancellation, and simultaneous projects.
10. **Save migration policy:** validate future type-ID evolution and how unknown model types/projects are quarantined while retaining valid released history.

### Known implementation constraints

- The existing employee work path is research-specific and coupled to research selection/contribution types; it is not a ready-made generic training framework.
- EventBus delivery is synchronous and subscriber exceptions do not propagate to the publisher. Therefore do not rely on subscribers to approve or reject costs or training state changes.
- `AIResearchManager` provides node state and unlock effects, but no narrow completion-query interface currently exists for model definitions.
- Existing department selection represents a research node, not a generic AI project or training mode.
- No AI model classes, compute-capacity manager, evaluation framework, or model-specific UI were found in source search.
- There is no evidence in this audit of in-game validation for the proposed model APIs or mechanics.

## 9. Ordered implementation roadmap (Phase 6B–6F)

### Phase 6B — Domain contracts and prerequisite boundary

**Scope:** define stable model type IDs, validated immutable definitions, project/model/version/evaluation value objects, status enums, result types, and `IAIResearchPrerequisiteProvider` adapter. No employee scheduling or UI.

**Dependencies:** this audit; resolved model specialization IDs and prerequisite mapping.

**Acceptance criteria:**

- Catalog validation rejects unknown/duplicate IDs, invalid metric/resource requirements, duplicate prerequisites, and dependency cycles if model-to-model prerequisites are later allowed.
- Models remain distinct from research nodes; completed research never creates a model.
- Prerequisite adapter reports completed node IDs only and fails closed when unavailable.
- Deterministic unit tests cover valid/invalid catalog data and all model creation prerequisites.

### Phase 6C — Company-owned model registry, lifecycle, and sidecar persistence

**Scope:** implement `AIModelManager` with create-draft, list/get, cancel/delete policy if approved, version-history queries, lifecycle reset/load/save, and `"AIModels"` payload version 1. No training work generation yet.

**Dependencies:** 6B; verified player-company identity policy.

**Acceptance criteria:**

- Models are scoped to the current campaign/player company and cannot be created for NPCs.
- New game clears all model state; save/load and slot switching do not leak state.
- Older sidecars without `"AIModels"` load as empty; invalid records are explicitly logged/quarantined.
- Model IDs and versions remain stable through serialization; root sidecar schema remains unchanged.

### Phase 6D — Training projects, resource service, and time progression

**Scope:** create initial/improvement training projects; implement resource reservation and abstract compute allocation; add idempotent weekly updates; add immutable accepted training contributions through a distinct model pipeline; wire existing department assignment/workstation conditions through a narrowly scoped, shared scheduling seam.

**Dependencies:** 6B and 6C; verified company finance/cost policy, skills, and scheduler insertion point.

**Acceptance criteria:**

- Projects start only when prerequisites, valid department assignment, and resource/capacity checks pass.
- Multiple employees can contribute to one project; multiple projects cannot exceed compute capacity or double-assign a department.
- Duplicate/stale/invalid contributions do not change progress, employee state, or resources.
- Training progress accrues only from accepted contributions; weekly upkeep is idempotent across duplicate callbacks and save/load.
- Vanilla Research Rooms retain their original path; AI research remains separate; AI failures never route into vanilla task progress.
- Tests cover pause, unavailable employees, workstation allocation, invalid department identity, reassignment, insufficient resources, and processor absence.

### Phase 6E — Evaluation and immutable version release

**Scope:** deterministic, schema-versioned evaluation; release initial version and subsequent improvement versions; preserve history and source-version provenance.

**Dependencies:** 6B–6D; approved metrics and balance formulas.

**Acceptance criteria:**

- Training completion alone does not release a model.
- Evaluation is deterministic for the same project snapshot and evaluator version.
- Version numbers are strictly increasing; prior released snapshots never mutate.
- Further-training projects record their source version; failed evaluation/release leaves the previous current version unchanged.
- Tests cover initial release, repeated improvement, history persistence, invalid metrics, and migration from earlier payload versions.

### Phase 6F — Player-facing controls, diagnostics, and balance

**Scope:** add minimal UI for model creation, training assignment/progress, compute allocation, evaluation, and version history; add focused logs/diagnostics and tune balance.

**Dependencies:** 6C–6E and confirmed UI integration points.

**Acceptance criteria:**

- UI only exposes operations allowed by domain validation and clearly distinguishes locked prerequisites, training, evaluated, and released states.
- UI does not create/release models directly or bypass the manager.
- No new physical room types, professions, or vanilla save serialization are introduced.
- Tests verify UI/service state mapping; manual in-game validation confirms selection, assignment, pause, save/load, progress, evaluation, and version display.

### Dependency summary

`6B → 6C → 6D → 6E → 6F`, with 6D also depending on verified runtime scheduling and finance behavior, and 6E on approved evaluation calibration. Keep each phase reviewable and do not bundle domain, scheduler, persistence, evaluator, and UI changes into one step.

## 10. Test and verification strategy

### Unit and service tests

- Catalog validation, stable IDs, and prerequisite gating with fake read-only providers.
- Aggregate state transitions and atomic failures: resource refusal, invalid project/department, invalid contribution, stale identity, and duplicate sequence.
- Work accumulation from multiple employees and multiple departments into the same project; deterministic capacity contention.
- Weekly tick idempotency, elapsed time, pause/resume, and save/load around a tick boundary.
- New-game reset, sidecar slot isolation, missing payload, malformed payload, duplicate IDs, unknown type IDs, and version migration.
- Evaluator determinism, metric bounds, source-version provenance, append-only version history, and release failure behavior.
- Property/boundary tests for decimal precision, work caps, capacity, finite numeric values, and monotonic version numbers.

### Scheduler and game-assembly tests

- Decode the supported game `characterScript.UpdateWork` IL and assert the exact insertion/branch targets, empty stack, and retained workstation/availability/pause/wait gates before adding training routing.
- Structural tests should fail closed if the supported assembly shape changes.
- Test isolated training work dispatch with an actual-shaped assignment/processor abstraction; distinguish pure service tests from actual game scheduling tests.
- Verify normal Research Room behavior remains unchanged and that AI model work never alters vanilla research task state.
- Verify that one department cannot simultaneously contribute to AI research and model training.

### Runtime acceptance (not performed in this audit)

After implementation and automated tests, manually verify on an isolated installation: create and reload models, satisfy/deny research prerequisites, assign workers with multiple professions, confirm real assigned workstations and weekly progress, pause/unassign/change department mode, exceed compute capacity, evaluate and release versions, improve a released version, return to menu, load another save slot, start a new game, and confirm ordinary vanilla Research Rooms behave exactly as before. Inspect logs for accepted/rejected contribution and version transitions. Do not claim runtime success until those checks are actually performed.

## Summary

Phase 5 already provides useful foundations—validated persistent AI department identity, week-based progression, event delivery, sidecar persistence, and a hardened direct contribution pipeline—but those facilities are specifically research-oriented. Phase 6 should add a separate `AIModels` domain and payload, query research through a narrow read-only prerequisite boundary, represent training as explicit projects with a distinct contribution processor, use abstract compute capacity and verified resource transactions, and append immutable evaluated model versions. The existing department/workstation and lifecycle hooks are candidates for reuse, not proof that model training can be safely routed without additional scheduler and runtime verification.
