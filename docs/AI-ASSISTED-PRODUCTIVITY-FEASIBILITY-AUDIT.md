# AI-Assisted Productivity Feasibility Audit

## 1. Overall feasibility verdict

**Not feasible with currently verified APIs.**

The mod already has a project-scoped AI Studio assignment backend and a narrow, employee-scoped work-contribution path for the mod's AI Research feature. Neither establishes a verified interception point for ordinary graphics, audio, programming, or other game-development work. The configured game assembly is unavailable in this workspace, and the local candidate assembly has not been matched to the supported target. Therefore, its methods and fields cannot establish a supported Harmony target or a safe contribution-adjustment point.

This is not a finding that the feature is impossible. It is a finding that the required runtime APIs and exact contribution call site are not verified. Do not implement a productivity patch against candidate-only metadata.

## 2. Evidence standard and target assembly

The mod project references `Assembly-CSharp.dll` under the `GameDir` configured in [Mgt2Mod.csproj](../Mgt2Mod.csproj): `F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2`. That configured assembly is absent.

A separate local candidate exists at:

`F:\Games-Mood\MGT2_OverhaulMod\Mad Games Tycoon 2\Mad Games Tycoon 2_Data\Managed\Assembly-CSharp.dll`

Its recorded SHA-256 is `38E32C3372F9D8D9F1CC472C43B62168F3D4003007ECD13E6A854108D076EA17`, MVID is `540f0e40-727e-4ed5-a8b6-1d988c4ec8e4`, and assembly version is `0.0.0.0`. Its provenance relative to the configured/supported game installation is unverified. Metadata inspection did not launch the game or invoke game code; all observations from this candidate are explicitly marked **candidate-only** below.

The mod project references Harmony through `0Harmony.dll`; the repository's patch declarations show intended patch targets, but without the configured target assembly they do not prove that the patch methods bind or execute against the supported game build.

## 3. Employee productivity pipeline

### Repository-verified path

The existing AI Research integration provides a limited example of employee-scoped work:

1. `AIResearchUpdateWorkPatch` targets `characterScript.UpdateWork()`. Its prefix reads the employee ID, current room reference/ID/type, profession, and assigned room ID, then opens a work-cycle scope. Its guarded transpiler only bypasses selected task prerequisites for validated AI Research work; it does not adjust general productivity.
2. `AIResearchWorkForschungPatch` targets `characterScript.WORK_Forschung(roomScript)`. For a validated AI Research work frame, it calculates a research work amount, publishes it with employee and department identity, and suppresses the vanilla research call. The other work path is allowed to continue vanilla behavior.
3. `AIResearchWorkService.TryPublishDirectWorkContribution` verifies a unique employee/update-work cycle before publishing an `AIResearchWorkContribution`.
4. `AIResearchProgressProcessor.ProcessContribution` revalidates assignment and department identity, then calls `IAIResearchService.ApplyResearchWork`.

These are verified repository patch declarations and mod-side control flow, not evidence that graphics/audio/programming contributions can be changed through the same path. The path is specific to the mod's physical-type-2 Research Room and its research progression.

### Candidate-only vanilla development path

Reflection/IL inspection of the unverified local `Assembly-CSharp.dll` candidate showed these method signatures and call relationships:

| Candidate-only method | Observed relationship | Limitation |
|---|---|---|
| `characterScript.UpdateWork()` | Dispatches to employee work methods. | Not verified against the configured target. |
| `characterScript.WORK_Game(roomScript, int)` | Calls `GetCritic(int)`, `GetWorkResult(float)`, `Learn(bool × 8)`, and `taskGame.Work(float, int)`. | Does not establish which exact value maps to each final point or that this is the supported build's IL. |
| `characterScript.WORK_GrafikVerbessern(roomScript)` | Calls a graphics task's `Work(float, int)` method. | Candidate-only; no supported-target verification. |
| `characterScript.WORK_SoundVerbessern(roomScript)` | Calls a sound task's `Work(float, int)` method. | Candidate-only; no supported-target verification. |
| `characterScript.WORK_GameplayVerbessern(roomScript)` / `WORK_AnimationVerbessern(roomScript)` | Call task-specific `Work(float, int)` methods. | Candidate-only; category/skill semantics are not approved or verified. |
| `taskGame.Work(float, int)` | The candidate updates game point fields, including graphics, sound, technical, gameplay, and related points. | The sink receives no employee or office identity, so it is unsafe as an unscoped productivity patch point. |

Candidate metadata also exposes skill-like fields including `s_grafik`, `s_sound`, `s_programmieren`, `s_gamedesign`, and `s_gametests`. These are **not verified supported APIs**. The repository itself notes in [AIModelCatalog.cs](../Systems/AIModels/AIModelCatalog.cs) that animation currently uses game-design skill as a provisional proxy because a dedicated animation skill field has not been confirmed in the supported game assembly.

Consequently, exact supported call paths from employee processing to final graphics, audio, programming, and other contribution values remain **unverified**. No repository source establishes a safe general employee contribution interception point.

## 4. Harmony patch-point assessment

| Patch point | Current use / evidence | Productivity suitability |
|---|---|---|
| `characterScript.UpdateWork()` prefix | Opens/ends AI Research work-cycle tracking and reads live employee/room data in [AIResearchWorkPatches.cs](../Patches/AIResearch/AIResearchWorkPatches.cs). | Not suitable for changing a contribution: it is a scheduler/work-cycle boundary, not a verified per-category contribution value. A global change here risks unrelated work and duplicate application. |
| `characterScript.UpdateWork()` transpiler | [AIResearchUpdateWorkTranspiler.cs](../Patches/AIResearch/AIResearchUpdateWorkTranspiler.cs) inserts a narrowly guarded AI Research task-prerequisite bypass. | Not a productivity adjustment; extending it without target IL evidence is unsafe. |
| `characterScript.WORK_Forschung(roomScript)` prefix | Replaces only the mod's AI Research Room contribution path and calculates research work. | Narrow and employee-aware, but wrong work type and intentionally suppresses vanilla research. It does not cover ordinary development contributions. |
| `taskForschung.Work(float)` | Suppressed only inside a validated AI Research context by the task-work patch in [AIResearchWorkPatches.cs](../Patches/AIResearch/AIResearchWorkPatches.cs). | Wrong task type; not a general contribution hook. |
| `characterScript.GetWorkResult(float)` | Used by the AI Research patch; candidate metadata suggests ordinary work methods also call it. | Unsafe as a global productivity target because it may affect multiple work types, may be called more than once, and does not inherently establish model/office compatibility. |
| Candidate `taskGame.Work(float, int)` | Candidate-only sink; it lacks employee/office identity parameters. | Unsafe as a standalone prefix. A future design would need a verified employee-scoped call-site adjustment or a narrowly scoped context established and consumed exactly once. |

No exact Harmony patch point for ordinary employee productivity is verified. A future patch must adjust the specific per-employee, per-category work amount immediately before its task-specific application, while preserving the original method's learning, randomization, and other side effects. If that cannot be isolated without replacing substantial vanilla logic, fail closed and do not apply a bonus.

## 5. Office and employee membership

### Verified repository behavior

- The AI Research patches read `characterScript.myID`, `roomID`, and `roomS_`, and validate that the assigned room ID matches the live room's `myID`. They also validate room type, profession, work state, and workstation use before processing AI Research.
- [AIResearchDepartmentManager.cs](../Systems/AIResearch/Departments/AIResearchDepartmentManager.cs) identifies only mod-managed Research Rooms, keyed by room ID and the fixed physical type `2`, and reconciles those records against loaded Research Rooms.
- [AIResearchWorkService.cs](../Systems/AIResearch/Work/AIResearchWorkService.cs) tracks employee sessions keyed by employee ID, but its assignment reconciliation only recognizes validated AI Research departments.
- The reviewed AI Studio code has no office-level assignment identity or general office/employee roster resolver. No general hire/transfer event contract was found in the reviewed work and AI Studio paths.

### Candidate-only membership observations

The local candidate assembly metadata includes integer `characterScript.myID`, `characterScript.roomID`, `characterScript.roomS_`, `roomScript.myID`, `roomScript.typ`, and `roomScript.mitarbeiterZugeteilt`. It also exposes methods named `GetWorkRoomScript()` and `UpdateMyRoom()`. Their exact semantics, uniqueness, lifetime, and behavior on save/load or room-ID reuse are unverified. Department names must not be used as keys.

### Implication for hires and transfers

If a supported per-contribution call exposes the employee's **current** room identity, the simplest transfer/hire behavior is to resolve the office assignment on every relevant contribution instead of caching an employee-to-model benefit. Then a worker benefits only while contributing from an assigned office, and new hires/transfers need no separate event to inherit or lose the effect. This is a proposed design conditional on verifying that the live employee-to-room relationship is reliable at that exact call site.

The office identity's persistence stability is unresolved. Before storing an assignment, verify that the game provides a room/office identifier that is unique in the relevant campaign, survives save/load as intended, and cannot silently identify a different office after deletion/reuse. The existing AI Research room key is not proof of a general-office identity contract.

## 6. AI model compatibility and available inputs

### Structured data available in mod source

- Specializations are stable IDs in [AIModelType.cs](../Systems/AIModels/AIModelType.cs): graphics, programming, audio, animation, and game intelligence.
- The initial AI Studio mapping in [AIStudioWorkCategory.cs](../Systems/AIModels/AIStudioWorkCategory.cs) and the workflow catalog maps graphics to Graphics, programming to Technical, and audio to Audio. It does not register initial mappings for Gameplay, Animation, or Game Intelligence.
- [AIModelVersion.cs](../Systems/AIModels/AIModelVersion.cs) retains exact model/version identity, specialization, owner campaign/company, passing evaluation, release date, source lineage, and immutable `TechnologySnapshot`.
- [ModelEvaluationResult.cs](../Systems/AIModels/ModelEvaluationResult.cs) exposes `OverallResult`, `Passed`, `Metrics`, criterion results, evaluator version, and provenance. [AIModelContributionSkillMetricProvider.cs](../Systems/AIModels/AIModelContributionSkillMetricProvider.cs) currently calculates the `quality.score` metric as the work-weighted average of consumed training-contribution values. It is a structured evaluation score, but not a validated productivity multiplier or game-output benchmark.
- Technology snapshots are available per released version, but the reviewed code does not define a productivity effect for their contents.
- [AIStudioEligibilityValidator.cs](../Systems/AIModels/AIStudioEligibilityValidator.cs) already checks model ownership, exact released version, specialization/workflow support, and a passing evaluation. Its current workflow check is tied to the existing AI Studio work-category catalog.

### Not established

- No approved conversion from `OverallResult`, criterion values, or technology snapshots to a productivity bonus exists.
- No complete, verified mapping exists from every model specialization to a game office's actual work categories.
- No verified supported-game skill field has been established for each such category. The provisional animation proxy is explicitly not a verified game API.
- The feature design does not specify a formula, bounds, rounding, or behavior for missing skill/category data. These are design inputs, not values to invent during implementation.

The model's exact released version and passing evaluation can be used as eligibility gates. They must not be treated as a calibrated strength value until the productivity formula is approved.

## 7. AI Studio assignment architecture

Current assignments are exclusively project/workflow-scoped:

- [AIStudioProjectKey](../Systems/AIModels/AIStudioProjectBinding.cs) is `(CampaignId, OwnerCompanyId, VanillaGameId)`.
- [AIStudioAssignmentManager.cs](../Systems/AIModels/AIStudioAssignmentManager.cs) stores project bindings and assignments keyed by project plus `AIStudioWorkCategory`; each project may have one assignment per supported category.
- [AIStudioModelAssignment.cs](../Systems/AIModels/AIStudioModelAssignment.cs) records a project key, model/version, specialization, work category, and revision.
- [VanillaAIStudioProjectResolver.cs](../Systems/AIModels/VanillaAIStudioProjectResolver.cs) resolves a vanilla game project and its development/release lifecycle. This is not an office resolver.
- [AIStudioRuntimeComposition.cs](../Systems/AIModels/AIStudioRuntimeComposition.cs) wires this project resolver, eligibility validator, and assignment manager into runtime composition.
- AI Studio state is nested under the AIModels payload. [AIModelManagerPersistence.cs](../Systems/AIModels/AIModelManagerPersistence.cs) has parent state version 8; the nested AI Studio assignment payload is currently version 2 and stores `ProjectBindings` and `ModelAssignments`.

Office assignment should be a separate identity and collection, not an overloaded `AIStudioProjectKey` or a fake game-project workflow. A minimal backend extension would introduce a validated office key and office assignment record (campaign/company + verified office identity + exact model version), with one assignment per office and explicit replace/remove operations. It should reuse the existing campaign/company ownership and exact released-version/evaluation checks, but use an office resolver and an approved specialization-to-work compatibility map.

Persistence can remain under the existing AIModels/AI Studio save flow. The nested AI Studio payload would need an additive, versioned office-assignment representation and a restore path that treats old v1/v2 saves as having no office assignments while preserving their existing project bindings. Avoid changing the parent AIModels schema unless implementation evidence requires it. Restore must revalidate campaign/company ownership, office identity, exact released version, evaluation, and compatibility before publishing assignments.

## 8. Safe integration boundary and risks

Recommended boundary, once the target APIs are verified:

1. Keep vanilla employee attributes and skills immutable; calculate a bonus from read-only inputs.
2. Resolve the employee's current office and its one exact model version at the contribution boundary, not via a persistent per-employee benefit cache.
3. Validate owner, exact released version, passing evaluation, and a preapproved specialization/work-category mapping.
4. Apply a deterministic, explicitly bounded adjustment to exactly one relevant employee contribution before the task-specific sink. Preserve the vanilla base amount and all unrelated side effects.
5. Apply no bonus when identity, skill, category, version, or patch structure is missing or ambiguous.
6. Do not patch a global productivity function, a generic scheduler, or a sink lacking employee context unless a verified one-use scope can unambiguously connect it to the originating employee contribution.

Main risks/unknowns:

- The configured supported-game assembly and version are unavailable.
- Candidate method signatures, IL, fields, room membership semantics, and ID stability are not verified for the target.
- The exact base contribution amount and point-category mapping are unknown.
- General office ownership and stable office identity are not represented by the reviewed mod code.
- The bonus formula, cap, work-category mapping, and missing-data behavior are unspecified.
- Transpilers at category-specific call sites are version-sensitive and may conflict with other Harmony patches; any future patch should verify the expected IL and fail closed.
- The existing AI Research contribution pipeline is not equivalent to ordinary game-development productivity.

## 9. Minimal phased implementation plan

1. **Verify target APIs:** obtain the supported `Assembly-CSharp.dll`; record its build identity; confirm work-method signatures, exact contribution call sites, relevant skill fields, current room identity, and office lifecycle/ID behavior. Do not start a productivity patch until this evidence is available.
2. **Approve calculation contract:** define category compatibility, which model evaluation value means strength (if any), the employee-skill input, formula, cap, rounding, and invalid-data behavior. Do not infer this from `quality.score`.
3. **Add office-scoped assignment backend:** implement validated office identity, one model/version per office, replace/remove/read APIs, ownership/version validation, and backward-compatible nested persistence. Do not alter project-scoped assignments' meaning.
4. **Add a pure productivity calculator and narrow runtime adapter:** pass verified employee/office/category/skill/base-work inputs; perform one deterministic adjustment at the verified employee-specific call site; preserve vanilla effects and fail closed.
5. **Verify locally, then defer game-wide balancing:** test the pure calculation, assignment/validation/persistence, and patch-structure guards locally. In-game observation and balance belong to the later full integration/testing phase, not this feasibility audit.

## 10. Focused future local testing plan

- **Calculator unit tests:** no assignment, unsupported specialization/category, invalid or legacy evaluation, invalid skill, zero base contribution, deterministic valid calculation, upper bound, and exactly-once adjustment.
- **Office assignment tests:** one assignment per office, explicit replacement/removal, rejection of foreign-company models, unreleased/wrong versions, unsupported compatibility, and stale/invalid office identity.
- **Persistence tests:** round-trip office assignments; restore existing v1/v2 AI Studio payloads with no office assignments; reject malformed/duplicate office keys and stale ownership/version; preserve project assignments.
- **Runtime boundary tests:** with test doubles, verify that current room changes select/clear the office assignment for the next contribution and that unrelated task categories remain byte-for-byte unchanged.
- **Harmony structure tests:** against the supported assembly, assert target method/signature and expected call-site shape; verify fail-closed behavior when it changes. Such structural tests do not prove live game behavior.
- **Integration distinction:** local tests can prove pure rules and guarded patch construction only. They cannot establish actual game scheduling or contribution effects. No game launch, Unity/Harmony integration test, or test execution was performed for this audit.

## 11. Verified facts vs assumptions and unverified possibilities

| Statement | Status |
|---|---|
| AI Studio currently stores project/workflow assignments, validates exact released versions, ownership, and passing evaluations, and persists nested AI Studio state. | **Verified in repository source.** |
| The mod has an employee/room-scoped AI Research work path with assignment revalidation and explicit contribution publication. | **Verified in repository source; limited to the AI Research feature.** |
| The configured `Assembly-CSharp.dll` is unavailable; a local candidate has unverified provenance. | **Verified from project configuration and workspace inspection.** |
| Candidate `characterScript` work methods call task-specific `Work(float, int)` methods and expose candidate employee/room/skill fields. | **Observed in candidate metadata/IL only; not verified for the supported target.** |
| Resolving office assignments at each contribution would automatically cover hires/transfers without employee caching. | **Proposed conditional design; requires a verified live employee-to-office identity at the contribution call site.** |
| Evaluation `OverallResult` can directly determine a productivity percentage. | **Unsupported assumption; no such mapping exists in source.** |
| A particular Harmony target can safely adjust ordinary graphics/audio/programming work today. | **Unverified; no supported target call site is established.** |
| The feature is impossible in the game. | **Not established. The verdict is only that feasibility is not supported by currently verified APIs.** |

## 12. Source and coverage references

- Work patches and current AI Research boundary: [AIResearchWorkPatches.cs](../Patches/AIResearch/AIResearchWorkPatches.cs), [AIResearchUpdateWorkTranspiler.cs](../Patches/AIResearch/AIResearchUpdateWorkTranspiler.cs), [AIResearchWorkService.cs](../Systems/AIResearch/Work/AIResearchWorkService.cs), [AIResearchProgressProcessor.cs](../Systems/AIResearch/Work/AIResearchProgressProcessor.cs), [AIResearchDepartmentManager.cs](../Systems/AIResearch/Departments/AIResearchDepartmentManager.cs).
- AI Studio assignment and eligibility: [AIStudioAssignmentManager.cs](../Systems/AIModels/AIStudioAssignmentManager.cs), [AIStudioEligibilityValidator.cs](../Systems/AIModels/AIStudioEligibilityValidator.cs), [AIStudioRuntimeComposition.cs](../Systems/AIModels/AIStudioRuntimeComposition.cs), [VanillaAIStudioProjectResolver.cs](../Systems/AIModels/VanillaAIStudioProjectResolver.cs), [AIStudioProjectBinding.cs](../Systems/AIModels/AIStudioProjectBinding.cs), [AIStudioModelAssignment.cs](../Systems/AIModels/AIStudioModelAssignment.cs), [AIStudioWorkCategory.cs](../Systems/AIModels/AIStudioWorkCategory.cs).
- Model/evaluation/persistence: [AIModelType.cs](../Systems/AIModels/AIModelType.cs), [AIModelCatalog.cs](../Systems/AIModels/AIModelCatalog.cs), [AIModelVersion.cs](../Systems/AIModels/AIModelVersion.cs), [AIModelTechnologySnapshot.cs](../Systems/AIModels/AIModelTechnologySnapshot.cs), [ModelEvaluationResult.cs](../Systems/AIModels/ModelEvaluationResult.cs), [AIModelContributionSkillMetricProvider.cs](../Systems/AIModels/AIModelContributionSkillMetricProvider.cs), [AIModelManagerPersistence.cs](../Systems/AIModels/AIModelManagerPersistence.cs).
- Existing assignment/persistence tests: [AIStudioAssignmentTests.cs](../Tests/AIStudioAssignmentTests.cs), [AIStudioPersistenceTests.cs](../Tests/AIStudioPersistenceTests.cs). These cover project-scoped AI Studio behavior, not office productivity. No productivity-specific contribution calculator, office assignment, or ordinary game-development Harmony test coverage was identified.
- Target assembly configuration: [Mgt2Mod.csproj](../Mgt2Mod.csproj).

**Audit result:** The approved feature is architecturally plausible, but the core employee contribution integration and office identity contracts are not verified against the supported game assembly. Verdict: **Not feasible with currently verified APIs**. No implementation or tests were performed.
