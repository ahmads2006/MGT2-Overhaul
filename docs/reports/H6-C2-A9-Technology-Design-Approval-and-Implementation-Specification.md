# H6-C2-A9 — AI Technology Design Approval & Implementation Specification

## Executive summary

This specification consolidates the approved scope and proposes a safe route to the initial AI Technology system. The first release is limited to Graphics, Programming, and Audio. Technologies must grant identifiable capabilities, levels must have defined effects, strength must not increase merely from technology count, and every released version must retain its own immutable technology snapshot.

The six technology IDs proposed by H6-C2-A8 are retained as design candidates. However, the current AI Studio architecture is an assignment/eligibility layer: it resolves a vanilla project, validates company ownership, specialization workflow support, model ownership, exact released version, and passing evaluation. It has no verified generation, static-analysis, audio-analysis, artifact-storage, or capability-execution API. Thus none of the six proposed outputs can be claimed as currently supported gameplay behavior.

The recommended evidence source is a separate task-bound technology contribution stream computed using the existing specialization-weighted skill snapshot formula, but not inserted into the Phase 6 training compatibility stream. This is conditionally appropriate as a skill-scaled evidence unit, not as measured labor time or production output. Evidence thresholds must be calibrated empirically; no defensible numeric thresholds are present in source.

**Final verdict: READY WITH CONDITIONS.** The data and transaction contracts are sufficiently specified to begin narrowly scoped groundwork, but production technology definitions, policy thresholds, capability execution integrations, schema v8, and a manager-owned joint weekly transaction remain prerequisites to activating progression.

This is a read-only design task. No production code, tests, schemas, migrations, runtime composition, AI Studio behavior, or gameplay behavior were changed. No builds/tests or game launch were performed.

## 1. Approved decisions

These are final product decisions, not recommendations:

- The initial supported specialization set is exactly:
  - `ai-model.graphics`
  - `ai-model.programming`
  - `ai-model.audio`
- Animation and Game Intelligence are deferred.
- Each technology must grant a real, identifiable model capability.
- Every level must have a meaningful, explicitly defined effect.
- Technology count or ownership alone must not increase model strength.
- Each released model version must persist an immutable snapshot of its own technology IDs and levels.
- Later progression must never mutate earlier released versions.
- No invented game API, placeholder production definitions, unsupported numerical bonuses, new professions/furniture, or physical compute infrastructure.

## 2. Verified implementation baseline

### Work intake and Phase 6

The `WORK_Forschung` Harmony path invokes model-training intake and separately publishes vanilla-equivalent AI Research work. The training contribution processor routes only to an active model-training task; it captures skill values from the specialization definition, calculates a weighted value, and accepts paired task-bound and Phase 6 compatibility records. The Phase 6 weekly path records actual consumption in its cumulative contribution ledger. Accepted contribution value is not proof of consumed work.

There is no production technology-task intake caller. The training-only router rejects technology tasks. `AIModelTechnologyTaskContribution` exists as a typed contract, but is not active intake.

### Technology and AI Studio

The existing technology definition/catalog contracts support stable IDs, specialization applicability, binary/progressive state, research requirements, technology dependencies, and policy identity/version. The catalog is mutable and has no catalog fingerprint/freeze contract. The policy interface has no standard per-level evidence threshold field.

AI Studio validates project ownership and status, supported specialization/workflow, model ownership, exact version ID, and evaluation eligibility. The current composition maps Graphics, Programming/Technical, and Audio workflows. No inspected production API executes a model capability or creates/validates the proposed generated artifacts.

### Persistence

AIModels v7 persists typed tasks and contributions, technology project/objective/evidence/progression state, the Phase 6 ledger, and embedded AI Studio data. It does not persist task-bound settlement/disposition totals, a canonical technology allocation ledger, durable weekly replay fingerprints, catalog compatibility identity, or immutable technology snapshots on `AIModelVersion`.

The `CampaignIdentityManager` remains the sole owner of the AIModels SaveKey. H6-D2 hardens AIModels/AI Studio capture and restore, but SaveManager may catch a per-SaveKey capture failure and write other keys; this design does not claim global transactional persistence.

### Source references

- [`AIModelTrainingContributionProcessor`](../../Systems/AIModels/AIModelTrainingContributionProcessor.cs)
- [`AIModelTrainingWorkRouter`](../../Systems/AIModels/AIModelTrainingWorkRouter.cs)
- [`AIModelManager.ProcessTrainingWeek`](../../Systems/AIModels/AIModelManager.cs)
- [`AIModelTaskContribution`](../../Systems/AIModels/AIModelTaskContribution.cs)
- [`AIModelTechnologyDefinition`](../../Systems/AIModels/AIModelTechnologyDefinition.cs)
- [`AIModelTechnologyProgressionPolicy`](../../Systems/AIModels/AIModelTechnologyProgressionPolicy.cs)
- [`AIModelTechnologyProgressionRecord`](../../Systems/AIModels/AIModelTechnologyProgressionRecord.cs)
- [`AIStudioEligibilityValidator`](../../Systems/AIModels/AIStudioEligibilityValidator.cs)
- [`AIStudioRuntimeComposition`](../../Systems/AIModels/AIStudioRuntimeComposition.cs)
- [`AIStudioWorkflowSupportCatalog`](../../Systems/AIModels/AIStudioWorkCategory.cs)
- [`AIModelVersion`](../../Systems/AIModels/AIModelVersion.cs)
- [H6-C2-A6 audit](./H6-C2-A6-Joint-Weekly-Progression-Audit.md)
- [H6-C2-A7 accounting/catalog contract](./H6-C2-A7-Work-Accounting-Contract-and-Catalog-Readiness.md)
- [Phase 6 technology catalog design](./Phase6-Production-AI-Technology-Catalog-Design.md)
- [H6-C2-A8 progression/evidence design](./H6-C2-A8-Technology-Progression-and-Evidence-Design.md)
- [H6-A evidence/allocation audit](../../PHASE-7D-H6-A-Authoritative-Evidence-Automatic-Allocation.md)

## 3. Final proposed technology catalog

The stable IDs below are design proposals, not registered production definitions. Scope is restricted to the approved three specialization IDs. Research prerequisites and dependency edges use existing typed contracts and IDs. Effect descriptions define future output contracts; they are not claims about existing game behavior.

| Technology ID | Specialization | Type / maximum | Research prerequisite | Technology dependency | Proposed policy |
|---|---|---|---|---|---|
| `ai-technology.graphics.texture-synthesis` | `ai-model.graphics` | Progressive / 3 | `ai.vision.pattern-recognition` | None | `ai-technology-policy.progressive-milestone-evidence` v1 |
| `ai-technology.graphics.material-consistency` | `ai-model.graphics` | Binary / 1 | `ai.learning.deep-learning` | `ai-technology.graphics.texture-synthesis` ≥ 1 | `ai-technology-policy.binary-milestone-evidence` v1 |
| `ai-technology.programming.code-synthesis` | `ai-model.programming` | Progressive / 3 | `ai.language.text-processing` | None | `ai-technology-policy.progressive-milestone-evidence` v1 |
| `ai-technology.programming.static-analysis` | `ai-model.programming` | Binary / 1 | `ai.learning.neural-networks` | `ai-technology.programming.code-synthesis` ≥ 2 | `ai-technology-policy.binary-milestone-evidence` v1 |
| `ai-technology.audio.sound-synthesis` | `ai-model.audio` | Progressive / 3 | `ai.learning.neural-networks` | None | `ai-technology-policy.progressive-milestone-evidence` v1 |
| `ai-technology.audio.mix-analysis` | `ai-model.audio` | Binary / 1 | `ai.foundation.data-analysis` | `ai-technology.audio.sound-synthesis` ≥ 1 | `ai-technology-policy.binary-milestone-evidence` v1 |

These research nodes are prerequisites, not duplicate model technologies. The tree is specialization-local; no cross-specialization dependency is proposed. Progressive `CanBeDevelopedThroughTraining` would be true only if the approved evidence path is technology-task work. Binary definitions would use the canonical maximum level 1 and not be marked developable through repeated training.

## 4. Capability contracts and level definitions

**Recommendation:** retain these as capability contract candidates, but do not register them until the relevant AI Studio execution interface, output schema, and review flow are specified and implemented. An enabled technology without an executable, testable capability would violate the approved product principle.

### Graphics — `ai-model.graphics`

#### `ai-technology.graphics.texture-synthesis` — progressive, levels 1–3

Purpose: equip one released Graphics model version with increasingly structured texture-candidate production for an explicitly selected AI Studio Graphics task.

| Level | Exact proposed capability | Observable proof/output |
|---|---|---|
| 1 | Produce one texture candidate from a bounded visual brief and declared asset target. | A typed candidate artifact with source task/project identity, target asset identity, and model `VersionId`; the user can inspect/reject it. |
| 2 | Produce a requested set of texture variants sharing explicitly provided palette/material constraints. | A variant manifest and one artifact per variant, each sharing the same declared constraint IDs and linking to the selected task/version. |
| 3 | Produce a multi-asset texture set and report consistency against declared palette/material-family constraints. | Asset manifest, per-asset provenance, and a deterministic validation report naming satisfied/violated constraints. |

Prerequisite: existing research `ai.vision.pattern-recognition`; no technology dependency. The output generator, texture format, actual game asset interface, and acceptance/import flow are not present in the inspected code. Do not claim engine rendering or improved Graphics points.

#### `ai-technology.graphics.material-consistency` — binary, level 1

Purpose: add a distinct verification capability for candidate material sets; it does not simply grant another texture output.

Exact capability: compare a submitted candidate set against declared shared palette/material constraints and return a deterministic pass/fail report with offending asset/constraint references.

Observable proof: a versioned validation report bound to the exact project, candidate set, and model `VersionId`; the report can be reproduced for identical inputs.

Prerequisites: `ai.learning.deep-learning` and `texture-synthesis` level 1. A concrete comparison implementation and asset metadata contract are not present. If the future generator cannot emit the required metadata, defer this technology rather than make it a cosmetic unlock.

### Programming — `ai-model.programming`

#### `ai-technology.programming.code-synthesis` — progressive, levels 1–3

Purpose: equip one released Programming model version to produce increasingly complete code-candidate artifacts for a bounded AI Studio Technical task.

| Level | Exact proposed capability | Observable proof/output |
|---|---|---|
| 1 | Produce a structured code skeleton from a bounded task specification and declared language/project constraints. | Candidate manifest with file/path, language, source task, and exact model version; no execution or correctness claim. |
| 2 | Produce a multi-file implementation candidate with explicit intra-candidate dependency references. | Complete manifest whose referenced files/dependencies resolve; no claim that it compiles or passes tests. |
| 3 | Produce an implementation candidate plus a change/test-impact map. | Output lists changed units, links proposed checks to those units, and clearly marks tests as proposed/not executed. |

Prerequisite: existing research `ai.language.text-processing`; no technology dependency. No code-generation service, sandbox, artifact store, or code validation API was found in the current AI Studio runtime. This cannot have a gameplay effect until those boundaries exist.

#### `ai-technology.programming.static-analysis` — binary, level 1

Purpose: provide a static-analysis report over a supplied code candidate; it is separate from generating code.

Exact capability: inspect a declared candidate under a versioned set of supported checks and return stable findings with rule ID, file/location, severity category, and explanation. Findings are advisory and do not claim compilation, test execution, security certification, or defect-free output.

Observable proof: deterministic report tied to exact candidate hash, check-set version, and model `VersionId`.

Prerequisites: existing research `ai.learning.neural-networks` and `code-synthesis` level 2. No static-analysis runner, supported-language set, code input boundary, or correctness criteria are currently verified. **Recommendation: defer this binary technology from initial registration until the analysis backend and trusted report semantics are approved.**

### Audio — `ai-model.audio`

#### `ai-technology.audio.sound-synthesis` — progressive, levels 1–3

Purpose: equip one released Audio model version to produce increasingly structured audio-cue candidate artifacts for a bounded AI Studio Audio task.

| Level | Exact proposed capability | Observable proof/output |
|---|---|---|
| 1 | Produce one audio-cue candidate from a bounded brief and declared duration/format constraints. | Candidate asset plus format/duration metadata, source task identity, and exact model `VersionId`; user review is required. |
| 2 | Produce a requested set of variations that satisfy explicit duration/loop constraints. | Variation manifest with one candidate per requested variation and validation results for declared constraints. |
| 3 | Produce a coordinated cue set with explicit style/transition metadata and a consistency report. | Cue manifest with transition references, per-asset provenance, and deterministic constraint report; no automatic insertion into the game. |

Prerequisite: existing research `ai.learning.neural-networks`; no technology dependency. No audio generation, supported asset format, preview, or game import API was found in the current AI Studio runtime. These are future integration requirements, not verified capabilities.

#### `ai-technology.audio.mix-analysis` — binary, level 1

Purpose: analyze a supplied audio candidate against explicit technical constraints; it does not generate audio.

Exact capability: return a structured report for the supported input format, identifying measured constraint violations (for example duration or declared peak limits) with measurements and analyzer version. Avoid subjective quality/confidence scores until calibrated.

Observable proof: report tied to candidate hash, model `VersionId`, analyzer/check-set version, and reproducible measured fields.

Prerequisites: existing research `ai.foundation.data-analysis` and `sound-synthesis` level 1. No input audio analyzer, measurement definitions, supported formats, or verification API is currently present. This is more amenable to deterministic verification than subjective mixing quality, but it still requires a new audited analyzer integration. If that cannot be provided, defer it.

### AI Studio integration findings

Current AI Studio behavior is assignment and eligibility validation. It does not execute model capabilities. All six proposals therefore require future version-specific execution paths and typed outputs. At minimum these need stable request/result schemas, candidate hashes/IDs, project and assigned `VersionId` binding, deterministic validation, explicit user review, and failure handling. Do not silently substitute the latest model version or use mutable current technology state.

Current workflow mappings already cover Graphics, Technical, and Audio, so no workflow-category expansion is needed for the three approved specializations. This does not imply the above capability engines exist.

## 5. Evidence and contribution accounting rules

### Is specialization-weighted work appropriate?

**Recommendation: conditionally yes, as a skill-scaled evidence unit, not as elapsed work or completed game content.**

The existing processor computes a weighted average over the selected specialization's registered employee skill weights:

`EvidenceValue = sum(skillValue × specializationWeight) / sum(specializationWeight)`

This is a consistent measure with existing model-training intake and preserves the existing skill snapshot convention. However, the source skill values have no universal maximum, and the formula does not encode time, labor volume, asset quality, or a percentage. Do not call this “hours,” “work completed,” or a technology level. No thresholds should be selected from the current training requirement (`RequiredWork`) or evaluation score.

For technology tasks, use the same skill snapshot and weighted-average calculation only if product explicitly accepts the evidence unit's interpretation. Use a distinct processor version (proposed: `ai-model-technology-intake.v1`) and typed task contribution. Acceptance is merely evidence admission; no capability is earned until a successful milestone operation commits evidence.

### Task-bound identity and intake

Each technology contribution must bind to exactly one currently eligible active technology task. At acceptance validate:

- unique nonempty `ContributionId` and `SourceEventId`;
- campaign/company against current identity;
- physical AI Research room and assigned department identity;
- employee eligibility and live room assignment;
- model ownership and exact approved specialization;
- technology project/model/source-version identity;
- objective and technology IDs match the catalog and task destination;
- task ID and current revision at acceptance;
- valid positive weighted evidence value, immutable skill snapshot, and processor version.

Retain the task revision at acceptance as provenance. Same-task pause/resume does not rewrite it; weekly eligibility uses stable TaskId/target identity plus current task state. Replaced task evidence never transfers to the replacement.

Technology contributions are **not** mirrored into `AIModelTrainingContribution` or the Phase 6 compatibility stream. Their Phase6Consumed amount is zero. Model-training intake retains its current paired record behavior unchanged.

### Evidence accumulation and milestone allocation

Accumulate accepted technology task contribution values per exact task/objective. Do not make a mutable aggregate evidence counter. Derive a contribution's available pending amount from immutable accepted value and durable committed/terminal facts. When a milestone succeeds, allocate exact amounts from pending contributions in deterministic order (work date, ordinal SourceEventId, ContributionId), record each allocation, and commit only the milestone's approved threshold. Any excess remains pending for the same task/objective.

An evidence amount is eligible only for the exact campaign/company, room, model, specialization, project, source version, task, objective, and technology recorded at acceptance. Reject mismatches, stale target changes, unsupported technology, unsatisfied research prerequisite/dependency, unavailable policy, malformed snapshots, and any attempt to use Phase 6-consumed receipts.

### Conservation invariant

For every new task-bound contribution C:

`AcceptedWork(C) = Phase6Consumed(C) + TechnologyCommitted(C) + ExplicitTerminalUnapplied(C) + Pending(C)`

- All terms are nonnegative.
- `Phase6Consumed` is derived only from the existing Phase 6 cumulative ledger. For a technology-task contribution it is zero.
- `TechnologyCommitted` is the sum of successful durable technology milestone allocations only.
- `ExplicitTerminalUnapplied` is a durable terminal disposition, not a result of temporary unavailability.
- `Pending = AcceptedWork - Phase6Consumed - TechnologyCommitted - ExplicitTerminalUnapplied`; it is calculated, not separately mutated.
- An allocation must be bounded by derived pending and may be committed only once. A duplicate operation with identical fingerprint is a no-op; an operation ID reused with different input is rejected.

Do not pass already-consumed Phase 6 work into technology. `AIModelTechnologyEvidence` and the existing consumed-work receipt shape cannot establish technology-available work and are not an allowed source under this proposal. Legacy-unbound contributions remain taskless and Phase 6-only.

### Unassigned room-owned work

**Defer.** The existing contribution value is derived from a specialization/task route. With no task, there is no justified specialization weight set, and the source has no task-independent, calibrated value algorithm. Do not store an invented amount or select weights arbitrarily. No unassigned room-work record should be introduced until a separate destination-independent measurement algorithm and v8 record contract are approved. If no eligible task exists, no AI Model work is accepted/consumed under this initial implementation.

## 6. Progression policy configuration and calibration

### Policy identity and immutable configuration

Proposed policy IDs:

- `ai-technology-policy.binary-milestone-evidence`, version 1.
- `ai-technology-policy.progressive-milestone-evidence`, version 1.

Each objective must pin a policy ID/version and immutable policy configuration identity/version or canonical configuration fingerprint. Configuration must specify:

- exact target technology and target level;
- positive evidence threshold in the technology evidence unit;
- accepted contribution types/source processor versions;
- evidence allocation ordering;
- prerequisite and dependency behavior;
- policy result schema/version.

Progression records persist the policy ID/version, configuration fingerprint, target before/after state, and exact contribution allocation IDs and amounts. Policy versions are immutable once registered. A balance change creates a new version; old progression records remain interpreted with the stored old version/configuration. Runtime must fail closed if a required historical policy is not available for a requested replay/restore operation.

The current `AIModelTechnologyProgressionPolicy` contract does not store a threshold/configuration identity. Adding that configuration contract is required before production policies can be implemented.

### Per-technology level requirements

No evidence threshold values are assigned because source contains no calibrated data. The following table specifies the target and gating contract; each numeric threshold is explicitly pending calibration/product approval.

| Technology / target | Evidence threshold | Unit/source | Policy | Research prerequisite | Technology dependency | Success / insufficient |
|---|---|---|---|---|---|---|
| Graphics texture synthesis L1 | TBD by calibration | Skill-scaled evidence units from technology-task contributions | Progressive v1 | `ai.vision.pattern-recognition` | None | Success: state acquired at L1 with exact allocation record. Insufficient: no allocations committed/state change; pending preserved. |
| Graphics texture synthesis L2 | TBD separately | Same | Progressive v1 | Same acquisition prerequisite | Current state L1 | Success: L1→L2. Insufficient: unchanged. |
| Graphics texture synthesis L3 | TBD separately | Same | Progressive v1 | Same | Current state L2 | Success: L2→L3. Insufficient: unchanged. |
| Graphics material consistency L1 | TBD | Same | Binary v1 | `ai.learning.deep-learning` | Texture synthesis ≥ L1 | Success: unacquired→acquired; insufficient: unchanged. |
| Programming code synthesis L1 | TBD | Same | Progressive v1 | `ai.language.text-processing` | None | Success: acquired at L1; insufficient: unchanged. |
| Programming code synthesis L2 | TBD separately | Same | Progressive v1 | Same | Current state L1 | Success: L1→L2. Insufficient: unchanged. |
| Programming code synthesis L3 | TBD separately | Same | Progressive v1 | Same | Current state L2 | Success: L2→L3. Insufficient: unchanged. |
| Programming static analysis L1 | TBD | Same | Binary v1 | `ai.learning.neural-networks` | Code synthesis ≥ L2 | Success: acquired; insufficient: unchanged. |
| Audio sound synthesis L1 | TBD | Same | Progressive v1 | `ai.learning.neural-networks` | None | Success: acquired at L1; insufficient: unchanged. |
| Audio sound synthesis L2 | TBD separately | Same | Progressive v1 | Same | Current state L1 | Success: L1→L2. Insufficient: unchanged. |
| Audio sound synthesis L3 | TBD separately | Same | Progressive v1 | Same | Current state L2 | Success: L2→L3. Insufficient: unchanged. |
| Audio mix analysis L1 | TBD | Same | Binary v1 | `ai.foundation.data-analysis` | Sound synthesis ≥ L1 | Success: acquired; insufficient: unchanged. |

Prerequisites gate acquisition; they do not themselves count as evidence. Technology dependencies are checked against the candidate model state at the transaction snapshot. Levels advance one at a time; skipping levels or silently clamping is invalid.

### Calibration method

1. Instrument a non-gameplay test harness using real, consented/authorized employee skill values captured through the existing value path; do not read or export player data for external analysis.
2. Record distributions by specialization and source processor version, including lower/median/upper quantiles, outliers, and contribution counts per calendar week. Respect the current skill value ranges; do not assume normalization.
3. Decide the intended progression cadence in weeks and the share of a room's accepted technology-task evidence that one milestone should require. This is a product/balance choice, not derivable from existing `RequiredWork`.
4. Replay candidate thresholds against representative synthetic distributions and edge cases, including zero/invalid skill values, high outliers, partial work, paused tasks, and evidence retention.
5. Approve exact per-level thresholds, rounding/decimal behavior, and policy config fingerprint. Version any subsequent change; never reinterpret prior records.

Until that review is complete, thresholds remain TBD and the policies cannot be production-enabled.

## 7. Persistence v8 contract and migration

### Minimum v8 durable records

The existing outer envelope, `AIModels` SaveKey owner, and CampaignIdentityManager ownership remain unchanged. V8 is an inner AIModels schema version. At minimum it needs:

1. **Technology task contributions:** immutable task-bound provenance, accepted evidence value, source event/contribution IDs, model/task/objective/technology/room/campaign/company identity, acceptance revision, skill snapshot, and processor version. Keep separate from Phase 6 contributions.
2. **Technology allocations/commit facts:** unique AllocationId and OperationId, ContributionId, TaskId, objective/technology, exact amount, canonical week/date, policy ID/version/config fingerprint, and model/project/source identity.
3. **Terminal dispositions:** unique disposition/operation identity, ContributionId/TaskId, amount, terminal reason, lifecycle revision, and date. No refund or transfer.
4. **Legacy accounting status:** explicit per-contribution unresolved baseline marker where historical dispositions cannot be established from v7.
5. **Weekly operation/replay record:** campaign/company/week identity, canonical input fingerprint, captured manager/contribution/task/catalog/policy revisions, and committed operation IDs.
6. **Catalog compatibility:** immutable catalog version and fingerprint. Nonempty technology state must reject incompatible/missing catalog identity before publication.
7. **Version technology snapshots:** on each released model version, explicit `Complete` or `LegacyUnavailable` status, snapshot schema/catalog identity, and deterministically ordered technology ID→level entries. Existing version IDs remain exact; snapshots immutable.
8. **Objectives/policy configuration references:** policy ID/version/config fingerprint sufficient to interpret the staged objective and committed transition.

Unassigned room-work and assignment records are **not included** in the initial v8 scope. They remain deferred until a destination-independent work-value algorithm is justified. No fake unassigned amount or task ID is to be migrated.

No second training-consumption total or pending counter is added. Training consumption comes from the existing authoritative cumulative ledger; pending is derived from accepted value, consumed/committed facts, and terminal dispositions.

### Deterministic v7→v8 migration

- Preserve all v7 models, projects, assignments, Phase 6 training contributions, consumption ledger, compute capacity, processed-week identity, typed task/contributions, technology state/evidence/progression records, and embedded AI Studio state unchanged.
- Initialize v8 allocation/disposition/replay collections empty only where no v7 fact exists; do not fabricate historical commit or terminal facts.
- Preserve `IsLegacyUnbound=true`, null task IDs and revisions, and Phase 6-only behavior. Never infer task IDs.
- Continue to derive Phase6Consumed from the v7 ledger. Do not populate another training counter.
- For v7 task-bound contributions whose historical allocation/disposition state cannot be proven, mark accounting baseline `Unresolved`; preserve the contribution but exclude it from technology settlement until an explicitly approved reconciliation rule resolves it.
- Do not infer technology commits from v7 project evidence allocations unless an exact, validated relation proves those amounts were task-bound and not already Phase 6 consumed. No such inference is assumed here.
- Mark all legacy released versions without verified technology history `LegacyUnavailable`. Never infer their state from current model/project technology state, research, evaluation, or version number.
- Keep current v7 catalog validation strict. If nonempty technology state cannot be validated against a compatible catalog fingerprint, reject restore using existing AIModels rejected-payload preservation behavior; do not partially publish.

`CampaignIdentityManager` remains the single SaveKey owner. H6-D2's staged AIModels/AI Studio publication remains the required restore boundary. The known SaveManager continue-and-write behavior is a system-level limitation; this task neither redesigns nor claims to fix it.

## 8. Joint weekly transaction design

Do not create an independent technology weekly processor. The joint manager operation must be the sole commit boundary for Phase 6 consumption and technology work, even though intake records are distinct.

### Snapshot boundary

Capture one immutable candidate input under the AIModelManager synchronization boundary:

- current campaign/company and canonical week;
- manager/project/task/objective and contribution revisions;
- active task identities, exact target identities, current revisions and room bindings;
- eligible training contributions plus existing cumulative consumption values;
- eligible technology task contributions plus derived pending values;
- current technology candidate states and prerequisites;
- compute capacity and all required policy/catalog versions/fingerprints;
- current joint-week operation record.

The intake/week cut-off must be deterministic: contributions accepted before the candidate snapshot are considered for that week; contributions after it are first eligible in the next unprocessed week. The mechanism for enforcing this boundary must be specified in implementation and tested; do not rely on callback timing alone.

### Deterministic evaluation and stage

1. Validate all ownership, task lifecycle, source-version, destination, catalog, policy, evidence and accounting-baseline references. Any unresolved/invalid record needed for a decision fails closed.
2. Process Phase 6 projects/contributions with existing project-ID/date/source ordering and unchanged capacity/consumption semantics.
3. Evaluate technology objectives in deterministic order by project ID, task ID, objective ID, then target technology ID. Each policy may stage only one target-level transition per objective operation.
4. Allocate eligible technology contribution pending amounts in date, ordinal source-event, contribution-ID order. Each contribution is bound to one exact task/objective, so another objective cannot spend it. Allocate only the exact threshold amount; excess remains pending.
5. Stage technology candidate state, evidence allocations, progression records, derived settlement projections, terminal dispositions for tasks becoming permanently complete/cancelled, and the joint-week operation identity/fingerprint.
6. For temporary pause, missing evidence, missing policy, or retryable dependency unavailability, do not terminalize. Missing required catalog/policy identity fails the whole candidate before publication.

### Revalidation and publication

Revalidate campaign/company, manager and ledger revisions, task state/target, contribution identities, and catalog/policy fingerprints immediately before commit. Preconstruct complete replacement collections and validate conservation for every affected contribution. Publish Phase 6 projects/consumption, technology state/allocations/records, settlement/dispositions, and processed-week operation identity together under one manager lock. Any exception before publication leaves all active state unchanged; do not return success until every candidate section is published.

The current Phase 6 implementation stages data but publishes manager fields sequentially; this design requires that exception-safety gap be closed within the joint candidate work. Do not alter Phase 6 meaning, capacity, ordering, or ledger authority outside that approved atomic integration.

### Replay

The operation identity must be deterministic over a versioned canonical serialization of campaign/company/week, captured revisions, catalog/policy identities, task/objective/target state, and ordered allocations. Persist both operation identity and fingerprint:

- same identity + same fingerprint: no-op/idempotent result;
- same identity + changed fingerprint: conflict, no mutation;
- no successful joint commit record: eligible retry from the same authoritative state;
- failure before atomic publication: no state or operation marker changed.

Do not use a process-local callback dedupe as the durable idempotency mechanism.

## 9. Failure scenarios and recovery behavior

| Failure | Required behavior |
|---|---|
| Employee assignment changes during intake | Reject contribution before either compatibility or technology record is inserted. |
| No active eligible task | No consumption. Do not fabricate task attribution; unassigned room-work remains deferred. |
| Phase 6 value offered as technology evidence | Reject; actual Phase 6 consumed work is not re-spendable. |
| Skill/value overflow or invalid snapshot | Reject intake explicitly; no contribution accepted. |
| Insufficient milestone evidence | No state/allocation/settlement change; evidence remains pending. |
| Duplicate operation, same fingerprint | Return idempotent no-op; totals unchanged. |
| Duplicate operation, changed fingerprint | Conflict; preserve active state and report the mismatch. |
| Task A replaced by B | A contributions remain on A; never spend them for B. A paused task remains pending until resume or terminal transition. |
| Task cancellation/completion | Append bounded terminal disposition for derived pending amount; no refund or transfer. |
| Missing/incompatible catalog or policy version | Fail candidate before publication; preserve state/payload; do not install empty defaults. |
| Invalid research prerequisite or technology dependency | Reject candidate with exact reference; no partial progression. |
| Stale model source version | Reject objective progression and leave all ledgers unchanged. |
| Crash/failure before joint commit | No partial state publication; retry same week from same state. |
| Crash after commit before next callback | Persisted joint identity/fingerprint prevents second application after reload. |
| SaveManager omits AIModels after capture failure | Known system-level limitation; this design does not claim envelope-wide atomicity or change SaveManager. |
| Old v7 release has no technology snapshot | Restore as `LegacyUnavailable`; never use current state to fill the historical snapshot. |
| Old v7 contribution has unknown settlement history | Preserve and mark unresolved; do not count as pending or terminal for joint allocation. |

## 10. Dependency-ordered implementation roadmap

All tasks remain within the existing Phase 6 / Phase 7 joint development effort; no new top-level phase is proposed.

### Task 1 — Approve capability contracts and output boundaries

- **Purpose:** approve or defer each of the six capabilities based on an implementable, observable AI Studio operation.
- **Scope:** finalize inputs, outputs, validation, user review and per-level behavior for Graphics/Programming/Audio; defer any item lacking a credible backend.
- **Dependencies:** explicit product approval.
- **Likely systems/files:** AI Studio project resolver, workflow/eligibility contracts, future capability execution interfaces; no production definitions until approved.
- **Tests:** contract tests for output schema, model `VersionId` binding, invalid input, deterministic report behavior, and unsupported capability.
- **Acceptance:** every shipped technology maps to an operation with testable output; deferred technologies are absent, not placeholders.
- **Unchanged:** Phase 6 training, weekly processing, existing AI Studio assignment semantics.

### Task 2 — Evidence-unit and threshold calibration contract

- **Purpose:** decide whether skill-weighted values are acceptable technology evidence and approve exact per-level thresholds.
- **Scope:** analyze approved skill-value distributions and decide source processor/config version, threshold, rounding, outlier handling and evidence cadence.
- **Dependencies:** Task 1 capability milestones and product cadence decision.
- **Likely systems/files:** technology intake design, `AIModelTechnologyDefinition`/policy configuration contract; no runtime intake.
- **Tests:** later calibration tests across representative distributions, partial values, invalid skills and boundary thresholds.
- **Acceptance:** every target level has a versioned threshold/config fingerprint and evidence unit semantics; no TBD value remains in registered definitions.
- **Unchanged:** no arbitrary percentage bonus; no reuse of Phase 6-consumed evidence.

### Task 3 — Immutable production catalog and policy registry foundation

- **Purpose:** create authoritative, complete definitions/policies for approved technologies and make them safe for restore.
- **Scope:** one specialization-filtered catalog with validated IDs/dependencies, freeze/version/fingerprint, policy registry with immutable exact versions, fail-closed lookup.
- **Dependencies:** Tasks 1–2 and production capability interface readiness.
- **Likely systems/files:** `AIModelTechnologyCatalog`, `AIModelTechnologyDefinition`, `AIModelTechnologyProgressionPolicy`, Plugin composition and focused catalog tests.
- **Tests:** duplicate/unknown/cycle/applicability failures, deterministic fingerprint, immutability, missing definition/policy strict failure.
- **Acceptance:** complete production catalog and policy versions exist before AIModels restore; same instances used by restore and future progression.
- **Unchanged:** no weekly activation or SaveKey ownership changes.

### Task 4 — AIModels v8 persistence DTOs and migration

- **Purpose:** persist required accounting, replay, compatibility and immutable version snapshot facts.
- **Scope:** task-bound technology evidence, commit allocations, terminal dispositions, unresolved v7 baselines, weekly identity/fingerprint, catalog/policy identities, per-version technology snapshots, LegacyUnavailable handling; no unassigned work.
- **Dependencies:** approved catalog/policy identity formats; H6-D2 staged publication retained.
- **Likely systems/files:** `AIModelManagerPersistence`, v7 parser/migration, `AIModelVersion`, `AIModelManager` candidate capture/publication, `CampaignIdentityManager` integration only if necessary.
- **Tests:** deterministic v7→v8 migration, all existing section preservation including AI Studio, strict malformed/catalog rejection, legacy-unbound and LegacyUnavailable behavior, no inferred historical facts.
- **Acceptance:** schema round-trip and migration preserve every v7 value and correctly quarantine unresolved accounting; no second consumed/pending counters.
- **Unchanged:** outer envelope, CampaignIdentityManager SaveKey ownership, vanilla save format.

### Task 5 — Technology task intake and contribution validation

- **Purpose:** accept room work only for an active technology task with durable provenance.
- **Scope:** route an employee work event to one exact task, compute approved evidence value, create task-bound technology contribution, do not mirror into Phase 6 stream.
- **Dependencies:** Tasks 1–4; approved evidence semantics; valid room/task/catalog.
- **Likely systems/files:** technology contribution processor, task router/manager acceptance validation, existing Harmony work integration.
- **Tests:** active/ineligible/reassigned room, task A→B, pause/resume original revision, duplicate source/contribution IDs, no Phase 6 mirror, skill invalidity/overflow, identity mismatch.
- **Acceptance:** each event accepted once for one destination with validated campaign/company/model/room/task/objective/technology identity.
- **Unchanged:** existing training path and separate vanilla-equivalent AI Research work path.

### Task 6 — Manager-owned evidence ledger and milestone candidate

- **Purpose:** allocate evidence exactly once and stage technology state transitions.
- **Scope:** derived pending, deterministic exact allocations, one level per operation, policy evaluation, insufficient-evidence no-op, prerequisite/dependency validation.
- **Dependencies:** Tasks 3–5; v8 durable fact types.
- **Likely systems/files:** `AIModelManager`, technology project state, evidence allocation, progression record, policy registry.
- **Tests:** conservation properties, threshold boundaries, excess pending, duplicate/forked allocation, stale state, invalid policy, prerequisite failure, insufficient evidence no mutation.
- **Acceptance:** no double spending and every successful transition has a durable allocation/operation record.
- **Unchanged:** no independent technology weekly processor; no Phase 6 consumption changes.

### Task 7 — Atomic joint weekly transaction

- **Purpose:** publish Phase 6 training, technology, settlements, terminal dispositions and week identity as one candidate.
- **Scope:** immutable snapshot boundary, deterministic ordering, revision revalidation, prebuilt replacement state, one publication; task lifecycle handling.
- **Dependencies:** Tasks 4–6.
- **Likely systems/files:** `AIModelManager.ProcessTrainingWeek`, `AIModelTrainingProgressionProcessor`, manager state snapshot/publish sections, focused progression tests.
- **Tests:** duplicate/replayed week, same operation changed input, failures at every stage, pause/replacement/cancel/complete, compute boundaries, training regression, failure leaves all sections unchanged.
- **Acceptance:** one manager commit governs both destinations; Phase 6 ordering/capacity/ledger authority remain unchanged; no partial publication.
- **Unchanged:** `WochenUpdates()` and lifecycle ordering; no SaveManager redesign.

### Task 8 — Versioned capability snapshots and AI Studio execution

- **Purpose:** make released technology capabilities real, observable and immutable.
- **Scope:** snapshot candidate technology state on release; execute only supported capabilities through explicit AI Studio interfaces bound to exact assigned version; preserve old snapshots.
- **Dependencies:** approved Task 1 outputs, Tasks 3–7, v8 snapshots.
- **Likely systems/files:** `AIModelVersion`, release path in `AIModelManager`, persistence, AI Studio execution/result integration and eligibility tests.
- **Tests:** release snapshot immutability, V1 remains unchanged after V2, exact assignment version, artifact/result provenance, unsupported capability failure, no strength auto-increase from count.
- **Acceptance:** every enabled capability produces its contracted, validated output; old versions never gain technology retroactively.
- **Unchanged:** AI Studio category mapping unless separately approved; model strength remains independently calculated.

### Task 9 — Optional room-owned unassigned work (deferred)

- **Purpose:** retain work produced when no task is active, if that product behavior remains required.
- **Scope:** define destination-independent value algorithm, same-room record, explicit assignment operation, and v8 DTO additions only after calibration.
- **Dependencies:** approved algorithm and persistence budget; Tasks 4–7.
- **Likely systems/files:** new room-work DTO/intake/assignment and persistence tests.
- **Tests:** no TaskId while unassigned, save/load, cannot consume unassigned, explicit same-room idempotent assignment, cross-room rejection, no double count.
- **Acceptance:** record stays with its room; only explicit assignment makes it eligible; no global pool.
- **Unchanged:** no automatic assignment or transfer.

## 11. Product decisions still requiring explicit approval

1. **Capability feasibility and first-release inclusion:** all six proposals need new AI Studio execution backends. Decide which capabilities have funded/credible implementations and defer the rest. In particular static analysis needs supported languages/checks, and material/mix analysis need formal input constraints and reproducibility.
2. **Evidence semantics:** approve using the existing specialization-weighted employee skill average as technology evidence points, despite it not representing elapsed labor or produced assets; alternatively define a different measured value source.
3. **Thresholds and cadence:** approve the evidence amount for every target level, expected weeks to milestone, decimal precision, and outlier handling after calibration.
4. **Policy configuration representation:** approve immutable per-level config identity/fingerprint and retention of historical policy implementations for replay.
5. **Capability output and review:** approve asset/report formats, whether outputs remain advisory candidates, and whether/how a user accepts or imports them. No current engine API has been established.
6. **Legacy v7 unresolved contribution treatment:** choose a safe reconciliation policy if any v7 task-bound contribution could have prior dispositions that v7 did not persist. Until then such contributions must be excluded from joint accounting.
7. **Legacy version behavior:** approve user-facing treatment of `LegacyUnavailable` technology snapshots and whether projects improving those versions may proceed without claiming a complete technology lineage.
8. **Unassigned work:** this specification recommends deferral because a reliable task-independent work-value algorithm is absent. Approve deferral or provide a justified measurement contract before implementation.
9. **Catalog compatibility evolution:** approve catalog fingerprint/version change policy and which catalog changes require migration versus strict restore rejection.

## 12. Final readiness verdict

**READY WITH CONDITIONS**

The following are sufficiently specified to begin independent groundwork: the approved three-specialization scope, stable candidate technology IDs and typed dependency graph, task-bound evidence separation from Phase 6, conservation formula, deterministic milestone allocation, failure behavior, minimum v8 facts, and the joint manager transaction shape.

The system is **not ready for production registration or activation** until the required product decisions above are approved, exact thresholds are calibrated, capability execution interfaces exist, catalog/policy registries are complete and versioned, v8 migration preserves unresolved history safely, and the manager-owned atomic weekly boundary is implemented and tested. Until then, keep the production catalog and policies unregistered and leave Phase 6 behavior unchanged.

## Scope confirmation

This specification does not implement any roadmap task. No production code, tests, migrations, schemas, persistence, runtime composition, weekly processing, AI Studio behavior, or gameplay behavior was modified.
