# Phase 7D — Graphics AI Model Strength & Effect Calibration Audit

**Status:** Static code audit and design proposal only. No source, persistence schema, or gameplay behavior was changed. The game was not launched; this is not runtime verification.

**Subsequent Phase 7D-H1 update:** Immutable technology-definition and catalog foundations have since been added in `Systems/AIModels/AIModelTechnologyDefinition.cs`, `AIModelTechnologyDependency.cs`, `AIModelTechnologyProgressionType.cs`, and `AIModelTechnologyCatalog.cs`. This foundation does not add model-owned technology state, acquisition/development, strength, snapshots, persistence, or gameplay effects. The audit findings below describe the pre-H1 state and remain applicable to those unimplemented areas.

## Executive summary

The current implementation does **not** contain enough independent, calibrated data to compute a defensible 0–100 model-strength score or a graphics bonus percentage.

The released model version stores a passing evaluation and its training-project lineage, but the default evaluation is one unbounded `quality.score` metric: the weighted average of the employee contribution values consumed by that training project. Research prerequisites are campaign/company research-node completion checks, not model-owned acquired technologies or technology development levels. Training work and weeks are progression gates, not a model-quality measure. Those facts make the current evaluation useful for release eligibility, but not a normalized measure of a graphics model's in-game effect.

The graphics effect also cannot yet be calibrated from static code. Vanilla computes a graphics contribution as part of employee/project work and adds the supplied `float` to `gameScript.points_grafik`. The code establishes no shared normalized range linking model evaluation scores to those points. Consequently, this report proposes a data contract and integration approach, but intentionally does **not** recommend numerical component weights, strength examples with fabricated outputs, or a bonus cap. Those require data and calibration that do not exist in the inspected implementation.

## Scope and evidence

Inspected the Phase 6 model catalog and definitions, model manager, training project/contribution/progression contracts, evaluation service and result model, released-version contract, persistence serializer/parser, AI Studio assignment/eligibility contracts, runtime project resolver, player-company resolver, AI Research work Harmony patches, and the previously captured IL for `characterScript.UpdateWork`, `characterScript.WORK_Game`, and `taskGame.Work(float, int)`.

The IL was inspected from the project's configured `Assembly-CSharp.dll` using reflection-based method-body decoding. No game process, save file, or deployed mod was used.

## Existing implementation findings

### Specializations, research and capabilities

| Data | Actual meaning and type/range | Calculation and persistence | Released-version snapshot? | Strength suitability |
|---|---|---|---|---|
| `RequiredResearchNodeIds` | A list of stable research node IDs; there is no numeric level or partial completion value here. | `AIModelPrerequisiteChecker` asks the research adapter whether every listed node is `Completed`. It gates model-project eligibility. Research state is persisted by the existing AI Research system, not copied into a model. | No. | **No, as currently implemented.** Completion is a binary campaign research prerequisite and is not a model-specific capability acquisition. |
| `RelevantEmployeeSkillWeights` | Per-specialization map of employee skill IDs to positive decimal weights. Catalog validation requires each weight to be `> 0` and `<= 1`; the sum need not equal one. | Used by the contribution processor to form a weighted average of the selected employee skill values. The configured initial graphics specialization uses `s_grafik` with weight `1`. | The specialization is identified by the version; the weights are not copied as an immutable version snapshot. | Potentially useful as a **training input** only. It is not a technology/capability inventory or an independently normalized model-quality measure. |
| Research adapter status | A status enum (`Completed`, `NotCompleted`, `UnknownNode`, `Unavailable`), not a progress percentage. | Adapter maps `ResearchNodeState.Status == Completed` to the prerequisite result; unknown/unavailable fails the prerequisite. | No. | Binary unlocks could become strength inputs only after defining which completed nodes a model actually acquires and what each does. Current prerequisites do not provide that contract. |
| AI model types / future applications | Stable specialization/application identifiers and localization keys, not implemented effects. | Catalog registration validates identifiers and references. Initial applications include graphics, programming, audio, animation and game intelligence. | Specialization ID is copied onto the model/version; application IDs are definition metadata. | No direct strength value. An application label is not evidence of a gameplay effect. |

No model-specific acquired-technology collection, technology level, technology development progress, or effect magnitude was found in the inspected Phase 6 model contracts.

### Training and progression

| Data | Actual meaning and type/range | Calculation and persistence | Released-version snapshot? | Strength suitability |
|---|---|---|---|---|
| `TrainingWorkCompleted` | Decimal accumulated consumed work; constrained to be nonnegative and not exceed the specialization's configured `RequiredWork`. | Weekly progression consumes accepted contributions up to the requirement. Project progress and consumption records are saved. | No direct snapshot. | A completion/progression gate, not a residual quality score. Scoring it separately would overlap with the training data used by evaluation. |
| `CompletedTrainingWeeks` | Nonnegative integer count of fully allocated training weeks. | Incremented when a project receives its weekly compute allocation; project completes only after both required work and minimum weeks are met. | No direct snapshot. | Duration/completion gate only. It does not distinguish a better model from a longer-running project. |
| `TrainingRequirements` | `RequiredWork > 0` decimal and `MinimumWeeks > 0` integer; no global maximum is encoded. Initial catalog values are `1` work unit and `1` week. | Per-specialization configuration. | Not copied into a version snapshot. | The initial values describe release throughput requirements, not model capability. |
| `ComputeRequirements.UnitsPerWeek` | Positive decimal; no global maximum is encoded. Initial catalog value is `1` unit/week. | Each project reserves its full weekly requirement or is skipped; compute gates work throughput and creates no work itself. Base compute capacity is configurable and persisted. | Not copied into a version snapshot. | Resource cost, not model strength. |
| Accepted contribution `SkillSnapshot` | Read-only map of supported skill IDs to nonnegative decimals; no upper bound is imposed by the contribution contract. Initial graphics uses `s_grafik`. | Contribution processor reads the configured employee skill values and calculates `ContributionValue = weightedSkillTotal / totalWeight`. Contribution and snapshot are persisted. | Referenced through the training project's evaluation, but not copied as a distinct immutable version field. | Raw training evidence; not independently calibrated to a 0–100 model-strength scale. |
| `ContributionValue` | Positive decimal, with no configured upper bound. For valid inputs it is the specialization-weighted average of the relevant employee skill values. | Accepted contribution records are consumed deterministically, bounded by the contribution value and project work remaining. Consumption is persisted. | Available indirectly to evaluation provenance and metric calculation; not a version capability snapshot. | The value is not a percentage, normalized score, or technology level. The source skill's numeric range is not bounded by the mod's contribution contract. |
| Compute capacity / weekly work | Positive configured capacity and project work throughput; the manager stages weekly progression atomically. | `ProcessTrainingWeek` allocates compute by stable project ID, consumes eligible accepted contribution work, records work/weeks, and commits the staged state. | No direct version snapshot. | Indicates resources and progress, not resulting model quality. Do not score it in addition to the resulting evaluation metric. |

The contribution processor and progression logic preserve accepted contributions, their source/ownership identities, their skill snapshots, consumed work and project progress. These records can explain how a model was trained, but they do not currently define a separate progression-to-capability function.

### Evaluation and release

| Data | Actual meaning and type/range | Calculation and persistence | Released-version snapshot? | Strength suitability |
|---|---|---|---|---|
| `quality.score` | Nonnegative decimal, with **no upper bound** enforced by the metric/result contracts. | `AIModelContributionSkillMetricProvider` returns the consumed-work-weighted average of `ContributionValue`. Initial specializations configure one criterion of weight `1` and minimum score `50`. | Stored in the evaluation result attached to the training project; the version refers to that result. | A useful, reproducible training-contributor quality metric; not a normalized graphics-effect measure. |
| Criterion `Weight`, `MinimumScore` | Weight must be positive; minimum score nonnegative. Neither has a configured maximum. | Evaluation computes a weighted average across configured criteria, then passes only if every criterion meets its own minimum. | Criteria/results are persisted in the project evaluation. | Thresholding and aggregation rules, not normalization bounds. |
| `OverallResult` | Decimal; result constructor does not constrain it to `[0,100]`. | Weighted average of raw metric values. | Persisted. | Cannot be read as a percentage without an explicit metric normalization contract. |
| `Passed` | Boolean. A project is releasable only with a recorded passing evaluation. | Every criterion must meet its threshold; failed/incomplete evaluations cannot release a version or pass AI Studio version eligibility. | Yes, as part of its evaluation record. | Supports fail-closed eligibility, not strength ranking. A pass flag collapses all passing scores into the same eligibility result. |
| Evaluation schema/provenance | Schema/version strings and a provenance hash identifying the training input records/date. | Evaluation result records metrics, criterion outcomes, owner/model/project/source-version identity, date and provenance. | Yes, via its project/evaluation reference. | Supports interpretation and auditability, but does not define how evaluation metrics map to gameplay contribution. |

Evaluation rejects absent/invalid metrics and invalid training records. A failed evaluation is recorded as failed; it cannot be released. An incomplete evaluation cannot be released. The existing default catalog uses the same `quality.score` criterion and `50` minimum for each initial specialization; this is explicitly provisional configuration, not balance evidence.

### Released versions, assignments and persistence

- `AIModelVersion` is immutable after construction and records model/campaign/company/specialization identity, version identifier/number, project/evaluation identifiers, release date and predecessor metadata. It references its passing `ModelEvaluationResult`.
- Version numbers are sequential identity/provenance (`modelId.version-NNNNNN`); the release code uses the next sequence number. No code treats the number as a quality score.
- `AIModel` appends a released version with `WithReleasedVersion`; it does not mutate prior `AIModelVersion` objects. Improving the model creates a new training project sourced from the current released version.
- Current inner AIModels manager state is version `6`. The manager serializes model versions with their identity/lineage metadata and serializes project evaluations with raw metric/criterion results. It does **not** persist a strength value, capability vector, or strength schema version.
- Version restore reconstructs each immutable version from its released project and evaluation; it validates version identity, predecessor and ownership metadata. No strength is recalculated today.
- `CampaignIdentityManager` remains the sole `AIModels` SaveKey owner. The outer campaign payload is version `2`; it embeds model-manager inner state. AI Studio state is included under that existing inner payload.
- AI Studio assignments persist an exact `VersionId`. Eligibility resolves that exact version, requires matching model/specialization/ownership and a passing evaluation, and does not upgrade the assignment to the latest version. Project validation requires verifiable player ownership and, for active work, in-development status.

This architecture already supports pinning a future strength snapshot to a specific immutable release. It does **not** contain the strength snapshot itself.

## Phase 7A/7B/7D graphics-work integration findings

### Verified vanilla behavior

- `characterScript.UpdateWork()` contains employee/workstation/task/project gates and calls `characterScript.WORK_Game` for game development.
- The inspected direct callers of `WORK_Game` are `UpdateWork` and `WORK_Untersteutzen`. These are distinct vanilla work call paths; an eligible operation must not receive a bonus on both paths for the same underlying `taskGame.Work` call.
- `WORK_Game(roomScript, int)` obtains the room's `taskGame` and its `gameScript`; it determines a work category and calls `taskGame.Work(float, int)` for that category. In the inspected body, graphics dispatch is category `1`, and the graphics contribution dispatch occurs once at that call site when selected. Repeated method invocations are separate vanilla work operations.
- `taskGame.Work(float, int)` calls `FindScripts`, resolves `gS_` if necessary, and for category `1` adds the supplied `float` directly to `gameScript.points_grafik`. The method also spends development points for the work operation. It does not define a normalized contribution range or a model-strength conversion.
- The supplied graphics amount is computed upstream using vanilla state, including employee skill/work result and game/feature conditions. It is not a fixed universal number. The IL includes random factors; a static source audit cannot establish a typical or maximum contribution distribution.
- The existing Phase 5 Harmony work hooks target AI Research scheduling/work methods (`UpdateWork`, `WORK_Forschung`, and `taskForschung.Work`). A graphics hook must not alter those routes, global work speed, or final review scores.

### Safe integration proposal (not implemented)

The narrowest candidate is to alter the `float` only at `taskGame.Work` when all of the following hold:

1. The category argument equals `1`.
2. The call is within a validated `characterScript.WORK_Game` invocation from either supported vanilla caller.
3. The employee/work/project context is verifiably the player's own company and an active in-development project.
4. The AI Studio manager returns a currently valid Graphics assignment, pinned to its exact released `VersionId`, with a passing evaluation and valid strength snapshot.
5. The computed bonus is finite, nonnegative and within a subsequently calibrated cap.

Carry the validated context in a stack-safe per-invocation scope established around `WORK_Game`; close it in a Harmony finalizer so exceptions, early returns, nesting or re-entry cannot leak context. The `taskGame.Work` hook should scale the original contribution (`base * (1 + bonus)`) and otherwise leave the argument and vanilla execution untouched. Do not patch `points_grafik` separately, replay work, or add a fixed amount. Category `1` is the identified graphics path; other category values must remain untouched.

This is a candidate design, not proof of exactly-once behavior in a running game. Before enabling it, implementation tests must verify both caller paths, single scaling per graphics dispatch, nested/exception cleanup, missing-context fallthrough and no change to non-graphics work. Runtime/gameplay validation is still required later.

## Strength formula: feasibility and proposal

### Why a reliable numeric formula is not available now

The implementation has no model-owned technology acquisition/development records and no independent scale for graphics capability. The only default quality metric is a nonnegative, unbounded contribution-skill average. Its passing threshold (`50`) is a release gate, not an upper bound or a normalization maximum. Work completed and duration only establish that training requirements were met. Scoring those again alongside `quality.score` would count overlapping training evidence.

Therefore:

- **Current reliable 0–100 strength score:** not computable.
- **Justified numeric weights:** not derivable from current contracts or observed gameplay.
- **Reliable metric-to-graphics-points conversion or numeric bonus cap:** not derivable from current contracts or static IL.
- **Version number as a substitute:** expressly invalid; it is only an identifier.

### Recommended future formula shape

First define a version-scoped capability vector. For specialization `s`, let `Cᵢ,v` be the validated, normalized development of capability `i` for released version `v`, and let `Eⱼ,v` be the normalized value of an independent, relevant evaluation metric `j` for that same release. A future general form can be:

`Strength(v, s) = clamp(100 * (Σᵢ wᵢ,s * Cᵢ,v + Σⱼ qⱼ,s * Eⱼ,v), 0, 100)`

with nonnegative specialization-specific weights and `Σᵢ wᵢ,s + Σⱼ qⱼ,s = 1`.

This is an **interface/formula shape**, not a calibrated formula. The implementation currently supplies none of the `C` terms, no approved normalization function for `quality.score`, and no evidence for numeric `w`/`q`. Do not assign arbitrary weights to make the equation produce a result.

To make the terms valid:

- Define each technology/capability's identity, acquisition contract, effect, specialization applicability and a development measure with explicit bounds. Represent binary unlocks as binary inputs; represent progressive development only if the underlying system actually records it.
- Normalize an evaluation metric only with a specialization-owned, versioned metric definition containing validated direction and documented bounds/normalizer. A passing threshold alone is insufficient. Invalid, missing, incomplete, failed, stale-schema or irrelevant metrics contribute no guessed value; they make strength unavailable unless the schema explicitly defines a safe neutral contribution.
- Treat consumed training work and weeks as provenance/completion evidence, not extra strength terms, when capability development/evaluation already derives from the same training. If future training independently develops capabilities, score the resulting capability state rather than adding the raw training work a second time.
- Keep weights and metric definitions in immutable/versioned specialization evaluation configuration. Calibrate per specialization using controlled outcomes; do not claim a weight is balanced before such evidence exists.

### Numerical examples requested

The request also prohibits inventing numeric values to fill current data gaps. Producing three model-strength outputs would require inventing capability values, metric ranges, weights and normalization bounds. Those are absent. The following three numerical checks are therefore the only defensible numeric examples from the current implementation; they demonstrate why no strength output follows:

| Verified current value | What the code concludes | What it does **not** establish |
|---|---|---|
| Initial graphics criterion: weight `1`, minimum score `50`; a valid metric of `50` passes that criterion. | Evaluation eligibility is true at the threshold. | A score of `50` is not a 50/100 strength score, and the metric has no declared upper bound. |
| Initial graphics project: `RequiredWork = 1`, `MinimumWeeks = 1`, `UnitsPerWeek = 1`. | These are the current default project completion/resource requirements. | They do not mean strength `1`, 100%, or any particular capability level. |
| Graphics work category is integer `1`; `taskGame.Work` adds its supplied `float` to `points_grafik`. | Category `1` identifies the graphics accumulation path. | The integer category and accumulated points do not provide a model-strength range or a calibrated percentage cap. |

**No numerical strength examples or bonus percentages are recommended.** Reporting any would contradict the no-invented-values restriction and imply calibration unsupported by the repository.

## Graphics bonus formula and calibration

The requested form is appropriate only after both strength and the effect scale are defined:

`FinalGraphicsContribution = BaseGraphicsContribution * (1 + ModelBonus)`

Candidate monotonic mapping:

`ModelBonus = min(BonusCapₛ, CalibratedMappingₛ(Strength / 100))`

`BonusCapₛ` and `CalibratedMappingₛ` must be specialization-specific, versioned, nonnegative and empirically calibrated. Do not select a cap or slope from the current `quality.score` values: those values are in contribution-skill units and do not share documented units with `points_grafik`. The game contribution contains employee/project modifiers and random factors, and static inspection provides no representative distribution or stability target. Thus there is no defensible numeric cap in this audit.

Before deciding the cap/mapping, the implementation/design task needs controlled baseline and treatment measurements over representative graphics tasks, employee skill levels, project/feature states and both vanilla work call paths. Define the allowed gameplay uplift and guardrail first, then fit/validate a monotonic bounded conversion against those measurements. The task expressly defers launching the game, so this report does not pretend those measurements exist.

## Released-version strength snapshot and immutability

### Current support

The immutable `AIModelVersion` contract and exact-version AI Studio assignment are a sound basis: a release is created from a passed evaluation, versions append to history, and assignments store `VersionId`. A later release does not replace a prior version object or redirect an assignment. The manager's current `AIModelVersion` has no strength property; its evaluation reference is not equivalent to a strength snapshot because evaluation normalization and capability rules are currently absent.

### Smallest compatible extension proposal

Once capability and calibration contracts are approved:

1. Compute an immutable `AIModelStrengthSnapshot` atomically during release from the training project's accepted/consumed record, specialization's versioned capability/evaluation schema, and the candidate release's validated inputs.
2. Store the snapshot directly on `AIModelVersion`, including its own calculation-schema/version identity and enough immutable normalized component data to explain the score. Do not compute strength dynamically from the mutable model, current training project, latest release, or version number.
3. Persist that snapshot in each version record under the existing CampaignIdentityManager-owned AIModels payload. Bump the **inner** manager state schema (currently v6) and migrate v1–v6 without rewriting historical model/evaluation data.
4. For pre-extension versions, persist/restore strength as explicitly unavailable/legacy-unknown. Do not infer it from version order, current specialization configuration, or raw historical metrics. Keep assignments and exact VersionIds intact, but fail closed to vanilla graphics contribution (no AI bonus) until an eligible version has a valid snapshot or the user explicitly reassigns to a newly released version.
5. Preserve outer SaveKey ownership, outer envelope and AI Studio assignment shape. No second persistence owner or SaveKey is necessary.

The legacy policy is essential: current saves did not store capability inputs or historical normalizer/version metadata, so deterministic retroactive strength reconstruction cannot be guaranteed.

## Missing contracts/data before implementation

1. Model-owned acquired capability/technology records, with defined binary/progressive semantics and source/provenance.
2. A validated bounded development value for each progressive capability, including when/how it changes during training.
3. A specialization-specific metric registry that declares metric meaning, units, direction, valid bounds/normalization, evaluator schema and compatibility behavior. `quality.score` currently lacks these.
4. Approved rules/weights for capability and evaluation contributions, based on evidence rather than assumed balance.
5. A definition of what strength `0` and `100` mean operationally and what to do when any component is unavailable.
6. Gameplay baseline/treatment measurements establishing model-to-graphics uplift and a maximum acceptable cap.
7. Release-time atomicity/version-snapshot tests and explicit legacy-version behavior.
8. A supported lifecycle/context contract for the graphics hook that covers both `UpdateWork` and `WORK_Untersteutzen` without double application.

## Recommended next implementation task

Do **not** implement the bonus hook yet. The next task should be a domain-contract phase, gated on design decisions:

1. Approve the capability taxonomy and whether/how technology acquisition and development are represented per model.
2. Specify metric definitions and bounded normalization for each specialization; decide whether `quality.score` remains only a release gate or is redesigned as a normalized quality metric.
3. Set up controlled gameplay calibration after the mod is otherwise ready for runtime testing; approve a maximum graphics uplift from observed contribution distributions.
4. Implement immutable strength snapshot calculation and release integration with a new inner AIModels schema version, marking legacy versions unavailable rather than fabricating history.
5. Add domain/persistence tests, then separately implement the narrowly scoped graphics contribution hook and its exactly-once safety tests.
6. Perform runtime validation only when explicitly authorized in the later integrated-mod test phase.

## Tests required before enabling the effect

- Capability acquisition, development bounds, invalid/missing capability and specialization-specific schema tests.
- Evaluation normalization at bounds, just-outside-bounds rejection, failed/incomplete evaluation rejection, unknown metric/schema handling, and proof that training/evaluation evidence is not double-counted.
- Strength formula property tests: finite output in `[0,100]`, monotonicity in a single capability input, stable result for fixed inputs, and independence from version number.
- Release tests proving a snapshot is captured once, subsequent training/configuration does not mutate it, and two releases can have different snapshots while the earlier one remains unchanged.
- Serialization determinism and migration tests for existing inner schemas v1–v6; legacy snapshots unavailable; current AI Studio assignments and exact VersionIds preserved.
- Assignment tests proving V1 remains pinned and uses V1's snapshot after a later version releases; invalid/missing snapshot fails closed without redirecting.
- Harmony/context tests covering category `1` only, both callers, exactly one scaling per vanilla graphics dispatch, multiple distinct work operations, exception/nested-scope cleanup, ownership/project checks, no-assignment fallthrough, and unchanged non-graphics categories.
- Calibration acceptance tests against measured baseline/treatment data, including cap enforcement and proportionality to the original contribution.
- Existing Phase 5 and Phase 6 regression suites, full TestRunner, and both Release builds.

## Files inspected

- `Systems/AIModels/AIModelCatalog.cs`
- `Systems/AIModels/AIModelDefinition.cs`
- `Systems/AIModels/IAIModelSpecialization.cs`
- `Systems/AIModels/AIModelType.cs`
- `Systems/AIModels/AIModelSkillIds.cs`
- `Systems/AIModels/AIModelPrerequisiteChecker.cs`
- `Systems/AIModels/AIResearchPrerequisiteAdapter.cs`
- `Systems/AIModels/AIModelManager.cs`
- `Systems/AIModels/AIModelTrainingProject.cs`
- `Systems/AIModels/TrainingResourceRequirements.cs`
- `Systems/AIModels/ComputeRequirements.cs`
- `Systems/AIModels/AIModelTrainingContribution.cs`
- `Systems/AIModels/AIModelTrainingContributionProcessor.cs`
- `Systems/AIModels/AIModelTrainingProgressionProcessor.cs`
- `Systems/AIModels/AIModelComputeCapacityService.cs`
- `Systems/AIModels/AIModelContributionSkillMetricProvider.cs`
- `Systems/AIModels/AIModelEvaluationService.cs`
- `Systems/AIModels/AIModelEvaluationCriterionDefinition.cs`
- `Systems/AIModels/ModelEvaluationResult.cs`
- `Systems/AIModels/AIModelVersion.cs`
- `Systems/AIModels/AIModel.cs`
- `Systems/AIModels/AIModelManagerPersistence.cs`
- `Systems/AIModels/CampaignIdentityManager.cs`
- `Systems/AIModels/AIStudioAssignmentManager.cs`
- `Systems/AIModels/AIStudioEligibilityValidator.cs`
- `Systems/AIModels/AIStudioModelAssignment.cs`
- `Systems/AIModels/AIStudioWorkCategory.cs`
- `Systems/AIModels/VanillaAIStudioProjectResolver.cs`
- `Systems/AIModels/VanillaPlayerCompanyIdentityResolver.cs`
- `Patches/AIResearch/AIResearchWorkPatches.cs`
- `Plugin.cs`
- Reflection-decoded IL for `characterScript.UpdateWork`, `characterScript.WORK_Game`, and `taskGame.Work(float, int)`.

## Final verification

- Source/persistence changes: **none**.
- Report created: this file.
- Tests/builds: not run; this is a documentation-only static audit.
- In-game/runtime verification: **not performed**.
- Reliable strength formula using current data: **No**.
- Numeric weights, strength outputs and graphics bonus cap: **not supportable without additional contracts and calibration evidence**.
- Released-version snapshot extension: **required** before a strength value can be pinned immutably; existing version identity/assignment contracts otherwise support the design.
