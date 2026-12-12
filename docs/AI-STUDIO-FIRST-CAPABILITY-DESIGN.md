# AIS-BE-02 — AI Studio First Capability Design

## Status

**Investigation and design proposal only. No capability is approved or ready to implement from the currently verified production APIs.**

The smallest next step is to verify a real, read-only source of game-project content and decide what player-visible/gameplay outcome would make an analyzer valuable. If that prerequisite succeeds, bounded Static Analysis is the best candidate to reassess first; it is not selected for implementation by this document.

This design preserves AIS-BE-01. It does not change model or AI Studio behavior, persistence, or vanilla game data.

### Evidence labels

- **FACT** — present in inspected source or its production call path.
- **ASSESSMENT** — conclusion from those facts, not an in-game result.
- **PROPOSAL** — future design, not implemented.
- **BLOCKER / DECISION** — must be resolved before a capability implementation task can be specified.

## 1. Architecture findings

### Existing production path

```mermaid
flowchart LR
    P[Plugin.Awake] --> CM[CampaignIdentityManager<br/>AIModels SaveKey]
    P --> MM[AIModelManager]
    P --> AC[AIStudioRuntimeComposition.Create]
    AC --> R[VanillaAIStudioProjectResolver]
    AC --> V[AIStudioEligibilityValidator]
    AC --> AM[AIStudioAssignmentManager]
    AM --> CM
    MM --> PV[AIModels persistence v8]
    CM --> PV
    PV --> AS[Nested AI Studio state v2]
    AM -. no execution consumer .-> X[No capability runtime]
```

| Component | Verified responsibility and boundary |
|---|---|
| `AIStudioRuntimeComposition.Create` | Wires the project resolver, eligibility validator, workflow support mapping, and assignment manager; attaches assignments to `CampaignIdentityManager`. It creates no execution service or AI Studio UI. |
| `VanillaAIStudioProjectResolver.Resolve` | Reads `Main`, `games.arrayGamesScripts`, and a matching `gameScript` to verify its ID, owner, and lifecycle. It returns identity/status, not project contents. |
| `AIStudioEligibilityValidator.TryValidateProject` | Validates current player context, project identity/owner, and optionally `InDevelopment`. |
| `AIStudioEligibilityValidator.TryValidateModelVersion` | Validates model ownership, supported specialization/workflow, exact version identity, and a matching passing evaluation. It does not inspect technology snapshots. |
| `AIStudioAssignmentManager` | Binds projects; assigns, replaces, removes, and retrieves exact model-version assignments. Active operations reject inactive bindings; `GetHistoricalAssignmentsForProject` is a read path, not an execution API. |
| `AIStudioWorkflowSupportCatalog.CreateInitial` | Maps Graphics specialization to Graphics workflow, Programming to Technical, and Audio to Audio. It maps workflow eligibility only; it does not register capabilities. |
| `AIModelVersion` | Stores immutable model/version identity, evaluation lineage, release date, predecessor, and `TechnologySnapshot`. No weights, inference artifact, or execution-result link is present. |
| `AIModelTechnologySnapshot` | Immutable map from technology ID to acquired/development-level state, plus `Captured` or `LegacyUnavailable` availability. A captured empty snapshot is valid and means no technology entries were captured. |
| `AIModelTechnologyDefinition` / `AIModelTechnologyCatalog` | Can represent a `CapabilityId`, specialization applicability, dependencies, and progression shape. `CapabilityId` is metadata, not dispatch. No production technology definitions or progression policies are registered in `Plugin.Awake`. |
| `AIModelManagerPersistence` | Persists AIModels state at schema v8, including version snapshots and the nested AI Studio state. AIS-BE-01 changed the nested AI Studio payload to v2; it did not change outer AIModels v8. |

**FACT:** Production composition constructs `AIModelManager` without its optional technology-catalog provider. The inspected production path does not create an `AIModelTechnologyCatalog` or register progression policies. The model system is a gameplay simulation; `AIModelVersion` does not contain a learned model or inference runtime.

**FACT:** `AIStudioAssignmentManager` currently exposes no capability execution method or request/result contracts. Source searches found no capability dispatcher, analyzer, generator, execution record, artifact store, or AI Studio presentation path.

### Production project data actually available

- `VanillaAIStudioProjectResolver.Resolve` uses `gameScript.myID`, `developerID`, `IsMyGame()`, `inDevelopment`, `isOnMarket`, and `weeksOnMarket`.
- `GameReleasePatch` observes `SetOnMarket` and publishes game ID, title, developer/publisher IDs, release date, and player-game status.
- `GameSalesPatch` observes sales totals, digital sales, revenue, price, and market week.
- These are project identity, lifecycle, and business observations. They are not source code, assets, material maps, audio samples, or game-design input contracts.
- The repository search found no production use of `Texture2D`, `AudioClip`, audio sample data, project source files, or a vanilla project asset import API. `FileStream` use found in the relevant persistence path is for the mod-owned sidecar, not game project content.
- `Mgt2Mod.csproj` references `Assembly-CSharp`, Unity/BepInEx/Harmony, and Newtonsoft.Json from the configured game installation. The `gameScript` definition itself is external to this repository; no project-content API can be asserted from this source inspection.

**Boundary:** A field/API may exist in the external game assembly, but it is not an available production integration until its behavior and safe read path are verified against the supported game version. Do not infer access from the class name or from a design document.

## 2. Candidate comparison

The identifiers below are proposals from the earlier A10/catalog design documents, not registered runtime capabilities. Complexity is an implementation assessment assuming suitable inputs become available.

| Candidate | Required input | Input verified in current production API? | Determinism / meaningful output | Model and snapshot fit | Dependencies / integration | Complexity | First playable release |
|---|---|---|---|---|---|---|---|
| Texture Synthesis (`ai-technology.graphics.texture-synthesis`) | Visual brief/reference, target dimensions/format, and texture candidate generation input | **No.** No texture or image content provider, generator, or asset target/import contract found. | Output could be inspected if a real generator and candidate review existed. A placeholder, procedural noise, or format-only check is not synthesis. Real generation is not deterministic by default and no model inference implementation exists. | Graphics specialization can gate it, but the model version has no inference weights. Snapshot could only gate availability; it cannot synthesize pixels. | Requires generation runtime, texture/artifact lifecycle, Unity/game asset integration, and review/acceptance surface; likely new generation dependencies or implementation. | High | No |
| Material Consistency (`ai-technology.graphics.material-consistency`) | Material/texture set or decoded image data plus explicit consistency constraints | **No.** Project resolver exposes no assets/material metadata. | A deterministic validator is possible for defined measurable rules, but a generic report without actual project assets or actionable constraints is not meaningful. It cannot claim subjective visual quality. | Exact Graphics version can be provenance/gating only. Snapshot has no runtime effect and is not populated by a production technology path. | Needs input capture/decoder or normalized pixel input, constraint semantics, results UI; no safe apply/import path. | Medium–High | No |
| Code Synthesis (`ai-technology.programming.code-synthesis`) | Project specification/context, source tree, language/target manifest, generated artifact | **No.** No code/source tree, generator, sandbox, or project write/import API found. | A template is not synthesis. A real generated artifact could have value only with inspectable diff, validation, and explicit acceptance. No inference backend exists. | Programming version is a valid assignment specialization but contains no inference implementation. A snapshot can only represent a future gate. | Requires generation runtime, code artifact model, sandbox/path policy, output review and safe import/export. | High | No |
| Static Analysis (`ai-technology.programming.static-analysis`) | Bounded source snapshot, declared language/format, file manifest, and versioned rule set | **No.** Neither `gameScript` integration nor other production code supplies project source. No parser/analyzer is present. | A deterministic analyzer can produce actionable findings when it has real source and rules. Without game-owned input or an approved player-supplied source workflow, it would be a detached utility/report, not meaningful AI Studio gameplay. | Assignment can gate Programming/Technical eligibility, but output would otherwise be identical across model versions. Technology could gate a named rule set, not multiply scores; production catalog/snapshots are not established. | A narrow parser/rule implementation, input provider, result persistence and an explicit path for players to act on findings are needed. A parser dependency is not currently referenced. | Medium if one verified language and tiny rule set; otherwise High | No, pending input and product approval |
| Sound Synthesis (`ai-technology.audio.sound-synthesis`) | Audio brief, target format/duration, generation parameters, playable output artifact | **No.** No audio input, generator, or asset import API found. | A real sound asset could be meaningful, but random tones/placeholder output or metadata-only validation is not synthesis. No real AI/ML runtime exists. | Audio assignment does not provide inference capability. Snapshot is not an audio generator or quality measure. | Requires audio generation, playback/preview, output storage, and supported game integration. | High | No |
| Mix Analysis (`ai-technology.audio.mix-analysis`) | Decoded stems or mix samples, sample rate/channel layout, and explicit target constraints | **No.** Sales counters are not audio. No audio clip/sample access or decoder is present. | Loudness/peak/clipping checks can be deterministic on normalized PCM, but that input and an actionable in-game workflow are absent. Metrics alone may be a utility report, not a meaningful AI capability. | Audio version can be provenance/gating; the deterministic signal calculation does not use a trained model. Snapshot gating is not currently populated in production. | Needs trusted PCM input or decoder, bounded analysis, explicit standards, and a result consumer. | High with encoded audio; Medium for a bounded PCM-only API after source exists | No |

**Conclusion:** No candidate meets the input, model semantics, and gameplay-value bar on verified current APIs. The earlier A10 labels `FEASIBLE WITH NEW RUNTIME SERVICE` describe conditional service feasibility, not current input availability or release readiness. A10 predates the implemented technology snapshots; current snapshot facts are taken from the present v8 source.

## 3. Recommended first capability and justification

### Decision

**No capability is selected for implementation in this task.** No candidate can currently consume verified project content, and no existing AIModelVersion can execute inference. Implementing one now would require guessing at a data source or presenting a deterministic utility as an AI model capability.

### Conditional candidate to investigate first

**Static Analysis** is the most bounded candidate to reassess *only if* a real source snapshot can be obtained from a supported project API and the product confirms findings would have actionable gameplay value. It is easier to make deterministic than generation and can be local/offline. This is not an approval to register `ai-technology.programming.static-analysis` or to describe a rule engine as generative/learned AI.

The candidate fails the current bar for two reasons:

1. The repository has no production code-input path from a vanilla project.
2. With the current simulation-only model, the assigned model version would gate and identify the request but would not change the analyzer's findings. Technology-state gating could make a rule set available, but no production catalog/progression path currently supplies that state.

If either issue cannot be resolved without arbitrary save changes or an unrelated external-code editor, stop and reconsider the product goal rather than force Static Analysis.

### Smallest prerequisite

Create a separate **read-only input-source proof task**: inspect the supported game's referenced project/serialization APIs and establish one actual, bounded, player-owned project input that can be captured without modifying vanilla save data. For Static Analysis, the proof must establish that an editable/meaningful source representation exists and how a player could act on the findings. If no such source exists, record a no-go and return to candidate selection; do not implement a fake provider or guess `gameScript` fields.

## 4. Conditional input/output contracts

These are **proposal contracts if Static Analysis survives the input-source proof**. They are not current APIs. The concrete project provider and supported language remain unresolved; the contracts deliberately do not invent a vanilla field or file format.

### Input proposal

`AIStudioCodeSnapshot` (immutable, mod-owned):

- `ProjectKey`: campaign, owner company, and vanilla game ID, matched to the active binding.
- `LanguageId` and `InputFormatVersion`: stable IDs from an explicitly approved allowlist; no auto-detection that silently selects a parser.
- `Documents`: normalized relative logical path and source text for each supported document. Absolute paths, traversal segments, duplicate paths, and unsupported encodings are rejected.
- `ContentHash`: canonical SHA-256 over the format version, language ID, sorted logical paths, and normalized UTF-8 bytes. The executor recomputes it; it does not trust a caller-supplied hash.
- A source revision token may be included only if the verified provider has a stable revision identity; otherwise content hash is the identity.

**Limits requiring approval:** maximum document count, total bytes/lines, supported language/subset, normalization/newline policy, and whether source is persisted or only analyzed in memory. An invalid or empty input is a failure, not a successful no-findings result.

### Output proposal

`AIStudioStaticAnalysisResult` (immutable):

- `ExecutionId`, `CapabilityId`, result schema, and `AnalyzerVersion`/`RuleSetVersion`.
- `Status`: `SucceededWithFindings`, `SucceededNoFindings`, or `Failed`.
- `InputHash`, `ProjectKey`, exact `AssignmentId`/revision, `ModelId`, `VersionId`, specialization, and required technology/snapshot provenance.
- Ordered findings, each with a stable `RuleId`, logical path, source span, severity, and deterministic explanation/remediation identifier. No finding may claim compilation, executed tests, security certification, or defect-free code unless a future implementation actually verifies those claims.
- A typed failure code for invalid/missing input, unsupported format, inactive project, missing/ineligible assignment/version, unavailable snapshot/technology, analyzer failure, or persistence failure. A failure must never be serialized as an empty successful finding list.

This would be an advisory result with no vanilla mutation. To meet the meaningful-gameplay requirement, product must define how each finding maps to an action the player can take in MGT2; a decorative score or unexplained report does not qualify.

## 5. Minimum architecture proposal

Do not build a generic job framework. If the prerequisite and product decision pass, one synchronous vertical slice needs only:

1. **One immutable capability definition** (a one-entry catalog or a static definition, not an extensible plugin framework): stable capability ID, Technical workflow, required Programming specialization, accepted input format, analyzer/rule-set version, and any approved technology gate.
2. **One typed input snapshot** supplied by a verified read-only provider. Unity/game API access stays in the provider; the analyzer receives only immutable managed data.
3. **One execution gate/coordinator** that resolves the current active assignment via `GetAssignment`/`GetAssignmentsForProject`, validates current project identity and ownership, and passes the exact assigned version to the service. It must not use `GetHistoricalAssignmentsForProject` or infer the latest model version.
4. **One deterministic analyzer** for the approved language/rules. No external AI calls, generation, arbitrary model-strength multipliers, or vanilla writes.
5. **One typed result/failure type** that distinguishes `NoFindings` from failure.
6. **One immutable execution record/store** with full provenance and canonical result, persisted by the mod.

No scheduler, queue, retry, cancellation, or async layer is justified for the bounded first service. Synchronous execution is acceptable only if the input contract has strict size/work limits and the analysis is pure managed code. If Unity objects are needed to capture the input, capture on the game thread and analyze the detached snapshot; measure before adding asynchronous infrastructure.

## 6. Model, version, and technology-snapshot interaction

### Existing guarantees

- Assignment validation pins an exact `ModelId`/`VersionId`, specialization, workflow, and revision, with ownership and passing-evaluation checks.
- `AIModelVersion.TechnologySnapshot` is immutable. AIModels persistence v8 stores snapshot availability and sorted technology states. Versions loaded from pre-v8 model data are `LegacyUnavailable`; they are not populated from current mutable progression.
- The release path captures a complete technology candidate when one exists. If no technology project exists, initial development captures an empty snapshot; an improvement carries its source version snapshot.
- Production `Plugin.Awake` does not pass an `AIModelTechnologyCatalog` provider or register technology definitions/policies. A captured empty snapshot therefore does not imply a capability is unlocked.

### Proposed execution rules

- Always resolve the exact assigned `VersionId`; never replace it with `CurrentVersionNumber`.
- Require the capability's exact specialization/workflow pair and a passing, owned released version using the existing validator.
- If an approved definition requires technology, require a `Captured` snapshot with the named technology acquired at the specified level. Reject `LegacyUnavailable`, missing entries, or invalid states; do not consult mutable current project state.
- Do not multiply analyzer output by model version number or technology level. A technology may gate a named rule set only if those semantics are explicitly approved and tested.
- Persist a canonical digest of the relevant sorted snapshot entries plus a snapshot/catalog schema identity in the execution provenance. The existing snapshot has no digest or catalog version.

**Unresolved product issue:** With no inference runtime or trained parameters in `AIModelVersion`, a deterministic analyzer's output will not vary by the assigned model version. The version can provide eligibility and immutable provenance, not model intelligence. Product must accept this as a meaningful model capability and define a real non-arbitrary relationship (for example a snapshot-gated, named rule set), or reject the candidate.

## 7. Persistence and provenance design

### Record contents

Persist only the mod-owned execution record and canonical findings needed to inspect history:

- Execution identity and result schema version.
- Campaign/company/project identity, capability ID, workflow, assignment ID/revision.
- Exact model/version/specialization and evaluation identity.
- Required technology ID/level, snapshot availability, and canonical snapshot digest.
- Input format and content hash; do not persist raw source by default. Persisting source requires a separate data-retention/privacy decision.
- Analyzer and rule-set versions, completion status/failure code, and canonical findings.

Do not store raw generated media/code because this first conditional candidate is analysis-only. No execution should mutate the vanilla save or project.

### Persistence boundary

**PROPOSAL:** Keep the existing AIModels schema v8 and AIS-BE-01 nested AI Studio v2 untouched. Store execution history in a separate mod-owned persistence system with its own SaveKey and schema, so invalid/large execution history cannot reject model versions, training state, bindings, or assignments.

`SaveManager` writes all registered SaveKeys into one atomic sidecar envelope, but dispatches `LoadData` to systems sequentially and catches per-system errors. An execution record must therefore be self-contained and historical: deserializing it must not execute a capability or authorize a current assignment. Any current project/model association is checked at invocation time, not by trusting restored history.

**Registration constraint:** `ModManager.RegisterSystem` rejects systems registered after `ModManager.Initialize()`. Current `Plugin.Awake` creates AI Studio assignments through `AIStudioRuntimeComposition.Create` after initialization. A future separate execution persistence system must be composed/registered before initialization (or the persistence boundary must be deliberately redesigned); do not attach it late and assume its SaveKey is active.

### Minimum identity and duplicate behavior

- Use a unique execution ID allocated by the persistence owner; reject duplicate IDs and malformed records atomically for that execution store.
- Repeated identical input may produce identical canonical result data, but each explicit user invocation can have its own execution ID. No implicit retries or hidden duplicate suppression are proposed.
- Restored records are read-only history. They cannot be fed back into assignment APIs or considered active execution authorization.

## 8. Focused local testing plan

No tests were run for this design-only task. When an input provider and capability are approved, add focused deterministic local tests:

1. Valid bounded snapshot, accepted format, and verified project key.
2. Missing, empty, malformed, oversized, duplicate-path, traversal-path, and unsupported-language input rejection.
3. Inactive/released/shelved binding rejected before the analyzer is called; historical lookup cannot invoke execution.
4. Missing assignment, wrong workflow/specialization, foreign model, missing exact version, failed evaluation, and stale assignment revision rejection.
5. Exact pinned older version is used when a newer model version exists.
6. Captured required snapshot state passes; missing/unacquired/insufficient level and `LegacyUnavailable` fail closed.
7. Repeated execution with identical input/configuration/rule-set yields equivalent canonical output and stable finding order.
8. No findings is a successful distinct outcome; parse/input/service failure is never an empty success.
9. Unexpected analyzer and persistence failures have explicit failure outcomes and do not partially publish records.
10. Persistence round-trip retains the exact project, assignment, model/version, snapshot digest, input hash, analyzer/rule-set, result, and failure provenance.
11. Malformed/duplicate execution records do not alter AIModels v8 state or AIS-BE-01 binding/assignment history.
12. Analysis does not mutate supplied project input, vanilla save objects, or game state.

Tests should use immutable fake project-input providers and existing test doubles for project resolution. Do not require Unity/Harmony, game launch, or TestRunner assembly-discovery work for pure domain behavior. In-game verification is a separate step only after a supported input and safe gameplay boundary are established.

## 9. Risks and unresolved decisions

1. **Input source is the primary blocker.** No verified project code/assets/audio are available through current production APIs. The external `Assembly-CSharp` definitions are not part of this source tree.
2. **Meaningful gameplay value is unproven.** Static analysis findings need to correspond to player-actionable project content. A standalone report does not automatically make a capability.
3. **Model semantics are absent.** A deterministic rules service would not use trained model weights; exact model/version currently provides gate/provenance only.
4. **Technology gating is not production-ready.** Snapshot types exist, but no production technology catalog/progression policy is wired and current captures may be empty.
5. **No result presentation path exists.** Backend-only output is not player usable; UI is a separate phase after semantics/input are approved.
6. **No safe vanilla effect is verified.** Do not write arbitrary `gameScript` fields or modify vanilla save data. Any effect needs a verified supported API and explicit rollback/failure semantics.
7. **Separate persistence registration must precede initialization.** Current AI Studio composition happens after system initialization; a future execution SaveKey requires deliberate startup-order integration.
8. **Determinism depends on exact input and parser/rules.** Path normalization, encoding, analyzer version, locale, ordering, and hash inputs must be fixed in the capability specification.
9. **Scope risk:** adding all six technologies, a generic registry/plugin framework, or asynchronous job infrastructure now would exceed the evidence and first-release need.

## 10. Next-phase task breakdown

### A. Required foundations

| Task | Objective and dependency | Completion criteria |
|---|---|---|
| `AIS-BE-03 — Verify Project Content Input` | Inspect the supported target game's referenced project/serialization APIs for a read-only, player-owned input relevant to one candidate. No implementation or game launch is required for the initial source/API review. | Name the exact supported type/member, lifecycle, identity/ownership checks, representation, and safe capture boundary with source/assembly evidence; otherwise record a no-go. No guessed field names. |
| `AIS-BE-04 — Approve Capability Semantics` | Depends on a viable input from BE-03. Product chooses one candidate, defines actionable value, bounded rules/output, model-version role, and whether a deterministic analyzer qualifies as a model capability. | One capability has explicit input/output, allowed failures, player action, and no claim of generative/learned behavior absent implementation. If not, stop and reassess. |
| `AIS-BE-05 — Approve Technology Gate` | Decide whether the capability needs a technology gate and how current progression can produce it. Depends on BE-04. | Exact stable IDs, specialization, binary/progressive semantics and snapshot rule are approved; production progression dependency is identified. No generic strength multipliers. |

### B. Conditional first capability vertical slice

| Task | Objective and likely systems | Completion criteria |
|---|---|---|
| `AIS-BE-06 — Add Typed Execution Gate` | Add one capability definition and coordinator around `AIStudioAssignmentManager`, `AIStudioEligibilityValidator`, and the verified input provider. | Active project only; exact assignment/version and approved snapshot requirement validated; no historical query or latest-version fallback; focused failure tests pass. |
| `AIS-BE-07 — Implement One Deterministic Analyzer` | If BE-04 selects Static Analysis, add one bounded parser/rule service over detached input data and typed result/failure contracts. | Approved rule set and input limits are implemented; stable canonical results; no game-object or save mutation; failures distinguish invalid input from zero findings. |
| `AIS-BE-08 — Persist Execution Provenance` | Add a separate execution-history persistence system/SaveKey with its own schema, registered before `ModManager.Initialize`; keep AIModels v8 and AIS-BE-01 nested v2 unchanged. | Exact provenance and result survive round-trip; corrupt history fails closed without invalidating AIModels; restored history never executes or authorizes. |
| `AIS-BE-09 — Verify Safe Result Boundary` | Decide whether read-only findings themselves are valuable or require a supported game effect. | If an effect is needed, document and test the exact supported API; no arbitrary vanilla save writes. Otherwise explicitly approve advisory findings as sufficient player value. |

### C. Remaining optional capabilities

Defer Texture Synthesis, Material Consistency, Code Synthesis, Sound Synthesis, and Mix Analysis until each has its own verified input source, measurable output semantics, model/snapshot role, and safe output boundary. Do not expand a shared framework based only on these hypothetical candidates.

### D. Separate future UI phase

After the backend vertical slice is validated, plan a separate AI Studio UI task for input selection/capture, execution initiation, active model/version display, findings/results and failure presentation, and any explicit acceptance/export action. The AI Research UI is not a reusable AI Studio entry point by itself.

## Exact source and document reference index

### Current implementation inspected

- [Plugin.cs](../Plugin.cs)
- [AIStudioRuntimeComposition.cs](../Systems/AIModels/AIStudioRuntimeComposition.cs)
- [AIStudioAssignmentManager.cs](../Systems/AIModels/AIStudioAssignmentManager.cs)
- [AIStudioProjectBinding.cs](../Systems/AIModels/AIStudioProjectBinding.cs)
- [AIStudioModelAssignment.cs](../Systems/AIModels/AIStudioModelAssignment.cs)
- [AIStudioEligibilityValidator.cs](../Systems/AIModels/AIStudioEligibilityValidator.cs)
- [AIStudioWorkCategory.cs](../Systems/AIModels/AIStudioWorkCategory.cs)
- [VanillaAIStudioProjectResolver.cs](../Systems/AIModels/VanillaAIStudioProjectResolver.cs)
- [AIModelManager.cs](../Systems/AIModels/AIModelManager.cs)
- [AIModelManagerPersistence.cs](../Systems/AIModels/AIModelManagerPersistence.cs)
- [AIModelManagerPersistenceV7.cs](../Systems/AIModels/AIModelManagerPersistenceV7.cs)
- [AIModelVersion.cs](../Systems/AIModels/AIModelVersion.cs)
- [AIModelTechnologySnapshot.cs](../Systems/AIModels/AIModelTechnologySnapshot.cs)
- [AIModelTechnologyState.cs](../Systems/AIModels/AIModelTechnologyState.cs)
- [AIModelTechnologyDefinition.cs](../Systems/AIModels/AIModelTechnologyDefinition.cs)
- [AIModelTechnologyCatalog.cs](../Systems/AIModels/AIModelTechnologyCatalog.cs)
- [AIModelTechnologyProgressionPolicy.cs](../Systems/AIModels/AIModelTechnologyProgressionPolicy.cs)
- [AIModelProjectTechnologyState.cs](../Systems/AIModels/AIModelProjectTechnologyState.cs)
- [AIModelCatalog.cs](../Systems/AIModels/AIModelCatalog.cs)
- [AIModelType.cs](../Systems/AIModels/AIModelType.cs)
- [CampaignIdentityManager.cs](../Systems/AIModels/CampaignIdentityManager.cs)
- [ModManager.cs](../Core/ModManager.cs)
- [SaveManager.cs](../Core/Persistence/SaveManager.cs)
- [Mgt2Mod.csproj](../Mgt2Mod.csproj)
- [GameReleasePatch.cs](../Patches/Sales/GameReleasePatch.cs)
- [GameSalesPatch.cs](../Patches/Sales/GameSalesPatch.cs)
- [ModEvents.cs](../Core/Events/ModEvents.cs)

### Prior design/audit evidence consulted

- [AI-STUDIO-BACKEND-STATUS.md](AI-STUDIO-BACKEND-STATUS.md)
- [H6-C2-A10-Capability-Feasibility-Audit.md](reports/H6-C2-A10-Capability-Feasibility-Audit.md)
- [Phase6-Production-AI-Technology-Catalog-Design.md](reports/Phase6-Production-AI-Technology-Catalog-Design.md)

## Completion conclusion

The architecture supports exact assignment validation and immutable version provenance, but not project-content input or capability execution. **Do not begin a capability implementation yet.** The next actionable task is `AIS-BE-03 — Verify Project Content Input`. If that yields no supported, meaningful source, stop and reselect rather than implement a decorative or simulated capability.
