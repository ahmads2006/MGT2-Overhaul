# H6-C2-A10 — AI Technology Capability Feasibility Audit

## Executive summary

This read-only audit checked the six A9 technology candidates against the current mod source, current AI Studio composition, inspected vanilla-game integration points, and the project’s referenced runtime assemblies.

**No candidate is production-ready today.** The mod can represent technology IDs, capability IDs, progression states, exact model-version assignments, and vanilla project identity/status. It does not currently execute any of the six proposed capabilities, accept the required asset/code/audio inputs, produce capability results, or present such results in an AI Studio UI. The currently inspected game-facing resolver reads game/project ownership and lifecycle metadata; it does not expose project source code, textures, materials, audio assets, or a generation/analysis API.

Status results:

| Technology | Status | Summary |
|---|---|---|
| `ai-technology.graphics.texture-synthesis` | `NOT FEASIBLE WITH CURRENT ARCHITECTURE` | No generation/inference service, texture input/output pipeline, or asset integration. |
| `ai-technology.graphics.material-consistency` | `FEASIBLE WITH NEW RUNTIME SERVICE` | A deterministic validator is technically bounded, but requires image/metadata inputs, validation semantics, UI, and version-bound result handling. |
| `ai-technology.programming.code-synthesis` | `NOT FEASIBLE WITH CURRENT ARCHITECTURE` | No code-generation/inference service, code artifact pipeline, or project source interface. |
| `ai-technology.programming.static-analysis` | `FEASIBLE WITH NEW RUNTIME SERVICE` | A bounded deterministic analyzer is possible after supported language/check definitions and code input/result UI are supplied. |
| `ai-technology.audio.sound-synthesis` | `NOT FEASIBLE WITH CURRENT ARCHITECTURE` | No audio generation/inference service, audio artifact pipeline, or verified asset-import interface. |
| `ai-technology.audio.mix-analysis` | `FEASIBLE WITH NEW RUNTIME SERVICE` | A deterministic signal/format validator is technically bounded, but requires a defined audio input format, analyzer, UI, and version-bound result handling. |

`FEASIBLE WITH NEW RUNTIME SERVICE` is not a claim that the service exists or that the technology may be registered now. It means a bounded deterministic implementation path can be described without relying on an unknown game API, provided the missing inputs, contracts, UI, and product semantics are approved and built. There is no `FEASIBLE` result because no existing execution-and-validation path was found.

**Recommended initial technology release scope: none yet.** Keep all six unregistered and do not enable technology effects. If product wishes to continue, prototype material consistency, static analysis, and mix analysis as independently reviewable mod-owned validators. Admit any only after its declared input is available in-game, its deterministic output is visible in an AI Studio workflow, and product approves that the validator is a real model capability. Defer the three synthesis capabilities until an actual generation backend and safe artifact lifecycle exist.

The approved specialization scope remains exactly `ai-model.graphics`, `ai-model.programming`, and `ai-model.audio`; Animation and Game Intelligence remain deferred. Technology count must not affect strength, and released versions must have immutable technology snapshots. The current version model does not yet contain such snapshots.

No code, tests, schemas, migrations, runtime composition, AI Studio behavior, Phase 6 processing, vanilla save data, or game state were modified. No game launch, build, or test run was performed.

## 1. Audit method and status meanings

The audit distinguishes three levels:

1. **Representable in data:** the mod can store an ID, state, assignment, or proposed output schema.
2. **Executable by an implemented runtime service:** production source can perform the operation using actual inputs.
3. **Verifiable gameplay result:** the operation produces a validated, observable, version-attributable result through a supported gameplay/UI path.

Only level 3 is production-ready. A definition, `CapabilityId`, unlocked flag, display name, saved assignment, or hypothetical DTO is not execution or a result.

Statuses:

- `FEASIBLE`: existing source contains the execution and validation path. None qualify.
- `FEASIBLE WITH NEW RUNTIME SERVICE`: source exposes enough surrounding architecture to support a bounded, implementable service, but that service and its integration do not exist.
- `NOT FEASIBLE WITH CURRENT ARCHITECTURE`: a meaningful implementation requires a new generation/artifact integration absent from the current mod and not supported by any verified game API.
- `INSUFFICIENT SOURCE EVIDENCE`: source inspection could not establish the relevant fact. This was not needed for the six results; where a vanilla API was not verified, the report says so rather than assuming it exists.

## 2. Source files and APIs inspected

### AI Models and Studio

- [`AIStudioRuntimeComposition.cs`](../../Systems/AIModels/AIStudioRuntimeComposition.cs) — constructs the project resolver, eligibility validator, workflow support catalog, and assignment manager.
- [`AIStudioAssignmentManager.cs`](../../Systems/AIModels/AIStudioAssignmentManager.cs) — binds projects and adds, replaces, removes, and retrieves model assignments.
- [`AIStudioEligibilityValidator.cs`](../../Systems/AIModels/AIStudioEligibilityValidator.cs) — validates player/campaign/company ownership, project status, workflow support, exact model version, and passing evaluation.
- [`AIStudioWorkCategory.cs`](../../Systems/AIModels/AIStudioWorkCategory.cs) — defines Gameplay, Graphics, Audio, and Technical categories; initial mapping associates Graphics, Programming/Technical, and Audio.
- [`VanillaAIStudioProjectResolver.cs`](../../Systems/AIModels/VanillaAIStudioProjectResolver.cs) — accesses `Main`, `games.arrayGamesScripts`, and `gameScript` ID/status/owner fields to resolve a vanilla project.
- [`AIStudioModelAssignment.cs`](../../Systems/AIModels/AIStudioModelAssignment.cs) and [`AIStudioProjectBinding.cs`](../../Systems/AIModels/AIStudioProjectBinding.cs) — assignment and project identity data.
- [`AIModelVersion.cs`](../../Systems/AIModels/AIModelVersion.cs) — immutable released-version identity and evaluation lineage; no technology snapshot field.
- [`AIModelEvaluationService.cs`](../../Systems/AIModels/AIModelEvaluationService.cs) and [`AIModelContributionSkillMetricProvider.cs`](../../Systems/AIModels/AIModelContributionSkillMetricProvider.cs) — model evaluation based on configured criteria and metrics, not the six AI Studio capabilities.
- [`AIModelTechnologyDefinition.cs`](../../Systems/AIModels/AIModelTechnologyDefinition.cs) — stores `CapabilityId`, specialization applicability, dependencies, progression kind, and maximum level; it does not dispatch capability execution.
- [`AIModelManagerPersistence.cs`](../../Systems/AIModels/AIModelManagerPersistence.cs), [`AIModelManagerPersistenceV7.cs`](../../Systems/AIModels/AIModelManagerPersistenceV7.cs), and [`CampaignIdentityManager.cs`](../../Systems/AIModels/CampaignIdentityManager.cs) — mod-owned model/AI Studio persistence and SaveKey ownership.

### Game/mod integrations and UI

- [`Plugin.cs`](../../Plugin.cs) — production composition; creates AI Studio assignment manager and AI Research UI service, then applies Harmony patches.
- [`AIResearchUIService.cs`](../../Systems/AIResearch/UI/AIResearchUIService.cs) and [`AIResearchUIPatches.cs`](../../Patches/AIResearch/AIResearchUIPatches.cs) — existing custom UI and Harmony entry path for AI Research only.
- [`AIResearchWorkPatches.cs`](../../Patches/AIResearch/AIResearchWorkPatches.cs) — `WORK_Forschung` employee-work integration; handles model-training work and vanilla-equivalent AI Research work, not Studio capability calls.
- [`Mgt2Mod.csproj`](../../Mgt2Mod.csproj) — references BepInEx, Harmony, Unity engine/UI modules, `Assembly-CSharp`, and Newtonsoft.Json; no referenced model-inference, image-generation, code-generation, static-analysis, or audio-analysis package was found.

The repository's `Patches` source was searched for AI Studio/capability integration; no AIStudio execution/UI patch or generator/analyzer call site was found. AI Studio runtime composition produces an assignment manager, not a view or processor.

## 3. Shared verified integration baseline

### What already exists

- Stable model specialization IDs and specialization metadata.
- A typed technology definition with a `CapabilityId` field and binary/progressive state.
- AI Studio project binding and per-workflow model assignment records.
- Project resolution from the vanilla game registry, limited to matching project ID, owner company, and in-development/released/shelved/unverifiable status.
- Eligibility validation against supported workflow, model ownership, exact released `VersionId`, and a recorded passing model evaluation.
- Mod-owned AIModels persistence, including current AI Studio bindings/assignments.
- A custom Unity UI pattern for AI Research, launched through a Harmony patch to the AI Research room button. It is not an AI Studio UI and is not connected to model assignments or outputs.
- Existing production workflow mappings for Graphics→Graphics, Programming→Technical, and Audio→Audio.

### What is absent

- An AI Studio capability request/dispatch API.
- Any code, image, texture, material, or audio asset input contract.
- A model inference/generation runtime or local model implementation.
- An artifact store, import/export/review workflow, or capability result record.
- A deterministic analyzer or its supported input/rule versions.
- An AI Studio UI to initiate capability work or display/review output.
- A connection from capability outputs to a vanilla game project result or gameplay calculation.
- Technology snapshots on released `AIModelVersion` instances.

`VanillaAIStudioProjectResolver` only examines project identity, owner, and lifecycle fields. No inspected API exposes the actual game project's source, asset, or audio contents. The current `AIStudioAssignmentManager` proves the selected exact version is eligible for assignment, but does not execute it.

## 4. Capability-by-capability feasibility

### 4.1 Graphics — `ai-technology.graphics.texture-synthesis`

**Status: `NOT FEASIBLE WITH CURRENT ARCHITECTURE`**

- **Representable in data:** Yes. A technology ID, capability ID, level, and Graphics applicability can be represented.
- **Implemented execution:** No. There is no texture/image generator, inference backend, texture input schema, output artifact type, or candidate-asset pipeline in the inspected source or referenced packages.
- **Verifiable gameplay result:** No. There is no generated texture to inspect, attach to a game asset, or validate through AI Studio.
- **Existing game/mod API:** The verified resolver can identify a vanilla game project and its status/owner only. No texture slot, project asset API, import hook, or visual-generation API was identified.
- **Deterministic validation:** Not defined or available. Image output could be hash/format-validated, but that would not prove it satisfies a visual brief. Palette/format checks would require a generated input and explicit constraints.
- **Exact model-version provenance:** Current assignment validation can identify a `VersionId`; capability requests/results do not exist to carry it. Any future result must bind to immutable `(CampaignId, OwnerCompanyId, AIStudioProjectKey, ModelId, VersionId, TechnologyId, level, technology-snapshot identity, request/input hash)`.
- **UI:** No AI Studio request or artifact-review UI exists. The AI Research UI is room-specific and unrelated.
- **Minimum meaningful output if reconsidered:** An inspectable texture candidate in a declared format, with target asset/brief, provenance, and explicit user accept/reject. A placeholder image, label, or generic random noise does not meet the capability requirement.
- **Required work:** Define a real generation backend and licensing/runtime constraints; typed prompt/target/output contracts; artifact lifecycle; deterministic format/constraint checks; project/version-bound output persistence or safe transient output; and an AI Studio authoring/review integration. Without a real generator, do not register it.

### 4.2 Graphics — `ai-technology.graphics.material-consistency`

**Status: `FEASIBLE WITH NEW RUNTIME SERVICE`**

- **Representable in data:** Yes, including a binary level and a model capability ID.
- **Implemented execution:** No. No image/material metadata extractor or comparison service exists.
- **Verifiable gameplay result:** Possible after new service and UI work. A deterministic report for supplied candidate images is more bounded than texture generation, but nothing currently supplies those images or exposes the report in Studio.
- **Existing game/mod API:** No verified material or texture input API. The project resolver does not expose assets.
- **Minimum new service:** Accept a declared set of image inputs and a versioned constraint profile; extract explicitly supported features (for example file format/dimensions and a formally specified palette-distance metric); return a report identifying each input, measured values, constraint IDs, and pass/fail results. The capability must not claim subjective visual quality.
- **Deterministic validation/failure:** Pin algorithm/check-set version, input hashes, color-space/decoder behavior, rounding, and constraint definitions. Reject unsupported/corrupt formats, missing constraints, empty sets, and mismatched input hashes explicitly. Identical inputs/configuration must produce byte-equivalent canonical results.
- **Exact model-version provenance:** Persist or display result against the project key, exact assigned `ModelId`/`VersionId`, technology ID/level, immutable released technology-snapshot identity, input hashes, and analyzer version. Never use a model's latest version at execution time.
- **UI:** Requires a new AI Studio path to select/provide candidate images or consume a candidate artifact, invoke the version-bound checker, and view/export the report. No current UI does this.
- **Limit:** This is only a candidate for a deterministic verification capability. Product must approve that a concrete image-consistency analyzer is a meaningful AI model capability rather than a generic utility. Do not register it before this and the input workflow are resolved.

### 4.3 Programming — `ai-technology.programming.code-synthesis`

**Status: `NOT FEASIBLE WITH CURRENT ARCHITECTURE`**

- **Representable in data:** Yes. A Programming technology state and capability identifier can be stored.
- **Implemented execution:** No. No code-generation/inference engine, source prompt contract, generated code artifact, project-file API, or sandbox is present in the inspected source/references.
- **Verifiable gameplay result:** No. The vanilla project resolver provides no source tree or code artifact. There is no AI Studio output/review/acceptance surface.
- **Existing game/mod API:** No code-generation API or verified project source interface was found. Programming→Technical is a workflow mapping only.
- **Deterministic validation:** Generated code can be checked for encoding, file/path safety, declared-language syntax, and manifest consistency only after an output exists. These checks do not prove semantic correctness, compilation, tests, or game compatibility.
- **Exact model-version provenance:** Current assignments store exact `VersionId`, but no generated result captures that assignment. Future code artifacts must bind to project, model/version/snapshot, request/input hash, generator version, and output-file hashes; stale assignments must fail closed.
- **UI:** Requires a new Technical workflow editor/input, code candidate display/diff, explicit acceptance/export, and failure reporting.
- **Minimum meaningful output if reconsidered:** A structured, inspectable multi-file code candidate with provenance and clear non-execution status. A fixed template or placeholder source file would not satisfy synthesis.
- **Required work:** Provide an actual safe generation backend, file/manifest/path policy, project integration, output review, syntax/validation service, and immutable version-bound result record. Without the generator and code input/output pipeline, defer all levels.

### 4.4 Programming — `ai-technology.programming.static-analysis`

**Status: `FEASIBLE WITH NEW RUNTIME SERVICE`**

- **Representable in data:** Yes, as a binary capability; current contracts can represent a capability ID, but no analyzer is dispatched by it.
- **Implemented execution:** No. No static analyzer, parser/rule catalog, code candidate input, or report contract exists.
- **Verifiable gameplay result:** Possible after a bounded analyzer and new AI Studio input/report UI. It is not currently available.
- **Existing game/mod API:** No source-code input from the vanilla project is verified. Code must be supplied as an explicit mod-owned candidate rather than inferred from `gameScript`.
- **Minimum new service:** Analyze a narrowly approved language/subset and versioned set of rules; return deterministic findings with rule ID, file/line/column, category/severity, and explanation. Findings are advisory and must not claim compilation, executed tests, security certification, or defect-free code.
- **Deterministic validation/failure:** Pin parser, language subset, rule-set, and analyzer versions; bind report to candidate content hash; canonicalize ordering. Reject unsupported syntax/language, size/encoding limits, malformed manifests, and unavailable rules explicitly. Never return a success-shaped empty report after parse failure.
- **Exact model-version provenance:** Report must carry the exact `AIStudioProjectKey`, assigned `ModelId` and `VersionId`, technology ID/level and snapshot identity, candidate hash, and analyzer/rule-set versions.
- **UI:** Requires a way to submit/open candidate code, select a supported language, run analysis on the exact assigned version, inspect findings, and distinguish “no findings” from “analysis failed.” No such AI Studio UI exists.
- **Limit:** Product must approve that a bounded deterministic analyzer constitutes the model capability. Scope languages/rules before implementation; do not imply this is general AI reasoning.

### 4.5 Audio — `ai-technology.audio.sound-synthesis`

**Status: `NOT FEASIBLE WITH CURRENT ARCHITECTURE`**

- **Representable in data:** Yes, as an Audio capability and progressive levels.
- **Implemented execution:** No. No sound generator, inference runtime, audio brief/constraint input, generated asset contract, or game audio import path exists in source or referenced packages.
- **Verifiable gameplay result:** No. The vanilla project resolver does not expose audio tracks/assets, and Studio has no candidate preview or acceptance UI.
- **Existing game/mod API:** Audio workflow support is a category mapping only. No verified sound-generation or audio-asset mutation API was identified.
- **Deterministic validation:** File format, duration, sample rate, and loop-point checks are possible only if a candidate exists and the supported formats/semantics are specified. These do not prove stylistic quality or usefulness.
- **Exact model-version provenance:** Assignments can identify exact versions but no sound request/result exists. A future result must bind to project, exact assigned model/version/snapshot, request hash, generator version, and output hash.
- **UI:** Requires a new Audio workflow to provide a bounded brief, preview/play candidates, review metadata, and explicitly accept/export a result. No such UI exists.
- **Minimum meaningful output if reconsidered:** A playable, inspectable audio-cue asset with declared format/duration/loop metadata and provenance. A label, silent/placeholder file, or random tone does not meet the capability requirement.
- **Required work:** Add a real synthesis backend, supported format and resource constraints, artifact storage/preview/review, deterministic validation, and exact-version result recording. Otherwise defer.

### 4.6 Audio — `ai-technology.audio.mix-analysis`

**Status: `FEASIBLE WITH NEW RUNTIME SERVICE`**

- **Representable in data:** Yes, including a binary capability.
- **Implemented execution:** No. No audio decoder/analyzer or input asset pathway exists.
- **Verifiable gameplay result:** Possible after a defined supported input format, deterministic measurements, and a new AI Studio report UI. It is not currently available.
- **Existing game/mod API:** Audio category mapping exists; no verified project audio asset access or analysis API was found.
- **Minimum new service:** Accept an explicitly supplied audio candidate in an approved format; measure only approved objective fields (for example duration, channel count, sample rate, peak/RMS under a pinned definition); report measurements and constraint violations. Avoid subjective “mix quality” scores without a calibrated method.
- **Deterministic validation/failure:** Pin decoder and metric versions, sample conversion, channel handling, windowing, rounding, and input hash. Reject malformed, unsupported, oversized, or non-finite data; report decoder/analysis failures rather than zero values. Identical candidate/configuration must produce canonical identical results.
- **Exact model-version provenance:** Bind report to exact project, assigned model/version, snapshot identity, technology ID/level, input hash, analyzer version, and constraint-set version.
- **UI:** Requires input selection or candidate-artifact binding, invocation, report visualization, and failure state. No AI Studio UI exists.
- **Limit:** This is an objective audio validation/reporting capability, not generation or subjective mixing improvement. Product must approve that it qualifies as a model capability. No technology registration until the contract and input workflow are approved.

## 5. Existing reusable game/mod integration points

1. **Exact version assignment validation:** `AIStudioEligibilityValidator` checks the exact requested version ID and passing evaluation. Reuse this guard for any future execution request; do not fall back to `CurrentVersionNumber`.
2. **Project identity/status:** `VanillaAIStudioProjectResolver` can provide project ID, owner and lifecycle status. It is suitable for validating binding context, not project contents or media assets.
3. **Workflow categories:** existing Graphics, Technical, and Audio mappings align with the approved specializations. These mappings establish routing categories only; they do not prove any workflow is executable.
4. **Mod-owned SaveKey:** `CampaignIdentityManager` owns `AIModels` data, including current AI Studio assignments. If future outputs need persistence, add versioned mod-owned records through the established persistence owner; do not write into vanilla game save objects. Binary media storage and retention are separate unresolved design issues.
5. **Harmony/UI infrastructure:** the AI Research UI demonstrates a custom Unity UI and Harmony entry pattern. It is not a reusable AI Studio feature surface as-is; it is tied to the AI Research room and the `BUTTON_Forschung` entry point. Reusing that route would be misleading and would not satisfy the existing AI Studio workflow requirement.
6. **Model release path:** model versions are created after passing evaluation and appended to model history. This is the natural future location to atomically snapshot technology state, but no such snapshot exists today.

No inspected game API can be named as a capability generator, analyzer, asset import service, source-code provider, or Studio result renderer.

## 6. Cross-cutting requirements for any future feasible capability

### Exact model-version provenance

Every request and result must be bound to the exact assignment at execution start:

`CampaignId + OwnerCompanyId + AIStudioProjectKey + WorkCategory + ModelId + VersionId + TechnologyId + acquired level + released-version technology snapshot identity`

Also bind the input/artifact content hash, capability service version, and validator/configuration version. Revalidate the assignment and project identity before committing/presenting the result. If the assignment changes during execution, preserve the old request's provenance and do not publish it as the new assignment's output. Do not resolve model strength or capability from the current mutable model state after the request begins.

Because `AIModelVersion` presently has no technology snapshot, the snapshot contract from approved A9 must precede any production capability execution. Legacy versions without a verified snapshot must remain unavailable for technology-gated capabilities; current project technology state cannot be used to backfill them.

### Deterministic validation and errors

- Pin the implementation and rule/configuration version for each result.
- Hash exact inputs and bind results to those hashes.
- Canonicalize result ordering/serialization.
- Reject unsupported input or stale identity explicitly.
- Distinguish “valid analysis with no findings” from parse/decoder/runner failure.
- Never convert unavailable input, parser exceptions, or timeouts into a successful empty result.
- Keep any capability output advisory and user-reviewed until a distinct, approved game-effect integration exists.

### UI and gameplay-effect boundary

The current AI Studio runtime does not include UI. A real result requires an in-game initiation path, input binding, progress/failure reporting where needed, result display, and review/acceptance behavior. A saved assignment or an unlocked technology icon alone is not a result.

If a generated asset is to alter a game project, identify a supported mutation/import API and rollback behavior first. None was verified. Do not patch arbitrary `gameScript` fields or write content into vanilla save data. If a capability only provides a report, the report itself must be a clearly presented, repeatable output and product must approve it as the technology's actual capability; do not claim a game score or quality improvement.

### Strength and immutable snapshots

No technology may directly add generic strength, evaluation score, or quality percentage. Any future evaluator interaction needs separately approved, measurable criteria. At release, capture the exact technology IDs and levels on that version; a subsequent technology change affects only a later version/project snapshot. The current `AIModelVersion` lacks this field, so this is a hard prerequisite rather than existing behavior.

## 7. Recommended initial release scope

### Current release

**Register and activate none of the six technologies.** None presently satisfies the production-ready rule of implemented execution plus deterministic validation plus observable Studio result.

This does not change the approved specialization scope. Graphics, Programming, and Audio remain the only specializations considered for the initial technology effort; Animation and Game Intelligence stay deferred.

### Next feasibility prototypes

If product approves bounded deterministic analysis as a genuine model capability, investigate these independently, in this order:

1. **Mix analysis:** choose one supported audio format and objective measurements; prototype input-to-report determinism. The report must be shown in a new Audio Studio surface and tied to the exact released version.
2. **Static analysis:** choose one language and a small explicit rule set; prototype a candidate-code-to-findings report. Do not claim general correctness or security analysis.
3. **Material consistency:** first choose how image candidates enter AI Studio and define exact image features/constraints; then prototype repeatable comparison. Do not claim subjective visual consistency.

These are candidates for **new-service feasibility work**, not approved production technologies. Before any becomes registered: ship its input/output contract, runtime service, AI Studio view, failure behavior, result persistence decision, and tests; approve the capability semantics; and implement immutable release snapshots. A binary capability should be preferred initially unless a demonstrably meaningful progressive contract is approved.

Defer texture synthesis, code synthesis, and sound synthesis until a real generation backend, safe output lifecycle, and Studio review/import boundary exist. Do not substitute templates, random noise, fixed tones, fake artifacts, or generic numerical bonuses.

## 8. Dependency-ordered implementation recommendation

### Step 1 — Product capability decision

- Choose whether deterministic material/code/audio analysis outputs satisfy the “real model capability” constraint.
- Define the one or more prototype outputs, input ownership, supported formats/languages, and whether reports alone are meaningful gameplay results.
- Keep any rejected capability deferred. No definitions or policies registered.

### Step 2 — AI Studio input/output and UI contract

- Specify an actual user path for supplying/referencing input, invoking the exact assigned model version, seeing failures/results, and accepting/exporting any artifact.
- Confirm supported vanilla project fields/APIs before proposing in-game mutation. Keep output mod-owned if no vanilla import API is verified.
- Avoid reuse of the AI Research room/button as an assumed Studio surface.

### Step 3 — One bounded analyzer prototype

- Implement one deterministic service only after Steps 1–2. Pin format/rules/algorithm version, input hash and result schema.
- Prove exact no-finding vs failure distinction and canonical repeatability.
- Do not add a generic capability framework until a second concrete use case warrants it.

### Step 4 — Version identity and snapshot dependency

- Add approved immutable technology snapshots to released versions and persistence; enforce strict legacy-unavailable behavior.
- Bind AI Studio requests/results to exact assigned `VersionId` and that version's snapshot identity.
- Preserve `CampaignIdentityManager` SaveKey ownership; do not modify vanilla save data.

### Step 5 — Integrate and validate one capability end-to-end

- Connect the approved input UI, exact-version execution guard, deterministic service, result display/review, and mod-owned persistence as applicable.
- Tests must cover successful output, deterministic replay, invalid/unsupported input, stale project/assignment/version, missing technology, snapshot immutability, persistence/migration, and failure without partial output publication.
- Only after this vertical slice is verified should its technology definition/policy be registered. Do not register unsupported candidates to make the catalog nonempty.

### Step 6 — Reassess synthesis separately

- Treat each synthesis capability as its own backend feasibility decision. Require a real generator, artifact type, preview, output validation, and project integration decision. Do not infer that analyzer infrastructure can generate media/code.

## 9. Unresolved blockers

1. Whether deterministic analysis services are acceptable as actual AI model capabilities rather than generic utilities.
2. Which input artifacts AI Studio can supply; current vanilla project resolution exposes no code/media content.
3. Whether reports alone satisfy the product's observable gameplay effect, or whether accepted outputs must alter a game project.
4. No verified vanilla project mutation/import API for textures, code, or audio. Do not change vanilla save data absent a verified supported integration.
5. No AI Studio UI/entry point for requesting, previewing, reviewing, or presenting results.
6. No runtime execution services, artifact records, or persistence lifecycle for capability outputs.
7. No immutable technology snapshot on `AIModelVersion`; exact capability provenance cannot yet be established at release.
8. For static analysis: supported language, syntax coverage, and rule definitions.
9. For material consistency: image input format, feature extraction, constraint semantics, and repeatability.
10. For mix analysis: supported audio format, decoder, metric definitions, and expected UI.
11. For synthesis: no generation/inference backend, prompt/constraint model, artifact storage, resource policy, preview, or import path.
12. No approved progression thresholds/policies; these are independent blockers to technology acquisition and do not make a capability executable.

## 10. Final verdict

**NOT READY**

No technology currently has the required combination of implemented execution, deterministic validation, and observable AI Studio result. The three analysis candidates may be pursued as bounded new-service prototypes, subject to product approval and new input/UI contracts; they are not ready for production registration. The three synthesis candidates require a generation and artifact integration absent from the current architecture and must be deferred.

The exact next blocker is not a catalog definition: it is approval and implementation of one end-to-end capability boundary—real input, exact released-version provenance including the technology snapshot, runtime execution, deterministic result, and AI Studio presentation/review. Until at least one such vertical slice exists and is verified, keep the production technology catalog/policies unregistered and leave vanilla project/save behavior unchanged.

## Scope confirmation

This report is based on source and project-reference inspection only. No capability behavior was tested in-game; no API not present in inspected source is claimed to exist. No code, tests, schema, persistence, runtime composition, or gameplay behavior was modified.
