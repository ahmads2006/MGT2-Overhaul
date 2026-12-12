# Phase 7D-G — AI Model Technology & Capabilities Architecture

**Task type:** Static architecture audit and technical design only  
**Status:** No code or persistence changes made. No game launch, save-file access, deployment, or runtime verification.

## 1. Executive summary

The current AI model domain has stable specialization definitions, campaign/company-owned models, training projects, accepted and consumed contributions, deterministic weekly progression, evaluations, immutable released versions, and centralized persistence. It has **no model-owned technology acquisition, capability development, or technology-state snapshot**.

Recommended architecture:

- Keep one immutable, globally registered technology catalog. Each definition declares which specialization IDs it applies to. Look up the applicable tree by filtering the shared catalog; do not make `AIModelManager` know individual technology behavior.
- Use one immutable technology-definition contract with a validated progression kind (`Binary` or `Progressive`) and mode-specific maximum-level validation. Use explicit technology state records to distinguish acquired/not-acquired and progressive development levels.
- Keep requirements/dependencies as declarative references to stable technology IDs and existing research prerequisite IDs. Validate all references and reject cycles at catalog registration. Use a typed requirement evaluator for known requirement kinds rather than hardcoded technology branches.
- Do not equate training work or weeks with technology levels. Training projects need explicit technology-development objectives and auditable, idempotent development records. A project starts from an empty state for initial development or the exact source version's snapshot for an improvement. Its candidate technology state remains staged until release.
- On release, atomically capture the project's fully validated technology state in a new immutable snapshot on `AIModelVersion`. Never reconstruct an older snapshot from the current model or use version number as capability.
- Persist staged project technology data and each version snapshot in the current `AIModels` payload owned by `CampaignIdentityManager`. A future inner schema version is required. Existing versions migrate with an explicit unavailable/legacy technology snapshot, not fabricated data. Preserve current AI Studio assignments and exact VersionIds.

This design supports a future model-strength calculator without setting technology weights, asserting technology effects, or implementing gameplay behavior.

## 2. Audit findings: verified repository facts

### Specializations and catalog

- `IAIModelSpecialization` exposes stable specialization ID, display/description localization keys, research prerequisite IDs, employee-skill weights, training and compute requirements, an evaluation schema ID, evaluation criteria, and future-application IDs.
- `AIModelDefinition` snapshots those values into read-only collections/maps. `AIModelCatalog` validates specialization definitions and their referenced research/skill/evaluation/application identifiers.
- `AIModelType` supplies five current specialization identifiers: graphics, programming, audio, animation, and game intelligence. Extension specializations are registered through `AIModelCatalog`.
- Initial definitions share a single research prerequisite (`ai.foundation.computation`), baseline training/compute requirements, and a single `quality.score` evaluation criterion. These initial requirements are described in the source as provisional, not final balance.
- `FutureApplicationIds` are identifiers; they do not currently define executable or measurable model effects.
- No technology definition/catalog/tree, model technology state, technology level, technology development event, or technology snapshot exists in the inspected model domain.

### Models, projects, training and evaluation

- `AIModel` is immutable and contains model ID, campaign ID, owner company ID, specialization, creation date, lifecycle state, and an ordered contiguous released-version history.
- `AIModelTrainingProject` belongs to a target model and campaign/company. It stores initial-development or improvement kind, optional source version number, state, evaluation, consumed training work, and completed training weeks.
- An improvement project is created only from the model's current released version. `AIModelManager` permits at most one active improvement project per model.
- `AIModelTrainingContribution` is immutable accepted training evidence: campaign/company, employee and department, project/model/specialization/source-version identities, date, skill snapshot, positive contribution value, source event ID, and processor version.
- The contribution processor calculates the contribution value as a weighted average over the specialization's relevant employee skills. The contribution contract enforces nonnegative skill snapshot values and positive contribution values, but provides no universal maximum or percentage meaning.
- Weekly progression processes only active training projects. It validates ownership and source-version identity, gates processing by configured compute, consumes contributions deterministically against required work, increments completed weeks, and stages project/consumption/assignment changes before committing. It does not derive or change technology.
- Evaluation consumes the project's accepted/consumed contribution records. The default `quality.score` metric is a consumed-work-weighted average of contribution values; its contract does not establish a normalized 0–100 range or upper bound. A passing evaluation is a release prerequisite.
- `AIModelVersion` is immutable and records identity, owner, specialization, version identifier/number, project/evaluation IDs, release date and predecessor/source version metadata. It references the passing evaluation; it does not hold technology state.
- `WithReleasedVersion` appends a new version while retaining previous immutable version objects. Version sequence numbers are identity/lineage, not a strength value.
- The currently supported inner AIModels manager schema is version **6** (`AIModelManagerPersistence.StateVersion`). The outer campaign payload is version **2**; `CampaignIdentityManager` is the sole `AIModels` SaveKey owner.
- The serializer persists model/version lineage, projects/evaluations, department assignments, contribution records and contribution consumption. It has no technology state or technology snapshot field.
- AI Studio assignments persist exact `VersionId` values. Eligibility requires the matching owned model and version, supported specialization/workflow, and a passing evaluation. No latest-version fallback exists.
- Existing project/company validation and model ownership use campaign/company IDs. These contracts can be reused for technology operations.

### Reusable existing contracts

| Existing contract | Reuse in proposed system |
|---|---|
| `AIModelCatalog` and `IAIModelSpecialization` | Stable specialization IDs, registration validation, and catalog access; add a separate technology catalog rather than coupling technology behavior into the manager. |
| `AIModel.RequireIdentifier` / `AIModelCatalog.IsValidIdentifier` | Stable identifier validation for technology IDs and requirement references. |
| `AIModel`, `AIModelTrainingProject`, `AIModelVersion` | Existing model ownership, training lifecycle, source-version validation, immutable release history. |
| `AIModelManager` | Existing ownership gates, single-active-project rule, locking, staged weekly progression, release transaction, and single publication boundary. |
| `AIModelTrainingContribution` and consumption accounting | Auditable evidence and idempotent source records; can be referenced by an explicit development record, but are not themselves a technology progression rule. |
| Evaluation result/schema and version lineage | Release eligibility and provenance. Strength/effect semantics still require their own contracts. |
| `CampaignIdentityManager` and `AIModelManagerPersistence` | Existing SaveKey owner and inner-payload aggregation/migration location. |
| `AIStudioAssignmentManager` and eligibility validation | Exact-version lookup and fail-closed ownership/evaluation/workflow checks; extend only to require a valid version capability snapshot when a future effect is enabled. |

### Missing contracts

The following are design targets, not existing types:

- Immutable technology definitions and a validating registry/catalog.
- Technology requirement and dependency representation/evaluation.
- Per-model released/current technology state and active-project candidate state.
- Typed, auditable acquisition and development transitions.
- Idempotency identity for every technology progression operation.
- Immutable technology snapshots associated with released versions.
- Versioned technology schema and explicit legacy/unavailable snapshot semantics.
- A declared effect/capability descriptor consumers can interpret without hardcoding behavior into `AIModelManager`.
- A separately approved model-strength formula and calibration contract.

## 3. Proposed domain contracts and responsibilities

The names below are illustrative API boundaries for a future implementation task, not classes created by this audit.

| Proposed contract | Responsibility |
|---|---|
| `AIModelTechnologyDefinition` | Immutable stable ID, localization keys, applicable specialization IDs, acquisition requirements, prerequisites/dependencies, progression kind and applicable maximum level, training-development policy reference, and declarative capability/effect descriptors. |
| `AIModelTechnologyCatalog` | Globally unique technology registration, specialization filtering, validation of all references and progression rules, and dependency-cycle detection. Owns definitions, not campaign/model state. |
| `AIModelTechnologyRequirement` | Declarative typed requirement such as research-node completion, required technology acquisition, or required technology development level. Avoid arbitrary delegates/closures that cannot be validated or persisted. |
| `AIModelTechnologyState` | Immutable value representing one technology's acquired status and, when progressive, current development level. It is validated against its definition. |
| `AIModelTechnologyStateSet` | Immutable complete state for one model/project context. Contains only acquired technologies; absent entries mean not acquired, not an unknown fallback. Includes schema identity and stable ordering. |
| `AIModelTechnologyDevelopmentOrder` | Explicit project objective targeting a technology and acquisition/development operation, validated against specialization, prerequisites and current candidate state. |
| `AIModelTechnologyProgressRecord` | Auditable operation identity, project/model/owner identity, technology ID, previous/next state, source training evidence or approved progression trigger, and policy/schema identity. |
| `AIModelVersionTechnologySnapshot` | Immutable released state and technology-schema identity captured on `AIModelVersion`. Stores no runtime references. |
| `IAIModelTechnologyProgressionPolicy` | Converts eligible project training evidence into a proposed technology transition under catalog-defined policy. The manager validates and commits the result but does not encode per-technology behavior. |

Definitions and state objects should defensively copy collections and expose read-only views. Keep technology definitions independent of Unity/game object references. Capability effects should be declarative stable identifiers plus typed parameters under an explicitly versioned effect schema; do not put arbitrary code in serialized definitions.

### Required identity on mutable/staged state

Every mutable or staged state operation must validate:

- `ModelId`
- `CampaignId`
- `OwnerCompanyId`
- `SpecializationId`
- `ProjectId` for project-scoped candidate state
- Exact source `VersionId` for improvement projects
- Technology ID and catalog/schema identity

Company and campaign values must agree with the live `PlayerCompanyContextResult`, the model, project, source version and contribution. A missing or mismatched context rejects the transition.

## 4. Technology registry design

### Recommendation: one global registry, specialization-filtered

Register all immutable technology definitions in one `AIModelTechnologyCatalog`, with each definition explicitly listing applicable specialization IDs. Querying the graphics tree is a filtered view of that catalog, not a separate registry.

Reasons:

- Existing `AIModelCatalog` centrally registers extension specializations and validates stable identifiers and references.
- One technology ID namespace makes dependency validation and persistence deterministic.
- Shared infrastructure (registration, cycle detection, migration, serialization) is not duplicated for each specialization.
- Specialization-specific trees remain independent through applicability validation.
- Cross-specialization dependencies can be rejected unless a future explicit shared-technology policy permits them.

Do not register technology definitions directly as hardcoded branches in `AIModelManager`. The composition/catalog setup should register definitions before managers consume them.

### Definition validation

At registration, require:

- Valid, globally unique stable ID and valid localization identifiers.
- At least one known applicable specialization.
- Valid mode-specific level settings.
- Known requirement/dependency IDs, with compatible specialization applicability.
- No self-dependency or directed dependency cycle.
- A valid versioned effect/capability descriptor when one is declared.
- A valid, named progression policy reference for technologies developable through training.

Localization keys are for presentation only. Never use localized strings as state IDs or dependency references.

## 5. Binary and progressive technology behavior

### Recommendation: shared definition contract with explicit mode

Use one immutable definition shape containing an enum such as `Binary` or `Progressive`, but validate mode-specific fields strictly. This shares catalog plumbing while preventing ambiguous state.

- **Binary:** state is either absent/not acquired or acquired. Its development level is not a free integer; if represented numerically for serialization, it must be a fixed canonical acquired value. It cannot be developed repeatedly.
- **Progressive:** state is acquired at a valid initial level and has a positive bounded level no greater than the definition's maximum. Development advances only by an explicitly allowed transition, typically one legal step at a time.
- **Not acquired:** state entry is absent (or an explicit `NotAcquired` value in transaction results). It cannot carry a development level.
- **Maximum reached:** further development is rejected as a no-op/invalid request, not wrapped, clamped silently or counted as a duplicate success.

The shared contract should not permit a binary technology to accidentally carry an arbitrary progressive level. A separate public class hierarchy is unnecessary unless later effect semantics make binary and progressive definitions materially different.

### Prerequisites and dependencies

Represent these separately:

1. **Acquisition requirements:** conditions that must be true before a model can acquire the technology, such as a named existing AI Research node being complete or an explicitly identified project milestone being achieved.
2. **Technology dependencies:** other technology IDs that must already be acquired or meet a specified level before acquisition/development.
3. **Specialization applicability:** whether the technology belongs to the target model's specialization.

Use typed declarative requirement records rather than opaque callbacks. Validate known node/technology IDs during registration and validate the actual model/project state at transition time. A dependency is not automatically acquired when its prerequisite is met.

## 6. Acquisition/development lifecycle and training integration

### Model state lifecycle

Recommended interpretation:

- An independent model starts with an empty technology state. It never inherits another model's state, even if specialization and owner are identical.
- A model without a released version has an empty baseline for its initial-development project.
- An improvement project must reference the exact current released source version already required by `AIModelTrainingProject.CreateImprovement`. Initialize its candidate technology state as a validated copy of that source version's immutable snapshot.
- Technology objectives and transitions apply to the active project's candidate state, not directly to older released versions or to another model.
- Cancelling a project discards its uncommitted candidate state and progression records, or retains them as clearly non-effective audit history; it must not alter a released version or make partial capability state active.
- Releasing a project atomically captures the candidate state into the new immutable version. After release, the model's current baseline is that new version's state. Any later improvement starts from that snapshot.

This makes technology state model-owned by the association to a model and its training lifecycle, while project-specific progress remains isolated and staged until successful release. Runtime consumers must use the assigned version snapshot, never the active project's mutable candidate.

### Do not equate training work with technology

Accepted contribution work currently advances aggregate project completion; it does not identify a technology or encode its required work, prerequisites or effect. Do not assign levels from `TrainingWorkCompleted`, `CompletedTrainingWeeks`, contribution count, skill level, or version number alone.

Recommended explicit relationship:

1. The owner selects/records a technology development objective on an eligible training project. It identifies the technology and whether the operation is acquisition or progressive advancement.
2. The system validates model/project ownership, specialization, source version, existing state, prerequisites, dependency levels, mode and maximum level.
3. A specialization/technology-owned progression policy defines which accepted and consumed training evidence can satisfy the objective. Evidence must reference actual contribution IDs and consumed work; it must not be possible to reuse a contribution's consumed amount for multiple objectives unless an explicit allocation ledger permits it.
4. When the policy is satisfied, stage a progression record with a unique idempotency key and exact before/after state. Reject duplicate operation IDs and stale expected-state transitions.
5. Commit progression record and candidate technology state atomically with the enclosing project operation. A failed operation leaves both unchanged.
6. Only a successfully released project publishes the resulting state as an immutable version snapshot.

The mapping from training inputs to each technology's development requirements remains a future product/balance contract. The architecture must not assume one training work unit equals one level or that all technologies need identical training.

## 7. Illustrative specialization technology trees

All entries below are **conceptual examples only**. They are not existing technologies, gameplay effects, or approved balance. No effect size or numerical level/weight is proposed.

### Graphics AI

| Conceptual technology | Suggested progression kind | Possible dependency shape |
|---|---|---|
| Texture Generation | Progressive candidate | A graphics-model foundation/research acquisition requirement. |
| Image Enhancement | Progressive candidate | Texture Generation acquired or at a catalog-defined prerequisite level. |
| Advanced Rendering | Binary-unlock candidate or progressive candidate pending design | Requires Image Enhancement and an explicitly named research unlock. |
| Visual Detail Generation | Progressive candidate | Requires Texture Generation; later stages may require Advanced Rendering. |

### Programming AI

| Conceptual technology | Suggested progression kind | Possible dependency shape |
|---|---|---|
| Code Generation | Progressive candidate | A programming-model foundation/research acquisition requirement. |
| Code Optimization | Progressive candidate | Code Generation acquired or developed to a defined prerequisite state. |
| Bug Detection | Progressive candidate | Code Generation acquired; may later depend on Code Optimization. |
| Algorithm Assistance | Binary-unlock candidate or progressive candidate pending design | Requires Code Optimization plus a separately defined research unlock. |

### Audio AI

| Conceptual technology | Suggested progression kind | Possible dependency shape |
|---|---|---|
| Sound Generation | Progressive candidate | An audio-model foundation/research acquisition requirement. |
| Audio Enhancement | Progressive candidate | Sound Generation acquired or developed to a defined prerequisite state. |
| Music Composition Assistance | Binary-unlock candidate or progressive candidate pending design | Requires Sound Generation and an explicit composition-related unlock. |
| Sound Processing | Progressive candidate | Requires Audio Enhancement; later stages may require Sound Generation development. |

These are small illustrative trees, not a complete roadmap. Future specialization trees use the same registry and state rules. Binary/progressive choices and dependencies must be confirmed when actual design effects and progression mechanics are specified.

## 8. Model ownership and isolation

- Store state under the existing manager and associate it with the exact model ID and campaign/company identity; do not create a global pool of technology levels shared among models.
- Check the current context through existing `AIModelManager` ownership validation on each mutating operation; do not rely only on IDs supplied by a caller.
- Validate the technology applies to the model's registered specialization and validate owner/campaign identities across model, active project, source version, contributions and transition records.
- Improvement candidate state is copied from the exact current released source `VersionId`; the existing manager's current-source-version check prevents stale improvement sources.
- New independent models receive an empty technology state. There is no implicit inheritance from another model, same specialization, company research progress, or another version's mutable project.
- Any unresolved model/context, mismatched company/campaign, unknown specialization/technology or stale source version fails closed without changing state.

## 9. Immutable released-version snapshots

Add a technology snapshot to `AIModelVersion` once the domain is approved. At release:

1. Under the existing manager's release synchronization boundary, revalidate project and model ownership, current exact source version, passing evaluation, and project candidate technology state.
2. Validate every state entry against the registered definition and specialization; validate prerequisite closure and ensure no invalid/partial transition remains.
3. Construct a new immutable snapshot with explicit technology schema/catalog identity and deterministic stable-ID ordering.
4. Construct the candidate `AIModelVersion` including the snapshot and candidate updated `AIModel`.
5. Commit project `Released` state and append the version only after all candidate validation/construction succeeds.

The prior version object and its snapshot are never rewritten. Assignments pinned to V1 continue to resolve V1's snapshot after V2 exists; changing the assignment to V2 remains explicit. A future strength calculator consumes only the assigned `AIModelVersion` snapshot, its own versioned technology definitions/normalizers, and compatible evaluation data. It must not read the latest model state or infer strength from version sequence.

## 10. Persistence and migration

### Verified current structure

- Inner manager `StateVersion` is currently **6**.
- Outer campaign payload version is **2**.
- `CampaignIdentityManager` is the only owner of the `AIModels` SaveKey and attaches the model and AI Studio managers.
- Inner AIModels serialization is centralized in `AIModelManagerPersistence`; it serializes models, projects, evaluations, assignments, contributions/consumption and AI Studio state.

### Recommended minimal extension

- Keep the outer envelope, outer version, `AIModels` key owner and centralized aggregation unchanged.
- Introduce a new inner manager schema version when implemented.
- Store each active training project's staged candidate technology state and auditable progression records with that project (or in an equivalently model-keyed section with project ID and strict identity); deterministic ordering and duplicate checks are required.
- Store each released version's immutable technology snapshot within its serialized version record.
- Do not serialize runtime object references, caches, UI state or executable effect callbacks. Persist stable IDs, numeric levels only where the definition requires them, provenance, and schema identity.
- Existing inner schema v1-v6 payloads have no technology data. Migrate to empty initial state for models/projects without a released snapshot and represent each existing released version as `LegacyUnavailable` / no snapshot. Never reconstruct historical technologies from current research state, current definitions, evaluation scores or version number.
- An improvement sourced from a `LegacyUnavailable` version must not silently start from an empty tree and imply that the old model had no technologies. Preserve the unavailable status for that branch and provide no technology-derived effect; require a separately approved explicit reset/redevelopment path before creating a fully known technology lineage.
- Keep exact assignments and their `VersionId`s unchanged. An unavailable legacy snapshot must result in no technology-derived effect, not assignment migration or silent upgrade.
- A new-format malformed technology record, unknown required definition, conflicting owner/model/source identity, duplicate operation, invalid mode/level, dependency cycle in persisted state, or invalid released snapshot must fail closed with a precise diagnostic. Do not publish partial model/project/version/assignment state.
- Stage the entire inner state and technology restore before publishing through existing persistence flow. Preserve invalid source payload according to established campaign/persistence diagnostics and retry policy rather than dropping unrelated model history or accepting a partial technology subset.

## 11. Future model-strength integration

No strength formula or numeric weights belong in this task. Technology definitions should expose validated, versioned capability data that a later strength calculator can consume:

- Acquired technology IDs.
- For progressive technologies, validated development level and the definition's maximum/normalizer contract.
- Technology-specific importance/capability contribution metadata only after that metadata is designed and calibrated.
- Specialization-specific relevance/normalization rules.
- Snapshot schema/catalog identity so a calculator can reject unsupported or ambiguous historical definitions.

Do not use technology count as a complete strength measure. Do not assign equal implicit importance. Do not count raw training work again if a capability level already represents that development. A later calculator should operate on an immutable version snapshot and return an explicit unavailable/error result when definitions, schemas, or required data are missing or invalid.

## 12. Failure handling and validation rules

Reject without mutation:

- Missing/unavailable player context or campaign/company mismatch.
- Unknown model, project, specialization, technology or requirement reference.
- Technology not applicable to that specialization.
- Unsatisfied research/technology prerequisite or dependency.
- Binary technology development or duplicate acquisition.
- Progressive development before acquisition, beyond maximum, or from a stale expected level.
- Duplicate progression/event ID or reused training evidence allocation.
- Improvement sourced from anything other than the exact current released version.
- Partial candidate state, malformed snapshot, unsupported schema or conflicting ownership metadata.

Use explicit typed operation results distinguishing invalid input, context/ownership mismatch, unmet prerequisite, unsupported specialization, duplicate/stale operation, maximum level, malformed state, and persistence failure. Errors must identify the offending model/project/technology/operation where possible. Do not silently clamp or skip malformed state. Mutations and release must be staged, validated, and committed atomically.

## 13. Required automated tests

### Catalog and definition

- Stable ID validation, duplicate IDs and localization/reference validation.
- Specialization applicability and isolated filtered trees.
- Unknown dependencies, incompatible specialization dependencies, self-dependency and cycle rejection.
- Binary/progressive definition rules and invalid maximum-level configuration.
- Catalog immutability after registration.

### State lifecycle and ownership

- New model starts empty; two models never share state.
- Company/campaign mismatch and unavailable context reject transitions without mutation.
- Binary acquisition, duplicate acquisition and attempted binary development.
- Progressive acquisition, prerequisite closure, successive development, max-level rejection and stale/duplicate progression operation.
- Invalid operations preserve the entire state unchanged.
- Improvement candidate starts from the exact source version snapshot; stale source rejected.
- Cancellation discards staged state; release publishes only a complete validated state.

### Training integration

- Training work alone cannot acquire/develop a technology.
- Explicit objective validates specialization, ownership, prerequisites and source version.
- Contribution evidence must be accepted, consumed, correctly targeted, and allocated at most once.
- Duplicate events, over-consumption, mismatched employee/project/model/company data and incomplete objectives fail closed.
- Progression and the enclosing weekly/project transaction are all-or-nothing.

### Release immutability and assignment

- V1 snapshot remains identical after further training/development and V2 release.
- V2 captures the staged state at its release boundary.
- Assignment remains pinned to V1 after V2 exists and reads only V1's snapshot.
- Explicit reassignment to V2 selects only V2's snapshot.
- Missing/legacy snapshot produces no inferred state and no version redirection.

### Persistence, migration and regressions

- Deterministic serialization ordering and round-trip of active candidate state and released snapshots.
- Migrations from each supported inner schema v1-v6; all existing model versions, evaluations, projects, contributions, assignments and exact VersionIds preserved.
- Legacy released versions marked unavailable without fabricated state.
- Malformed/unknown technology data produces diagnostics and no partial publication; retry is deterministic.
- Preserve `CampaignIdentityManager` as sole SaveKey owner and AI Studio persistence aggregation.
- Existing Phase 5, Phase 6, AI Studio assignment, and full TestRunner regression suites.

## 14. Recommended implementation breakdown

1. **Approve semantics:** choose the initial real technology definitions, binary/progressive behavior, acquisition requirements, dependency rules, and what an effect descriptor is allowed to mean. The conceptual trees above are not ready-to-implement content.
2. **Add immutable catalog/domain contracts:** technology definitions, requirement types, catalog validation/cycle detection, and state validation. Keep manager untouched until the contracts have unit coverage.
3. **Add project-staged progression:** explicit objective/record APIs, evidence allocation, idempotency, ownership/source validation, cancellation behavior, and atomic state transitions. Do not translate generic training work into levels implicitly.
4. **Integrate improvement/release:** seed an improvement candidate from exact source snapshot, capture candidate state in immutable `AIModelVersion`, and verify old snapshots never change.
5. **Extend persistence:** bump inner schema only; persist project candidate state and version snapshots; migrate v1-v6 with empty/unavailable legacy state; preserve outer ownership and assignments.
6. **Connect future effect/strength consumers only after separate approval:** consume assigned-version snapshots; no effects in this architecture task.
7. **Run focused domain/persistence/migration tests, existing Phase 5/6 and AI Studio regression tests, full TestRunner, and both Release builds. Runtime/gameplay validation is a separate authorized later phase.**

## 15. Required design decisions answered

1. **Technology registration:** one global immutable catalog, filtered by specialization. This centralizes validation and dependencies while preserving specialization-specific trees.
2. **Binary/progressive contracts:** one shared immutable definition with an explicit progression mode and strictly different state validation. No arbitrary levels for binary unlocks.
3. **Requirements/dependencies:** stable-ID, typed declarative records for research prerequisites, technology acquisition and minimum development levels; validate references and graph acyclicity at registration and live state at transition time.
4. **Training-project contribution:** an explicit objective and versioned progression policy over accepted/consumed evidence, recorded with idempotent before/after transitions. Training work is not inherently technology progress.
5. **Improvement inheritance:** copy the exact current source version snapshot into an isolated project candidate. Do not copy from another model or a mutable “latest” lookup at later time.
6. **Independent model isolation:** start empty; key state by model plus campaign/company; validate every operation with existing ownership contracts.
7. **Released snapshot:** atomically freeze a validated project candidate into immutable `AIModelVersion` technology data at release.
8. **Legacy versions:** mark technology state explicitly unavailable; do not infer, fabricate, upgrade assignments, or redirect VersionIds.
9. **Future strength:** consume only the assigned version's immutable snapshot plus compatible versioned specialization definitions; reject missing/unsupported data; do not use technology count or version number as strength.
10. **Smallest next task:** implement the immutable technology catalog/state contracts and tests first, then staged progression and release snapshots, then inner schema migration. Keep the Graphics AI work effect and strength formula out until their separate semantics and calibration are approved.

## Files and resources inspected

Source/project files:

- `Systems/AIModels/AIModelCatalog.cs`
- `Systems/AIModels/IAIModelSpecialization.cs`
- `Systems/AIModels/AIModelDefinition.cs`
- `Systems/AIModels/AIModelType.cs`
- `Systems/AIModels/AIModelManager.cs`
- `Systems/AIModels/AIModelTrainingProject.cs`
- `Systems/AIModels/AIModelTrainingProgressionProcessor.cs`
- `Systems/AIModels/AIModelTrainingContribution.cs`
- `Systems/AIModels/AIModelTrainingContributionProcessor.cs`
- `Systems/AIModels/AIModelEvaluationService.cs`
- `Systems/AIModels/ModelEvaluationResult.cs`
- `Systems/AIModels/AIModelVersion.cs`
- `Systems/AIModels/AIModel.cs`
- `Systems/AIModels/AIModelManagerPersistence.cs`
- `Systems/AIModels/CampaignIdentityManager.cs`
- `Systems/AIModels/AIModelPrerequisiteChecker.cs`
- `Systems/AIModels/AIResearchPrerequisiteAdapter.cs`
- `Systems/AIModels/AIStudioAssignmentManager.cs`
- `Systems/AIModels/AIStudioEligibilityValidator.cs`
- `Systems/AIModels/AIStudioModelAssignment.cs`
- `Systems/AIModels/AIStudioWorkCategory.cs`
- `PHASE-7D-Graphics-Strength-Audit.md`

### Compatibility risks to track

- Adding requirements to extension specializations must not make previously valid registrations fail unexpectedly; choose explicit defaults or schema migration rather than hidden assumptions.
- Catalog definitions may evolve after save creation. Version snapshots therefore need schema/catalog identity and stable persisted IDs; current catalog edits must not reinterpret old snapshots silently.
- Existing versions have no technology snapshots. Any consumer that treats missing data as zero, current state, or latest version would conflate unknown history with measured capability.
- Project staging adds state to training transitions and release. It must preserve Phase 6's current atomic weekly accounting and the existing model manager lock/ownership rules.
- Inner schema migration must preserve old model/training/evaluation history and AI Studio exact-version assignments; do not alter the outer payload or add a SaveKey.

## Final verification

- **Existing contracts reusable:** specialization/catalog, model/project ownership and lifecycle, accepted/consumed contribution evidence, atomic weekly progression, evaluation/release validation, immutable version history, exact-version AI Studio assignments, and centralized sidecar persistence.
- **Missing contracts:** technology definitions/catalog, typed requirements/dependencies, model/project technology state, explicit progression events/policy, immutable version snapshot, and schema/legacy handling for technology data.
- **Recommended architecture:** one global specialization-filtered immutable catalog; validated shared binary/progressive definition; model-owned state staged per training project; exact source snapshot inheritance for improvements; immutable snapshot on each release.
- **Persistence impact:** future inner AIModels schema bump from current v6; stage project state and store version snapshots under the existing CampaignIdentityManager SaveKey; v1-v6 versions become explicitly snapshot-unavailable.
- **Compatibility risks:** catalog drift, interpreting missing legacy state, transaction atomicity in training/release, and preserving exact AI Studio pins. No behavior changes are made here.
- **Next task:** implement catalog/domain contracts and tests only after the actual technology semantics are approved; then implement project progression/release snapshots and migration in separate validated steps.
- **Runtime verification:** not performed or claimed.
