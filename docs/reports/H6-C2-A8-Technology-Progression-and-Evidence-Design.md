# H6-C2-A8 — AI Technology Progression & Evidence Design

## Verdict

**NOT READY**

The domain contracts support a safe design for accumulating task-bound evidence, advancing one technology milestone at a time, and preserving old-version snapshots. They do not yet provide the required production technology catalog/policy registry, a production technology intake path, a shared weekly transaction, durable v8 accounting facts, or versioned capability snapshots on released models. The proposed capabilities also require new AI Studio behavior whose game-facing integration points have not been verified.

The proposal below is concrete enough to guide implementation after those prerequisites are approved. It does not activate or register anything. This was a read-only design task: no source, tests, schemas, persistence, runtime composition, or gameplay behavior changed; no game launch or tests/builds were performed.

## 1. Existing implementation findings

### Employee work and model-training contributions

- The AI research Harmony work path invokes model-training intake, then separately publishes vanilla-equivalent AI Research work through `AIResearchWorkService`. The AI Research node contribution is not an AI Model technology contribution.
- `AIModelTrainingContributionProcessor` routes only to an active model-training task. It snapshots specialization-weighted employee skills, calculates a positive `ContributionValue`, and creates paired typed task-bound training and Phase 6 compatibility records with the same contribution/source identities.
- The production route rejects technology tasks as not consumable by the training-only processor. There is no production technology work-intake caller.
- A new `AIModelTechnologyTaskContribution` domain contract exists. It carries campaign/company, department/room, employee, date, contribution value, skill snapshot, processor version, stable technology task ID/revision, and typed destination. This proves the DTO shape is available, not that runtime technology intake exists.

### Phase 6 consumption and existing evidence contracts

- The existing weekly Phase 6 path consumes accepted training contributions against model training requirements. It explicitly treats one contribution point as one work unit and records actual cumulative consumption in the authoritative contribution-consumption ledger. Accepted value may be only partly consumed.
- `AIModelTechnologyEvidence` wraps a Phase 6 training contribution plus a supplied consumed-work amount. Its factory only checks that the amount is positive and no greater than the accepted contribution value; it does not prove that the manager's actual ledger contains that amount.
- `AIModelProjectTechnologyState.TryAllocateEvidence` caps allocations against that evidence snapshot in its project state. The evidence allocation state is not a manager-wide exclusive reservation across forked states.
- The H6-A evidence/allocation audit explicitly concludes that Phase 6-consumed receipts are provenance, not work available to technology; treating them as technology work would double-count the same unit. A separate immutable allocation ledger and joint manager transaction are still needed.
- `AIModelTechnologyTaskEvidence` can wrap a typed technology contribution and a committed amount, but this is a contract, not an authoritative manager receipt or active production path.

### Technology state, task lifecycle, and persistence

- `AIModelTechnologyProgressionRecord` already records operation ID, objective/project/model/owner/specialization/source identities, before/after state, allocation/contribution IDs, policy ID/version, and operation date. It is a useful shape for auditability and idempotent application.
- Technology tasks identify a stable objective target. Task assignments retain current lifecycle state, reason, department binding, and revision; typed contributions retain their original acceptance revision.
- H6-C2-A7's accepted work conservation rule is:

  `AcceptedWork = Phase6Consumed + TechnologyCommitted + ExplicitTerminalUnapplied + Pending`

  Pending is derived, not stored as an independent counter. Phase 6 consumption remains derived solely from its current ledger.
- AIModels v7 persists typed tasks/contributions and technology project/evidence/progression state, but it does not persist the task-bound settlement map, durable technology commitments/dispositions, weekly fingerprints, or a catalog compatibility fingerprint. It does not contain released-version technology snapshots.
- The current production Plugin composition has no technology catalog definitions/provider or technology progression policy registry. Nonempty technology state must continue to fail closed without a compatible catalog.

### Model and AI Studio capabilities

- The current `AIModelVersion` contains lineage, release/evaluation data, and an exact version identity, but no immutable technology snapshot.
- AI Studio's initial mapping supports Graphics, Programming/Technical, and Audio workflows. The workflow catalog validates assignment eligibility; no technology-specific output or capability effect is implemented there.
- No source evidence establishes generation, static analysis, audio rendering, or other technology-specific AI Studio APIs. The capability ideas in this report are intended product behaviors, not verified existing runtime functionality.

### Source references

- [`AIModelTrainingContributionProcessor`](../../Systems/AIModels/AIModelTrainingContributionProcessor.cs)
- [`AIModelTrainingWorkRouter`](../../Systems/AIModels/AIModelTrainingWorkRouter.cs)
- [`AIModelManager.ProcessTrainingWeek`](../../Systems/AIModels/AIModelManager.cs)
- [`AIModelTechnologyEvidence`](../../Systems/AIModels/AIModelTechnologyEvidence.cs)
- [`AIModelTechnologyTaskEvidence`](../../Systems/AIModels/AIModelTechnologyTaskEvidence.cs)
- [`AIModelProjectTechnologyState.TryAllocateEvidence`](../../Systems/AIModels/AIModelProjectTechnologyState.cs)
- [`AIModelTechnologyProgressionRecord`](../../Systems/AIModels/AIModelTechnologyProgressionRecord.cs)
- [`AIModelTaskContribution`](../../Systems/AIModels/AIModelTaskContribution.cs)
- [`AIModelTaskAssignment`](../../Systems/AIModels/AIModelTaskAssignment.cs)
- [`AIModelVersion`](../../Systems/AIModels/AIModelVersion.cs)
- [`AIStudioWorkflowSupportCatalog`](../../Systems/AIModels/AIStudioWorkCategory.cs)
- [H6-C2-A7 accounting/catalog readiness](./H6-C2-A7-Work-Accounting-Contract-and-Catalog-Readiness.md)
- [H6-A authoritative evidence/allocation audit](../../PHASE-7D-H6-A-Authoritative-Evidence-Automatic-Allocation.md)
- [H6-C2-A6 joint progression audit](./H6-C2-A6-Joint-Weekly-Progression-Audit.md)

## 2. Proposed evidence model

### Preferred source: task-bound technology work

The safest default is a **separate task-bound technology contribution stream**, not reuse of Phase 6-consumed work:

1. A validated physical Research Department employee work event is routed to exactly one currently active AI Model task for that room.
2. If the task is a technology task, create one `AIModelTechnologyTaskContribution` for the exact model, specialization, project, objective/technology, campaign/company, task ID, and acceptance revision. Use the existing stable source-event/contribution identities and skill snapshot conventions.
3. This technology contribution is not mirrored into the Phase 6 `AIModelTrainingContribution` list. Its Phase6Consumed amount is zero. Its value enters the technology task's pending balance and may be committed only by a successful durable technology progression operation.
4. If the active task is a training task, preserve the current paired training/Phase 6 path unchanged. Do not have the same model-work unit also become technology evidence.
5. If there is no eligible task, the source activity may become room-owned unassigned work only after a separate destination-independent work-value contract exists. It has no TaskId, cannot be consumed, stays in its originating room, and can become task-eligible only by explicit same-room assignment (per H6-C2-A7). Until that value contract exists, do not fabricate an unassigned contribution using a specialization weight chosen from a nonexistent task.

The existing AI Research node work contribution remains a separate system record. Its amount or progress must not be copied as AI Model technology evidence.

### Identity and scope

An evidence-bearing task contribution should be valid only if all of these agree at acceptance and weekly evaluation:

- contribution ID and source event ID are unique;
- campaign and company equal the active context;
- room/department is the physical AI Research room and equals the current task's department;
- model ownership and specialization match the task identity;
- technology project and objective belong to that model/project and are not stale;
- task ID is the stable technology objective identity;
- task revision at acceptance is preserved exactly, even if the task later pauses/resumes;
- destination technology ID equals the objective's registered technology ID;
- skill snapshot and processor version are valid and immutable.

The weekly candidate should revalidate stable target identity and current lifecycle eligibility, not require the accepted revision to equal the task's current revision. An old accepted revision is provenance, not evidence that the work belongs to a newer/different task.

### Accumulation

For a technology-task contribution `C`, define:

- `AcceptedWork(C) = ContributionValue`.
- `Phase6Consumed(C) = 0` (technology task work is not entered in the training ledger).
- `TechnologyCommitted(C) = sum of successful durable evidence-commit allocations`.
- `ExplicitTerminalUnapplied(C) = sum of durable terminal dispositions`.
- `Pending(C) = AcceptedWork(C) - TechnologyCommitted(C) - ExplicitTerminalUnapplied(C)`.

The evidence available to an objective is derived from its task-bound eligible contributions' pending amounts, ordered deterministically by date, source event ID, and contribution ID. No separate mutable “evidence pool” counter is required. A staged allocation records which contributions supply a successful milestone and the exact amount committed from each.

Unassigned room work is a separate record type and is excluded until explicitly assigned. Legacy-unbound Phase 6 contributions are also excluded; never create a TaskId or technology evidence from them.

## 3. Progression and level requirements

### Milestone-based, not continuous

Use **milestone-based progression**: each operation advances exactly one explicit target level (or performs one binary acquisition). Evidence quantities accumulate as pending work; model technology state changes only when all requirements pass and the required evidence threshold is reached.

No evidence-to-level conversion is inferred from contribution value, employee skill, training weeks, training project work, contribution count, model version number, or current evaluation score. Each technology/level needs an approved threshold expressed in the same documented work unit as its accepted task contributions.

The minimum conceptual configuration per technology is:

| Field | Requirement |
|---|---|
| Stable technology ID | Globally unique, immutable across saves. |
| Applicable specialization | Exactly one of the supported initial IDs: graphics, programming, or audio. |
| Progression type / maximum | Binary max 1, or progressive with explicitly approved maximum. |
| Per-target-level evidence threshold | Positive value and versioned policy/config identity. Must not be guessed from current training requirements. |
| Required research nodes | Only known `AIResearchCatalog` IDs; gates acquisition, does not itself grant the capability. |
| Technology dependencies | Typed dependency IDs and minimum levels, with same-specialization applicability unless an explicit shared-tech design is later approved. |
| Capability effect contract | Observable, versioned behavior at every acquired level; no generic strength bonus. |
| Policy ID/version | Exact registered policy used by the progression record. |

For progressive state, level `n` can advance only from the exact current level `n-1` to `n`; there is no skipping. The binary state changes once from not acquired to acquired. The policy checks the current state, target, prerequisite closure, specialization, evidence, and bounds before staging the new state.

### Insufficient evidence

When an objective has insufficient evidence in a weekly candidate:

- return an explicit `InsufficientEvidence`/not-committed result;
- do not create a progression record;
- do not change the technology state;
- do not commit evidence allocations or reduce pending amounts;
- preserve all contribution work as pending for a later eligible week;
- do not mark the task completed solely because a weekly attempt lacked evidence.

Evidence availability may increase later when new eligible contributions arrive. It does not increase merely because more weeks passed.

### Suggested policy identities

These are proposals, not registered policies:

- `ai-technology-policy.binary-milestone-evidence`, version 1.
- `ai-technology-policy.progressive-milestone-evidence`, version 1.

Each successful policy result should return the exact `ResultingState` and exact contribution allocation list used. Insufficient-evidence results return no candidate state or allocations. Policy configuration must provide the threshold and evidence rule immutably; the current objective/policy API does not currently carry such threshold configuration, so its representation is a prerequisite to implementation.

## 4. Capability semantics for the initial specializations

The following are proposed, observable capability contracts—not existing game APIs or approved effects. They grant a model capability and do not add a generic model-strength multiplier. Every level changes a concrete model output contract. All listed outputs require future AI Studio/generation integration before they can have gameplay effects.

### Graphics — `ai-model.graphics`

**Progressive technology proposal:** `ai-technology.graphics.texture-synthesis`, max level 3.

| Level | Capability added | Observable validation target |
|---|---|---|
| 1 | Produce one texture candidate for a selected Graphics task from its supplied visual brief. | AI Studio result exposes a generated texture candidate associated with the selected project/task. |
| 2 | Produce a coordinated set of texture variants sharing a specified material/palette constraint. | Result exposes the requested variant count and shared constraint metadata; no quality percentage is implied. |
| 3 | Produce a coordinated texture set with declared cross-asset consistency constraints (such as palette/material family) and per-asset provenance. | Result validates every asset's declared family/provenance and supports explicit review/acceptance. |

**Binary follow-on proposal:** `ai-technology.graphics.material-consistency`, requiring texture synthesis level 1 and existing research `ai.learning.deep-learning`. Capability: an explicit material-consistency validation report for a candidate set. It reports pass/fail and mismatches; it does not claim an engine rendering or performance improvement.

### Programming — `ai-model.programming`

**Progressive technology proposal:** `ai-technology.programming.code-synthesis`, max level 3.

| Level | Capability added | Observable validation target |
|---|---|---|
| 1 | Produce a code skeleton from a bounded programming task specification. | AI Studio result contains a structured skeleton linked to the task; it is not automatically executed or accepted. |
| 2 | Produce a multi-file implementation candidate with explicit file/dependency references. | Candidate has a complete manifest and passes structural validation; no compilation success is assumed. |
| 3 | Produce an implementation candidate plus an explicit change/test-impact map. | Output identifies changed units and proposed verification coverage; tests are not claimed to have run. |

**Binary follow-on proposal:** `ai-technology.programming.static-analysis`, requiring code synthesis level 2 and existing research `ai.learning.neural-networks`. Capability: produce a static-analysis findings report over a supplied code candidate, with stable finding IDs and locations. A real analyzer/input interface and correctness validation must be designed; no repository API is assumed.

### Audio — `ai-model.audio`

**Progressive technology proposal:** `ai-technology.audio.sound-synthesis`, max level 3.

| Level | Capability added | Observable validation target |
|---|---|---|
| 1 | Produce one audio-cue candidate for a bounded Audio task brief. | AI Studio result is a candidate asset with task/source metadata; no existing audio renderer API is assumed. |
| 2 | Produce controlled variations of one cue under explicit duration/loop constraints. | Result records each variation and declared constraints; no quality score or numeric bonus is inferred. |
| 3 | Produce a coordinated cue set with consistent declared style/transition metadata. | Result identifies cue membership and transition metadata for review; no automatic insertion into the game is implied. |

**Binary follow-on proposal:** `ai-technology.audio.mix-analysis`, requiring sound synthesis level 1 and existing research `ai.foundation.data-analysis`. Capability: return a structured mix-analysis report against a supplied audio candidate with explicit observations and confidence fields. The audio input/analysis interface and calibrated meaning of confidence remain future design work.

### AI Studio integration condition

The current AI Studio runtime supports Graphics, Technical, and Audio assignment categories, but the inspected code establishes assignment eligibility only—not these generation/analyzer actions or their result formats. Each capability needs:

- a defined task input/output schema and version;
- an implementation that can be invoked only for the exact assigned model version;
- stable result/provenance identity and validation;
- user-facing review/acceptance semantics;
- tests for supported/unsupported model capability and old-version behavior.

No physical AI hardware, new professions, furniture, or changes to AI Studio category mappings are proposed.

## 5. Weekly processing and contribution accounting rules

### Work ownership and no double spending

Each room's work stays room-owned. There is no global pool and no automatic room transfer. One model-work contribution is routed to one destination task at intake:

- Training task → existing Phase 6 paired contribution path, with actual training consumption recorded only by the Phase 6 ledger.
- Technology task → separate task-bound technology contribution, with no Phase 6 compatibility contribution.
- No eligible task → no task-bound contribution; if/when supported, retain as unassigned room-owned work and do not consume.

Do not first record a unit as Phase 6 training consumption and later offer that same consumed unit as technology evidence. Do not treat a Phase 6 evidence receipt as available work. This keeps Phase 6 behavior unchanged and avoids a training/technology double-spend.

The code currently executes model-training intake and separate AI Research node work in the same employee work callback. This design does not reinterpret or change that established AI Research behavior; AI Research progress itself is never an AI Model technology evidence source.

### Weekly candidate

When joint processing is eventually implemented, the weekly candidate should:

1. Capture campaign/company/week, manager generation, eligible active task identities/revisions, objective state, registered catalog/policy versions, and all eligible task contribution pending amounts.
2. Select evidence only for the exact task/objective/model/specialization/source-version. Preserve task acceptance revision; permit pending work after same-task pause/resume only when the task is currently eligible again.
3. Order evidence deterministically (date, source event ID ordinal, contribution ID) and compute a milestone candidate without mutating live state.
4. On insufficient evidence, leave state and all pending amounts unchanged.
5. On successful milestone, commit exactly the threshold amount (or an explicitly justified exact allocation) from the selected contribution pending amounts; store allocation IDs and the policy result in the same candidate as the technology state and progression record.
6. Publish technology state, committed-work facts, settlement projection, and joint weekly replay identity at one manager transaction boundary. If any validation, arithmetic, dependency, or policy step fails, publish none of them.
7. Leave over-threshold remainder pending while the same objective/task remains eligible. If task completion closes that destination, classify remaining amount explicitly terminal-unapplied; never redirect it.

Training still derives `Phase6Consumed` from its existing cumulative ledger. A future unified work-budget transaction must make sure a training contribution's Phase 6-consumed and technology-committed portions are disjoint, but the preferred design above does not use a training contribution as technology evidence at all.

### Task lifecycle

- **Pause/resume:** TaskId remains stable; original accepted revision stays provenance. New intake requires currently active eligibility. Pending evidence is retained during pause and can be considered after valid same-task resume.
- **Replacement:** Task A contributions remain on A. Replacing A with B pauses/replaces A but does not transfer its evidence. New work binds to B only after B is validated active in the same room.
- **Cancellation/permanent invalidation:** no refund or transfer. Derived pending amount is made terminal-unapplied by an explicit durable disposition with reason, operation ID, and lifecycle revision.
- **Completion:** commit only the evidence needed for the completed milestone; any leftover pending amount becomes explicitly terminal-unapplied when the task closes. No automatic redirection.
- **Temporary unavailability / insufficient evidence:** neither is terminal. Keep pending.

These follow H6-C2-A7. Existing task lifecycle records contain current state/reason/revision but not transition history or durable terminal settlement facts.

## 6. Persistence and replay requirements

### Required v8 durable facts

The planned v8 direction must include, at minimum:

- Task-bound technology contributions already represented by typed provenance, plus their immutable accepted value and destination.
- Technology evidence allocation/commit facts: stable allocation ID, operation ID, contribution ID, task ID, objective/technology ID, amount, operation date/week, and policy ID/version.
- Terminal-unapplied dispositions: stable disposition/operation ID, contribution/task identity, amount, reason, and lifecycle revision.
- Per-contribution unresolved accounting-baseline status for historical records whose prior dispositions cannot be proven from v7.
- Joint-week operation identity/fingerprint and the exact input revision/catalog/policy identity needed to reject changed-input replay.
- Technology catalog compatibility version/fingerprint.
- Immutable technology snapshot on each released model version: snapshot schema/catalog identity and deterministic technology ID→level state. Previous snapshots are never modified.
- Room-owned unassigned-work records and explicit same-room assignment operations per H6-C2-A7, if that source is approved and its value-production algorithm is defined.

Do not persist a second training-consumed counter or an independent mutable pending total. Derive:

`Pending = AcceptedWork - authoritative Phase6Consumed - durable TechnologyCommitted - durable ExplicitTerminalUnapplied`

### Migration and legacy handling

- v7→v8 must preserve every model, project, training record, consumption entry, typed task/contribution, technology project, AI Studio state, and exact version ID.
- Legacy-unbound Phase 6 contributions remain explicitly unbound and outside technology-task accounting. Never infer task IDs or technology eligibility.
- V7 has no durable task-bound settlement baseline. Mark any contribution with unprovable historical disposition as accounting-unresolved and exclude it from joint processing until a separately approved reconciliation rule resolves it. Do not silently classify unknown amounts as pending or terminal.
- Existing v7 technology evidence/progression must not be reverse-engineered into task-bound technology commits unless a fully validated exact source relationship proves the fact. Existing evidence may refer to already Phase 6-consumed work.
- For a v8-released model version, snapshot state at release. Any legacy released version without a verified snapshot needs an explicit legacy-unavailable state; never derive old capabilities from current state or version number.

### Stable operation identity and replay

Define a canonical operation tuple containing:

`campaign + company + canonical week + task ID + objective ID + technology ID + expected prior state + target state + policy ID/version + ordered (contribution ID, committed amount) allocations + captured input/catalog revisions`

Derive a deterministic `OperationId` from a versioned canonical serialization of this tuple and persist a separate canonical fingerprint. Same ID/fingerprint is an idempotent success/no-op. Same ID with different fingerprint is a hard conflict. Allocation IDs should likewise be deterministic from operation ID plus contribution ID/ordinal or another versioned stable key.

The transaction marker and all state/evidence/disposition changes must publish and persist as one AIModels state. A callback-local dedupe or a policy result alone is insufficient for crash/reload idempotency. Exact rules for work arriving around the weekly snapshot cut-off remain unresolved because the current runtime does not define a durable intake/weekly boundary.

## 7. Edge cases and failure scenarios

| Scenario | Required behavior |
|---|---|
| Technology task paused when weekly candidate starts | Do not process it; preserve its pending evidence. |
| Same task resumes with a newer revision | Old evidence keeps original revision and remains bound to same TaskId/target; process only if the task is now eligible and target is unchanged. |
| Room switches from task A to B | No A evidence is eligible for B. A's pending amount follows A's lifecycle. |
| No task in room | Do not consume. Retain only through a defined room-owned record; no fabricated task ID or global pool. |
| Evidence less than next milestone requirement | Return insufficient evidence; no allocation commit, state change, pending reduction, or terminal disposition. |
| Evidence exceeds milestone threshold | Commit only the chosen exact amount; remainder stays pending until task closes, then is explicitly terminal. |
| Two objectives offer the same contribution | The manager transaction must enforce aggregate allocations across objectives; no forked project candidate can double-spend it. Under the preferred task-specific contribution model, one contribution has one exact destination. |
| Phase 6 training contribution appears in evidence input | Reject as technology-available work. Its consumed amount remains Phase 6 training consumption; never double count. |
| Legacy-unbound Phase 6 contribution appears | Keep it unbound and Phase 6-only; exclude it from technology and task settlement. |
| Unknown technology, incompatible specialization, unsatisfied research prerequisite/dependency | Fail closed before publication; preserve active state and report the exact missing identity. |
| Policy ID/version missing or returns invalid output | Fail the whole candidate; no progress/evidence commit. |
| Duplicate weekly callback after reload | Identical persisted operation is no-op; changed input under same operation identity is rejected. |
| Failure after policy evaluation but before publication | No technology state, evidence allocations, settlement, terminal disposition, or week marker is published. |
| Task cancelled or target permanently invalidated | Explicitly terminalize only the derived pending amount with reason; no refund/reassignment. |
| Task completes after a milestone with extra evidence | Close the task and mark remaining amount terminal-unapplied; do not redirect to another objective. |
| Catalog fingerprint differs after update | Reject nonempty technology restore or mark incompatible state unavailable under an explicit compatibility migration; never reinterpret old levels silently. |
| Released version V1, then project V2 gains capabilities | V1 snapshot and V1-pinned AI Studio assignment remain unchanged. V2 captures its own state only at release. |

## 8. Unresolved decisions and dependencies

1. **Production definitions and catalog:** no authoritative production technology definitions or complete catalog exists. Do not register proposals until product approval and catalog version/fingerprint/freeze semantics exist.
2. **Progression policy registry:** no production policies are registered. `binary-milestone-evidence` and `progressive-milestone-evidence` v1 are proposed identities only.
3. **Evidence thresholds:** exact evidence units per binary acquisition and each progressive level are not calibrated and cannot be inferred from training requirements, work weeks, skill values, or evaluation scores.
4. **Threshold/configuration contract:** current objectives persist policy ID/version and target level but no general immutable per-level evidence threshold configuration. Decide how configuration is identified, persisted, and compatibility-checked.
5. **Evidence activity semantics:** confirm that technology-task employee work is an acceptable new contribution source and whether its value is computed from the existing specialization skill weights. Unassigned room-owned work still needs a task-independent value algorithm.
6. **AI Studio output integrations:** actual generation/static-analysis/audio-analysis interfaces and artifact formats are absent or unverified. These capabilities cannot have gameplay effects until implemented and tested.
7. **Accounting schema v8:** durable commits, terminal dispositions, replay facts, unresolved v7 baselines, room-owned work/assignments, catalog compatibility, and released-version snapshots require a designed v8 persistence contract.
8. **Joint weekly transaction:** training, technology, allocation, settlement, and processed-week identity are not published as one candidate today. Do not add a separate technology weekly processor that races Phase 6.
9. **Legacy released model snapshots:** existing versions have no technology snapshots. Define an explicit unavailable legacy state and improvement-project behavior; never invent prior capabilities.
10. **Weekly cut-off:** exact ordering/eligibility for employee work accepted concurrently with or after the weekly candidate snapshot is not durably specified.

## 9. Recommended smallest next implementation task

Before implementation, request approval of the remaining product contracts:

1. Confirm the six capability concepts and exact observable outputs, or revise them against verifiable game-side integrations.
2. Decide whether model-task work weighted by the existing specialization weights is the approved technology evidence source, and define the unassigned-room value algorithm separately.
3. Set per-level evidence thresholds and policy configuration/versioning.
4. Approve schema v8 minimum durable facts, including released-version snapshots and treatment of v7 unresolved accounting.

After those decisions, the smallest safe code task is **catalog/policy contract and integration tests only**, with no weekly activation: create the authoritative three-specialization definitions and policies, freeze/version the catalog before restore, validate prerequisites/dependencies, and prove strict failure for missing IDs/policy versions. The next subsequent task can implement v8 migration; joint intake and weekly progression remain later.

## Scope confirmation

This report is design-only. It does not alter weekly processing, Phase 6 consumption, employee work intake, technology evidence allocation, technology objectives, released versions, AI Studio workflow mappings, catalog registration, persistence, or gameplay behavior.
