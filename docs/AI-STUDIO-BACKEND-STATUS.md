# AI Studio Backend Status

## 1. Executive Summary

**Current verdict: AI Studio has a connected assignment-and-persistence foundation, but no capability execution backend and no player-facing AI Studio workflow. It is not complete or playable as a capability system.**

### Verified facts

- Production startup calls `AIStudioRuntimeComposition.Create`, which creates a vanilla project resolver, eligibility validator, workflow-support catalog, and `AIStudioAssignmentManager`. The manager is attached to `CampaignIdentityManager`.
- The manager can bind a player-owned in-development vanilla game and pin an exact released AI Model version to a supported workflow. Validation checks model ownership, specialization/workflow match, exact version identity, and a passing recorded evaluation.
- Assignments are persisted as a nested AI Studio payload under the existing `AIModels` SaveKey. AIModels persistence remains schema v8; the nested AI Studio payload is now schema v2, with backward-compatible v1 restoration.
- Released `AIModelVersion` objects now carry immutable technology snapshots. Versions loaded from pre-v8 model data are marked `LegacyUnavailable`; they are not backfilled from current technology state.
- The production model manager is constructed without an `AIModelTechnologyCatalog` provider. The inspected production composition does not register technology definitions or progression policies. The existing technology contracts therefore do not establish a player-facing technology acquisition path.
- No production capability registry/dispatcher, input contract, analyzer/generator, execution record, artifact store, AI Studio UI, or call site consuming assignments was found.
- The project resolver reads game/project identity, owner, and lifecycle fields. It does not expose code, graphics, materials, audio, or a supported project-content mutation/import API.

### Overall recommendation

Do not register or enable any of the six candidate technologies yet. The lifecycle restore hazard is now addressed; next approve one bounded capability and its real input source. If product accepts a report-only capability, a narrow deterministic analyzer is the least risky vertical-slice direction; it must not be presented as generative AI or general-purpose intelligence. A separate UI phase remains necessary before a backend service becomes a player-usable gameplay feature.

### Evidence labels used below

- **FACT** — directly supported by inspected source, call sites, or tests.
- **ASSESSMENT** — conclusion from those facts; not an in-game result.
- **RECOMMENDATION** — proposed work, not implemented.
- **UNKNOWN / PRODUCT DECISION** — the inspected source does not establish the answer.

## 2. Current AI Studio Backend Status

| Area | Status | Evidence-based summary |
|---|---|---|
| Production composition | Implemented and connected | `Plugin.Awake` constructs AI Studio through `AIStudioRuntimeComposition.Create`. |
| Vanilla project identity | Implemented and connected | Resolver identifies a project and verifies player ownership/status; no project contents are returned. |
| Project binding | Implemented and connected to campaign persistence | Binding is scoped by campaign, owner company, and vanilla game ID; it can only be created for an in-development project. |
| Exact model-version assignment | Implemented and connected to campaign persistence | Assignment pins `ModelId`, `VersionId`, specialization, workflow, and revision. |
| Lifecycle-safe binding restoration | Implemented | Released/shelved bindings restore as inactive history; exact assignments remain readable through a historical-only query. |
| Eligibility | Implemented | Checks project ownership/status, workflow support, model ownership, exact released version, and passing evaluation. |
| Technology snapshot on released version | Implemented in model domain and v8 persistence | Snapshot states are immutable; pre-v8 versions restore as `LegacyUnavailable`. |
| Technology progression in production | Not established | Technology catalogs, state/objective contracts, and policy interfaces exist, but production composition does not supply a technology catalog or register progression policies. |
| Capability registration/execution | Absent | `CapabilityId` is metadata on a technology definition; no runtime dispatch or execution consumer was found. |
| Inputs, outputs, artifacts, and execution history | Absent | No capability request/result/artifact persistence contracts were found. |
| UI | Absent for AI Studio | Production composition creates no AI Studio view or entry point. The AI Research UI is a separate system. |
| Vanilla gameplay effect | Unverified / absent in inspected path | No safe API applying AI Studio results to an actual game project was identified. |
| In-game verification | None established by this audit | No game launch or Unity/Harmony integration testing was performed. |

### Reachability distinction

`Plugin.AIStudioAssignments` exposes the composed manager, so internal code can reach the assignment API. However, the production call-site search found no caller of `BindProject`, `AssignModel`, `ReplaceAssignment`, or assignment retrieval outside their definitions and tests. The object being reachable is not evidence that a player can use it.

## 3. Architecture and Component Relationships

### Current production composition

```mermaid
flowchart TD
    P[Plugin.Awake] --> CM[CampaignIdentityManager<br/>SaveKey: AIModels]
    P --> MM[AIModelManager]
    P --> RC[AIModelCatalog]
    P --> AC[AIStudioRuntimeComposition.Create]
    AC --> VR[VanillaAIStudioProjectResolver]
    AC --> EV[AIStudioEligibilityValidator]
    AC --> WC[AIStudioWorkflowSupportCatalog]
    AC --> AM[AIStudioAssignmentManager]
    AM --> CM
    CM --> MP[AIModelManager persistence v8]
    MP --> ASP[Nested AI Studio payload v2]
    MM --> MP
    AM -. no execution consumer found .-> X[Capability runtime absent]
    AM -. no player UI caller found .-> Y[AI Studio UI absent]
```

### Component facts

| Component | Responsibility and important interfaces | Inputs/outputs and dependencies | Production status / coverage |
|---|---|---|---|
| `AIStudioRuntimeComposition` | `Create(...)` wires the resolver, validator, workflow catalog, and assignment manager; attaches the manager to campaign identity. | Requires campaign identity, player-company context provider, AI model manager, and model catalog. Returns `Assignments` and `ProjectResolver`. | Called by `Plugin.Awake`; covered by `AIStudioRuntimeCompositionTests`. It does not compose an execution service or UI. |
| `VanillaAIStudioProjectResolver` | Implements `IAIStudioProjectResolver.Resolve(int)` using the vanilla `Main` object, game registry, and `gameScript` entries. | Returns project ID, nullable owner ID, and lifecycle status. | Selected by production composition. No dedicated in-game verification was performed. |
| `AIStudioEligibilityValidator` | `TryValidateProject` and `TryValidateModelVersion` enforce current identity/status and exact version eligibility. | Depends on player context, project resolver, AI model manager, and workflow catalog. | Used by assignment operations and restoration; local tests use test resolvers rather than live vanilla projects. |
| `AIStudioAssignmentManager` | `BindProject`, `AssignModel`, `ReplaceAssignment`, `RemoveAssignment`, active assignment queries, `GetHistoricalAssignmentsForProject`, and `GetProjectBinding`. Internal capture/stage/prepare/publish methods support persistence. | Holds project bindings, assignments, and an assignment sequence; validates through the eligibility validator. | Attached to campaign identity and exposed on `Plugin`; assignment and persistence tests cover its domain behavior. No production UI or execution caller found. |
| `AIStudioWorkflowSupportCatalog` | `CreateInitial` maps registered specializations to workflow categories. The initial mapping is Graphics→Graphics, Programming→Technical, Audio→Audio. | Uses the model catalog; support is a category mapping, not a capability implementation. | Created in production composition; covered indirectly by assignment tests. |
| `AIStudioModelAssignment` / `AIStudioProjectBinding` | Immutable assignment and binding data contracts. Assignment stores campaign/company/game identity, exact model/version, specialization, workflow, and revision. Binding retains the original in-development snapshot and a separate active latch. | Used by the assignment manager and nested persistence. | Implemented and persisted; no execution record or result reference is present. |
| `AIModelVersion` | Immutable released model-version identity, evaluation lineage, release date, predecessor, and `TechnologySnapshot`. | Created by AI model release logic and serialized by AIModels persistence. | Production model domain; version pinning and persistence are covered by AI Model tests. It has no execution/result link. |
| `AIModelTechnologyDefinition` / technology contracts | Represent IDs, capability IDs, applicable specializations, dependencies, progression type/level limits, state, objectives, and policies. | Require a catalog and policy registry to validate and progress actual technology. | Contracts exist. No production definitions or policy registration were found in `Plugin` composition. |
| `CampaignIdentityManager` | Owns campaign identity and the `AIModels` persistence boundary; stages AI Model and AI Studio data together and publishes both atomically under their locks. | Coordinates the AI Model manager and attached Studio assignment manager. | Registered as a persistent system in production; covered by local model/Studio persistence tests. |
| `AIModelManagerPersistence` | Serializes AI Model state as schema v8, including version snapshots and a nested AI Studio payload. | Delegates nested Studio serialization/restoration to `AIStudioAssignmentManager`. | Production persistence path; local tests cover round-trip and legacy migrations. |

## 4. Existing Assignment and Eligibility System

### Project binding

**FACT:** `BindProject` requires a valid player campaign/company context and a vanilla project verified as player-owned and `InDevelopment`. The binding key is `(CampaignId, OwnerCompanyId, VanillaGameId)`. Duplicate bindings are rejected.

### Model assignment

**FACT:** `AssignModel` and `ReplaceAssignment` require an existing binding and an in-development project. Each assignment pins an exact `ModelId` and `VersionId`; replacing an assignment increments its revision and allocates a new assignment ID. The validator rejects unsupported workflow/specialization pairs, foreign models, missing or unreleased versions, and versions without a matching recorded passing evaluation.

**FACT:** The validator does not silently upgrade an assignment to the model’s newest version. Tests cover a pinned older version while a newer version is present.

**LIMIT:** These operations only create/read assignment records. They do not consume employee work, invoke a model, obtain project source/assets, produce a result, or change a vanilla project.

**LIMIT:** There is no `UnbindProject` operation. `RemoveAssignment` removes a workflow assignment but does not remove its project binding; the retained binding and assignments remain available as history after a verified lifecycle transition.

### Coverage

`AIStudioAssignmentTests` cover project identity/status rejection, binding, workflow mapping, model ownership, exact released-version checks, replacement, and pinned versions. `AIStudioPersistenceTests` cover nested serialization, deterministic payloads, legacy model migrations, exact version restoration, and atomic rejection. `AIStudioRuntimeCompositionTests` cover production resolver selection, shared manager attachment, and single `AIModels` persistence ownership.

## 5. Capability Execution Status

No usable execution path was found for any candidate. The existing technology contracts establish that capability IDs can be represented; they do not establish execution.

| Required execution component | Current finding |
|---|---|
| Capability registry/catalog | No production capability registry or dispatch table found. `AIModelTechnologyDefinition.CapabilityId` is data only. |
| Request/input contract | No Studio execution request or code/image/audio input contract found. The vanilla resolver returns identity/status only. |
| Input provenance and validation | No content hashes, input ownership checks, format validation, or provenance checks for capability inputs found. |
| Exact model/snapshot validation | Assignment validation pins an exact version and evaluation, but no capability service consumes that assignment or checks snapshot availability/levels. |
| Runtime service | No generator, static analyzer, material analyzer, audio decoder/analyzer, or model-inference service found. |
| Scheduling/lifecycle | No execution scheduler, queue, job status, cancellation, or retry contract found. |
| Result/artifact model | No capability result, artifact reference, preview, or acceptance contract found. |
| Failure classification | Assignment/restoration errors are classified; there is no capability execution failure model distinguishing invalid input, unsupported format, service failure, cancellation, or valid empty findings. |
| Execution history | No execution record or history is persisted. Assignments are not execution records. |
| Presentation/game effect | No AI Studio UI presents results, and no verified safe integration applies a result to a vanilla game project. |

### Minimum service shape for a first vertical slice

**RECOMMENDATION:** Do not create a broad generic capability framework before a concrete second use case exists. For the first capability, define only:

1. A typed, bounded input contract with an explicit input identity/content hash.
2. A gate that resolves the assignment’s exact model version and checks its immutable snapshot and required technology level.
3. One deterministic service with a versioned algorithm/rule set.
4. A typed result and explicit failure classification. “No findings” must be distinct from parse/decoder/service failure.
5. A small execution record carrying exact provenance and canonical result data.
6. A mod-owned persistence path that does not mutate vanilla save data.

For short deterministic analyzers, synchronous invocation may be sufficient. A scheduler, cancellation, and retry semantics should be added only if the selected operation needs long-running work; generation must not be simulated by a placeholder synchronous method.

## 6. Model Version and Technology Snapshot Integration

### Implemented provenance

**FACT:** `AIModelVersion` has a `TechnologySnapshot` property. `AIModelTechnologySnapshot` is immutable: it copies the state dictionary and exposes it through a read-only wrapper. Captured state contains technology IDs and their acquired/development-level state.

**FACT:** `AIModelManagerPersistence` writes snapshot availability and sorted technology states. For model schema versions below 8, parsing returns `AIModelTechnologySnapshot.LegacyUnavailable`, not fabricated state. The snapshot contract distinguishes `Captured` (which can be empty) from `LegacyUnavailable`.

**FACT:** The release path captures a technology project's complete candidate state when one exists. Without one, initial development releases an empty captured snapshot; an improvement carries the exact source version snapshot forward.

### Production limitation

**FACT:** `Plugin.Awake` constructs `AIModelManager` without the optional technology-catalog provider. The inspected production composition does not construct an `AIModelTechnologyCatalog`, register definitions, or register progression policies. Current released versions therefore do not gain usable capability levels through an established production progression path.

**FACT:** The snapshot has no explicit catalog/schema version or snapshot hash. Exact release-version identity exists, but a capability execution record cannot currently point to a dedicated snapshot ID.

### Requirements for capability provenance

**RECOMMENDATION:** Every execution request/result should preserve, at minimum:

`CampaignId + OwnerCompanyId + AIStudioProjectKey + workflow + assignment ID/revision + ModelId + exact VersionId + TechnologyId/required level + snapshot availability and canonical snapshot identity + input hash + service/rule-set version`

- Never resolve `CurrentVersionNumber` at execution time when the assignment already pins a `VersionId`.
- Reject a legacy `LegacyUnavailable` snapshot for technology-gated execution.
- Do not infer a missing technology level from the current model/project progression state.
- Either persist the relevant immutable snapshot values with the execution record or define a canonical digest over sorted technology IDs/levels and a catalog schema/version. The current model has no digest.
- If an assignment changes while an asynchronous operation is running, retain the original request provenance and do not publish the result as if it came from the replacement assignment.

## 7. Persistence and Recovery Requirements

### Current persistence structure

```mermaid
flowchart LR
    SM[SaveManager] --> ENV[Atomic sidecar envelope]
    ENV --> CI[CampaignIdentityManager<br/>SaveKey AIModels]
    CI --> M[AI Model state<br/>schema v8]
    CI --> ST[AI Studio sub-payload<br/>schema v2]
    M --> VER[Released versions + snapshots]
    ST --> B[Project bindings]
    ST --> A[Exact-version assignments]
```

**FACT:** `CampaignIdentityManager` is the persistence owner for the combined model/Studio state. It stages both portions and publishes prepared model and assignment-manager state together. `AIStudioAssignmentManager` itself is not a separately registered SaveKey.

**FACT:** `SaveManager` collects registered systems into an envelope and writes that envelope atomically. During load it resets systems, then dispatches each SaveKey’s data to its system sequentially. There is no cross-system staged transaction covering separate SaveKeys.

### Lifecycle-safe restoration behavior

**ROOT CAUSE (pre-fix):** Bindings are created with the historical `ProjectStatusSnapshot == InDevelopment`. The old `TryStageRestore` also required the current vanilla project to be in development. A later `Released` or `Shelved` status was therefore treated as corrupt binding data, even though the campaign/company/game identity and saved assignments were valid.

**IMPLEMENTED:** `AIStudioProjectBinding` now carries a separate `IsActive` latch while retaining the original `ProjectStatusSnapshot`. The nested AI Studio payload is schema v2 and serializes that latch. Restoration still verifies the live project and owner identity, but allows a verified `Released` or `Shelved` status and restores the binding as inactive. Assignments are retained and their exact model/version references are still validated.

**ACTIVE-USE GUARD:** `AssignModel`, `ReplaceAssignment`, `GetAssignment`, `GetAssignmentsForProject`, and `RemoveAssignment` require an in-development project and an active binding. A released/shelved status observed by restore, a manager operation, or save-time lifecycle refresh latches the binding inactive. Returning the vanilla project to development does not reactivate it. `GetHistoricalAssignmentsForProject` remains available for reading the exact saved assignments; it is not an active-project lookup.

**PERSISTENCE COMPATIBILITY:** Schema v1 bindings have no active latch. On v1 restore, the manager derives only the current verified lifecycle: `InDevelopment` remains active; `Released` or `Shelved` becomes inactive. The original bind-time status remains `InDevelopment`; no historical release/shelving date or status is fabricated. Serialization emits schema v2. The outer AIModels schema remains v8.

**ATOMICITY:** Invalid campaign/company identities, missing or unverifiable projects, malformed binding/assignment data, duplicate identities, and invalid model/version references continue to fail restoration. `AIModelManager.TryStageLoad` still rejects the combined model/Studio candidate on those genuine integrity failures, and `CampaignIdentityManager` still publishes the two states atomically. A valid release/shelving transition no longer rejects the AIModels payload.

**REMAINING LIMIT:** Lifecycle is latched when restore, an assignment-manager operation, or save-time refresh observes `Released`/`Shelved`. There is no separate vanilla lifecycle event subscription; a transition that occurs and reverses entirely between observations cannot be recorded by this binding manager.

### Recommended execution persistence

- Keep exact model-version/snapshot facts in AIModels persistence, where released version history already lives.
- For the first small report-only capability, place execution manifests and compact canonical results in the existing nested AI Studio state and version that nested schema (currently v2). The AIModels outer format remains v8; coordinate any shape changes with its deserializer rather than relying on unknown-field tolerance.
- Store binary/generated artifacts outside the model-version snapshot and reference them from mod-owned records by stable ID and content hash. Use atomic writes, size/format bounds, and a clear cleanup policy. Do not write to vanilla save data.
- For a static analyzer, decide whether input content must be embedded for reproducibility or whether a durable mod-owned input reference plus hash is sufficient. A hash alone verifies identity but cannot reproduce a missing input.
- Record execution ID, project/workflow identity, assignment revision, exact model/version, technology snapshot identity, capability/service/rule-set version, input hash/reference, terminal status, failure category, and canonical result metadata.
- Define idempotency explicitly (for example, whether the same assignment revision + input hash + analyzer version reuses a prior result or creates a new history entry). Do not silently duplicate execution records.
- Keep execution-history persistence in the existing combined SaveKey for the first slice unless a separate subsystem is justified. If split later, add explicit load-order/cross-system recovery coordination; `SaveManager` currently dispatches different SaveKeys sequentially rather than atomically staging them together.

## 8. Vanilla Game Integration Findings

### Confirmed source facts

`VanillaAIStudioProjectResolver.Resolve` accesses:

- `GameObject.Find("Main")`, `mainScript`, and the `games` registry.
- `games.arrayGamesScripts` and each `gameScript.myID`.
- `gameScript.inDevelopment`, `isOnMarket`, and `weeksOnMarket` to classify lifecycle status.
- `gameScript.developerID`, `main.myID`, and `IsMyGame()` to verify player ownership.

It does not return game source, code files, graphics, textures, materials, audio clips, or other project content. No inspected AI Studio path extracts such inputs or mutates a vanilla project.

The existing release/sales Harmony patches concern vanilla game release and sales observations; searches found no AI Studio lifecycle/result integration in those patches. AI Studio has no UI patch analogous to AI Research’s room-specific UI integration.

### Unverified assumptions and limits

- **UNKNOWN:** The inspected source does not establish whether other vanilla APIs expose usable project content or a supported import/mutation route. Do not assume one exists.
- **UNKNOWN:** No verified safe operation applies a generated asset or analysis result to a vanilla game object or changes the game’s outcome.
- **ASSESSMENT:** A mod-owned advisory report can be safely stored without vanilla save modification, but product must decide whether that alone is a meaningful gameplay capability.
- **RECOMMENDATION:** Treat user-supplied/mod-owned candidate inputs and mod-owned reports as the safe initial boundary. Do not patch arbitrary `gameScript` fields or claim that a report changes game quality.

## 9. Six Capability Feasibility Comparison

These are assessments of a possible bounded implementation, not evidence that a service exists. The three analysis candidates require new runtime services; the synthesis candidates are not feasible with the current architecture. No candidate is production-ready.

| Candidate | Status | Required input and current availability | Minimum observable output | Apply to vanilla gameplay? | Complexity | First playable release? |
|---|---|---|---|---|---|---|
| `ai-technology.graphics.texture-synthesis` | `NOT FEASIBLE WITH CURRENT ARCHITECTURE` | Brief/constraints and target image/asset. No input or generation API is verified. | A real previewable texture candidate with declared format, dimensions, provenance, and explicit accept/reject. | No supported asset import/mutation path found. | High | No. Requires a real generator and artifact lifecycle. |
| `ai-technology.graphics.material-consistency` | `FEASIBLE WITH NEW RUNTIME SERVICE` | A declared image set and explicit consistency constraints. Vanilla project images are not exposed by the resolver. | Deterministic per-image measurements and constraint pass/fail findings, with a pinned algorithm/configuration version. | No. A mod-owned report is possible after new contracts; actual asset mutation is unverified. | Medium for a bounded, supplied image format; high if game-asset extraction is required. | Conditional only; product must approve that deterministic image validation is a model capability. |
| `ai-technology.programming.code-synthesis` | `NOT FEASIBLE WITH CURRENT ARCHITECTURE` | Prompt/specification plus project source context. Neither generation service nor source input is available. | A genuine, reviewable code artifact/patch with manifest, exact provenance, and safe validation. | No supported source integration or import/acceptance API found. | High | No. A template or placeholder is not synthesis. |
| `ai-technology.programming.static-analysis` | `FEASIBLE WITH NEW RUNTIME SERVICE` | Explicit code input and a narrowly approved language/rule set. Vanilla project source is not exposed. | Deterministic findings with rule ID, location, severity, explanation, and distinct “no findings” versus “analysis failed” states. | No. An advisory mod-owned report is feasible; game score or quality impact is not established. | Medium for one bounded language/rule set; high for broad language support. | Conditional candidate; requires approved explicit input source and report-only product acceptance. |
| `ai-technology.audio.sound-synthesis` | `NOT FEASIBLE WITH CURRENT ARCHITECTURE` | Audio brief, synthesis runtime, and output format. None are present or verified. | A real, playable audio asset with preview, format metadata, and user acceptance. | No supported audio import/mutation path found. | High | No. Requires a real generator and asset pipeline. |
| `ai-technology.audio.mix-analysis` | `FEASIBLE WITH NEW RUNTIME SERVICE` | Supplied audio in an explicitly supported format; no project audio is available through the resolver. | Deterministic measurements (for example duration, channel count, sample rate, peak/RMS under pinned definitions) and constraint violations. | No. A report could be stored mod-side; no gameplay effect is established. | Medium for a single constrained format; high for broad codecs or vanilla integration. | Conditional candidate; product must approve objective measurements as the capability. |

### Deterministic validation and failure handling

For any chosen analyzer:

- Pin supported format/language, parser/decoder, algorithm, rule/constraint set, numeric rounding, and result schema versions.
- Bind canonical results to the exact input hash and exact model/version/snapshot.
- Canonicalize finding/result order so identical input and configuration produce identical output.
- Reject unsupported, malformed, oversized, or unavailable inputs explicitly.
- Distinguish a valid empty result from an execution failure; never report empty success after parser/decoder failure.
- Do not equate file-format validation or objective signal/code metrics with subjective quality, semantic correctness, or generative AI.

## 10. Minimum Viable AI Studio Backend

**RECOMMENDATION:** The smallest complete backend is one bounded, deterministic, report-producing capability—not six technology flags and not an inference framework.

Candidate shape, contingent on product approval:

1. One explicit mod-owned input contract, not presumed vanilla project content.
2. One binary capability with a narrow, versioned analyzer and exact measurable checks.
3. An execution gate that validates the active project binding, assignment revision, exact released version, captured technology snapshot, and required technology level.
4. One typed result with deterministic findings and explicit failures.
5. One persisted execution manifest/result under the nested AI Studio persistence state; no binary generation artifact required for the initial analyzer.
6. Local tests for repeatability, exact provenance, valid empty output, invalid input, persistence/recovery, and stale assignment/project state.
7. A separate later UI phase for player input, invocation, progress/failure, and report presentation.

**Product decision required:** A deterministic analyzer is not a generative AI model. The report alone must be explicitly accepted as a real, observable AI Studio capability, or no current candidate is ready. `Static Analysis` is the most bounded code-oriented prototype only if the supported input is explicit and the narrow findings are considered meaningful. If not, defer it and reassess `Mix Analysis` or `Material Consistency` under the same standard.

## 11. Ordered Implementation Roadmap

AIS-BE-01 is implemented. Remaining tasks are proposals only.

### A. Required backend foundations

| Task ID | Objective / systems likely affected | Dependencies | Expected behavior | Focused tests and completion criteria | Risks / restrictions |
|---|---|---|---|---|---|
| `AIS-BE-01` | Make project-binding restoration lifecycle-safe. Affected: `AIStudioAssignmentManager.cs`, `AIStudioProjectBinding.cs`, `CampaignIdentityManager.cs`, and focused assignment/persistence tests. | None. **Implemented in this change.** | Released/shelved projects restore as inactive historical bindings; unrelated model state and exact assignments survive; malformed or mismatched data remains fail-closed. | Added release/shelve restore, sticky inactivity, v1 migration, exact-version history, model-state preservation, and corruption cases. Test execution is subject to the environment limitation in Section 14. | No capability execution or separate lifecycle Harmony integration was added. |
| `AIS-BE-02` | Approve one capability’s semantics, input ownership/source, supported subset, and whether a report alone is a gameplay result. | Product review. | A bounded capability has an unambiguous, observable output and explicit non-goals. | Written acceptance criteria identify input source, output, failure states, and no unsupported vanilla mutation. | Do not label a deterministic analyzer generative AI; do not assume project source/assets exist. |
| `AIS-BE-03` | Define the minimal execution request/result/error contracts and exact-version/snapshot gate. Likely: new AI Studio domain contracts plus `AIStudioEligibilityValidator.cs` and `AIStudioAssignmentManager.cs`. | `AIS-BE-02`. | A request carries project/workflow, exact assignment revision/version, capability/level, input identity, and configuration version; unsupported/stale/unavailable state is rejected explicitly. | Unit tests for exact version (including pinned older version), legacy snapshot rejection, missing level, ownership mismatch, stale assignment, invalid input, and error categories. | Prefer one capability-specific service contract initially; avoid an unneeded generic framework. |
| `AIS-BE-04` | Persist execution manifests and compact results in the nested AI Studio state with a versioned migration. Likely: `AIStudioAssignmentManager.cs` or extracted AI Studio persistence, `AIModelManagerPersistence.cs`, `CampaignIdentityManager.cs`, `AIStudioPersistenceTests.cs`. | `AIS-BE-03`; finalize result/input retention policy. | Existing v2 bindings/assignments migrate without loss; execution records preserve provenance and restore atomically with model references. | v2-to-next-schema migration; deterministic serialization; corrupt-result rejection; retry/idempotency and rollback tests. | Preserve v8 model snapshot semantics; do not store large binary artifacts inline or write vanilla saves. |
| `AIS-BE-05` | Establish production technology availability only if the selected capability is gated by acquired technology. Likely: technology catalog/definition/policy composition and the existing model technology/project processing path. | Capability semantics and progression approval; may depend on the intended H6-C2 joint weekly path if that is the approved way to acquire technology. | Player-released versions can carry valid acquired levels; no level/ownership-only strength increase. | Tests for production catalog/policy composition, progression evidence, snapshot capture, immutable old versions, and legacy-unavailable behavior. | H6-C2 is not a prerequisite for implementing a synchronous execution API, but a real acquisition path is needed before a technology-gated capability can be enabled in gameplay. Do not invent or approve H6-E employee allocation policy. |

### B. First complete capability vertical slice

| Task ID | Objective / systems likely affected | Dependencies | Expected behavior | Focused tests and completion criteria | Risks / restrictions |
|---|---|---|---|---|---|
| `AIS-VS-01` | Implement one approved deterministic analyzer (provisional candidate: narrow static analysis). Likely: one service, versioned input/rule/result contracts, and AI Studio execution gate. | `AIS-BE-02`, `AIS-BE-03`; `AIS-BE-04` before recording persistent results; `AIS-BE-05` if technology gating is required. | Supplied supported input produces canonical findings; no findings is a valid result; unsupported/invalid input and runtime failures are explicit. | Same input/config gives identical output; test valid findings, valid empty output, malformed/oversized input, unsupported syntax, analyzer failure, exact model/version/snapshot provenance, and no partial result on failure. | Do not claim general code correctness, security certification, or access to vanilla game source. No placeholder artifacts or unsupported numerical bonuses. |
| `AIS-VS-02` | Integrate the complete backend call path and verify persistence/recovery. | `AIS-VS-01`, `AIS-BE-04`; any chosen technology progression path. | One complete request → exact-version gate → analyzer → persisted result is reachable through a mod-owned backend API. | End-to-end local test replays request after reload and verifies result/provenance; duplicate execution follows explicit idempotency policy. | Backend API tests do not equal an in-game playable feature; UI remains a separate phase. |

### C. Remaining optional capabilities

| Task ID | Objective | Dependencies | Completion criteria / risks |
|---|---|---|---|
| `AIS-OPT-01` | Independently assess and, if approved, add `mix-analysis`. | Completed first vertical slice plus audio-input source/format decision. | One supported audio format, pinned metrics, explicit failures, exact-version provenance, persisted report, tests. Do not call it subjective mix quality or synthesis. |
| `AIS-OPT-02` | Independently assess and, if approved, add `material-consistency`. | Completed first vertical slice plus image-input and constraint semantics decision. | Deterministic supported image measurements and report; no subjective visual-quality claim. |
| `AIS-OPT-03` | Reassess synthesis candidates separately. | Actual generation backend, safe resource policy, artifact storage/preview/review and supported import boundary. | A real generated asset/code artifact with provenance and user review. Templates/random noise/fixed tones do not qualify. |

### D. Separate future UI phase

| Task ID | Objective | Dependencies | Completion criteria / risks |
|---|---|---|---|
| `AIS-UI-01` | Add a dedicated AI Studio player workflow after backend contracts stabilize. | `AIS-VS-02` and approved gameplay boundary. | Player can select project/workflow, inspect exact assigned version, supply/select supported input, initiate the backend operation, see valid results versus failures, and review/export any output. | Do not reuse the AI Research room/button as if it were an AI Studio UI. Do not modify vanilla game data absent a verified supported API. |

### H6-C2 dependency decision

**FACT:** H6-C2 weekly processing is not technically required to create a synchronous analyzer service or test its deterministic behavior against a constructed immutable snapshot.

**ASSESSMENT:** If players must earn technology levels through employee work before the capability can execute, the production technology catalog/policy/progression path must be connected. The intended H6-C2 joint weekly processing may be a dependency for that gameplay progression, but it is not automatically a dependency of the AI Studio execution runtime itself. Do not create a separate weekly processor or assume an H6-E allocation policy.

## 12. Deferred Features

- All three synthesis candidates: texture synthesis, code synthesis, and sound synthesis.
- Broad/general-purpose AI inference, generative models, or arbitrary prompt execution.
- Any technology bonus based on technology count or generic strength multipliers.
- Applying generated assets, code, or reports to vanilla game projects until a supported API and rollback behavior are verified.
- Multiple analyzers before one full vertical slice establishes a reusable need.
- Async scheduling, cancellation, retry queues, and large artifact management unless the selected workload requires them.
- AI Studio UI implementation in this backend phase; it is still required later for player use.
- H6-C2 weekly processing as a blanket prerequisite to runtime-service implementation; only technology acquisition gameplay may depend on its approved implementation.
- Any H6-E employee allocation policy; it is not approved by this audit.

## 13. Risks and Technical Unknowns

1. **Lifecycle observation limit:** Restore, manager operations, and save-time refresh latch a verified Released/Shelved transition. No separate vanilla lifecycle event subscription exists; a transition that occurs and reverses entirely between observations cannot be recorded.
2. **No player entry path:** Manager reachability from `Plugin` is not a UI or a gameplay action.
3. **No verified content inputs:** The resolver exposes project identity/status only; code and media inputs are unknown.
4. **No technology acquisition wiring:** Snapshot storage exists, but production composition does not register technology catalogs/policies.
5. **No capability execution contracts or services:** The `CapabilityId` field can be mistaken for implementation; it is only metadata.
6. **No result persistence or artifact lifecycle:** Large media/code outputs need a mod-owned storage/retention policy.
7. **No snapshot digest/catalog version:** A future result needs a stable way to identify the precise technology state and definition semantics used.
8. **No verified vanilla mutation/import API:** Any gameplay effect beyond a mod-owned report is unproven.
9. **Product semantics unresolved:** It is not yet approved that deterministic analysis reports count as an AI Model capability or a sufficient gameplay result.
10. **Failure and duplicate semantics unresolved:** No execution status model, idempotency contract, or retry/cancellation behavior exists.
11. **Local test execution environment incomplete:** Current TestRunner compilation could not resolve the configured BepInEx, Unity, Harmony, and Assembly-CSharp references. This is not evidence of a source failure or pass.

## 14. Testing Strategy

### Existing focused local coverage

- `AIStudioAssignmentTests`: assignment/binding eligibility, workflow policy, ownership, exact-version checks, and replacement.
- `AIStudioPersistenceTests`: deterministic serialization, legacy migration, exact version pinning, and all-or-nothing restore.
- `AIStudioRuntimeCompositionTests`: resolver/manager composition and shared persistence ownership.
- AI Model suites cover model release, version history, technology snapshots, and persistence; they do not test AI Studio capability execution.

### Test execution

The prior audit attempted these focused selectors:

- `--ai-studio-only`
- `--ai-studio-persistence-only`
- `--ai-studio-runtime-only`

The TestRunner did not reach test execution. Compilation failed because the configured `GameDir` references could not resolve `BepInEx`, `UnityEngine`, `0Harmony`, `Assembly-CSharp`, and `UnityEngine.CoreModule`. For AIS-BE-01, the focused `--ai-studio-persistence-only` selector was attempted again after adding lifecycle tests and failed at the same compilation stage. No dependencies were installed. These were local TestRunner attempts, not Unity/Harmony integration tests, and no game was launched. Earlier project context records prior focused test passes, but those results were not independently reproduced here.

### AIS-BE-01 tests added; execution blocked

`AIStudioPersistenceTests` now covers Released and Shelved restoration, exact historical assignment references, model versions/training state preservation, schema-v1 migration, sticky inactivity after the project returns to development, and malformed/mismatched/duplicate records. `AIStudioAssignmentTests` covers transition observation and active-versus-historical assignment access. These new assertions have not executed because TestRunner compilation fails on the missing game-side references.

### Remaining tests required before backend completion

- Exact version and immutable snapshot validation, including `LegacyUnavailable`.
- One deterministic analyzer’s success, valid-empty, invalid-input, unsupported-input, and failure cases.
- Canonical repeated output for identical input/configuration.
- Exact request/result provenance and stale assignment rejection.
- Nested AI Studio schema migration, serialization determinism, duplicate/idempotency semantics, and atomic recovery.
- No vanilla save mutation; no fabricated capability effect.

## 15. Definition of Backend Completion

The AI Studio backend is complete for a first capability only when all of the following are true:

1. Observed project lifecycle changes cannot invalidate unrelated AI Model persistence; transitions missed entirely between observations remain unrecordable without a separate lifecycle event integration.
2. One approved capability has a real, bounded input and a real observable output.
3. A production service executes it; a definition or UI label is insufficient.
4. Execution validates the active project, ownership, exact assigned released version, captured technology snapshot, and required level.
5. Results preserve input hash, service/rule version, exact model/version/snapshot provenance, status, and failure classification.
6. Identical valid input/configuration is deterministic where promised; failures never masquerade as empty success.
7. Results persist and restore safely through mod-owned persistence without modifying vanilla save data.
8. Focused local tests pass, including lifecycle and migration cases.
9. A separate AI Studio UI exposes invocation and results before claiming player-facing usability.
10. Any effect on vanilla gameplay is separately verified against a supported game API and has safe failure/rollback semantics.

## 16. Exact Source File Reference Index

Paths below are repository-relative and link to the current source/documentation.

### Read directly for this audit

- [Plugin.cs](../Plugin.cs)
- [AIStudioRuntimeComposition.cs](../Systems/AIModels/AIStudioRuntimeComposition.cs)
- [AIStudioAssignmentManager.cs](../Systems/AIModels/AIStudioAssignmentManager.cs)
- [AIStudioEligibilityValidator.cs](../Systems/AIModels/AIStudioEligibilityValidator.cs)
- [AIStudioWorkCategory.cs](../Systems/AIModels/AIStudioWorkCategory.cs)
- [AIStudioModelAssignment.cs](../Systems/AIModels/AIStudioModelAssignment.cs)
- [AIStudioProjectBinding.cs](../Systems/AIModels/AIStudioProjectBinding.cs)
- [AIStudioRestorationResult.cs](../Systems/AIModels/AIStudioRestorationResult.cs)
- [VanillaAIStudioProjectResolver.cs](../Systems/AIModels/VanillaAIStudioProjectResolver.cs)
- [AIModelVersion.cs](../Systems/AIModels/AIModelVersion.cs)
- [AIModelTechnologySnapshot.cs](../Systems/AIModels/AIModelTechnologySnapshot.cs)
- [AIModelTechnologyDefinition.cs](../Systems/AIModels/AIModelTechnologyDefinition.cs)
- [AIModelTechnologyCatalog.cs](../Systems/AIModels/AIModelTechnologyCatalog.cs)
- [AIModelTechnologyProgressionPolicy.cs](../Systems/AIModels/AIModelTechnologyProgressionPolicy.cs)
- [AIModelProjectTechnologyState.cs](../Systems/AIModels/AIModelProjectTechnologyState.cs)
- [AIModelManager.cs](../Systems/AIModels/AIModelManager.cs)
- [AIModelManagerPersistence.cs](../Systems/AIModels/AIModelManagerPersistence.cs)
- [CampaignIdentityManager.cs](../Systems/AIModels/CampaignIdentityManager.cs)
- [SaveManager.cs](../Core/Persistence/SaveManager.cs)
- [Mgt2Mod.csproj](../Mgt2Mod.csproj)
- [TestRunner.csproj](../Tests/TestRunner.csproj)
- [TestRunner.cs](../Tests/TestRunner.cs)
- [AIStudioAssignmentTests.cs](../Tests/AIStudioAssignmentTests.cs)
- [AIStudioPersistenceTests.cs](../Tests/AIStudioPersistenceTests.cs)
- [AIStudioRuntimeCompositionTests.cs](../Tests/AIStudioRuntimeCompositionTests.cs)
- [H6-C2-A10-Capability-Feasibility-Audit.md](reports/H6-C2-A10-Capability-Feasibility-Audit.md)

### Searched for integration/call-site evidence

- `Patches/` was searched for AI Studio, AI Model, and capability execution references. Relevant game lifecycle observers include [GameReleasePatch.cs](../Patches/Sales/GameReleasePatch.cs) and [GameSalesPatch.cs](../Patches/Sales/GameSalesPatch.cs); no AI Studio execution or UI call was found.
- Production references to `BindProject`, `AssignModel`, `ReplaceAssignment`, `GetAssignment`, `GetAssignmentsForProject`, and `GetHistoricalAssignmentsForProject` were searched across `Plugin.cs`, `Systems/`, `Patches/`, and UI paths; no caller outside the manager/tests was found.
- Technology catalog construction, policy registration, capability IDs, and technology objective/progression call sites were searched in production composition and `Systems/AIModels/`; no production catalog/policy registration was found.
- The project file’s referenced assemblies were inspected; no dedicated generation, image-analysis, static-analysis, or audio-analysis dependency was found.

### Historical baseline

- [H6-C2-A10-Capability-Feasibility-Audit.md](reports/H6-C2-A10-Capability-Feasibility-Audit.md) remains valid for the absence of capability execution and AI Studio UI. Its statement that released versions lacked technology snapshots is superseded by the current v8 implementation: snapshots now exist, with legacy versions explicitly unavailable. Its recommendation to register none of the six capabilities remains consistent with the current source.

## Audit and implementation scope

The original backend audit was read-only. The subsequent AIS-BE-01 change updated the lifecycle-binding persistence contract and focused local tests only; it did not alter AI Model training, evaluation, release behavior, technology snapshots, capability execution, AI Studio UI, vanilla save data, or game state. No game was launched and no Unity/Harmony integration test was run.
