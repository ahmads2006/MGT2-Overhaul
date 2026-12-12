# AI-Assisted Productivity — Verified API Investigation

## 1. Final verdict

**CONDITIONALLY SUPPORTED**

- **[Verified from the official assembly]** The supported `Assembly-CSharp.dll` exists at the requested Steam installation path and its SHA-256 and MVID match the official-installation verification report.
- **[Verified from the official assembly]** Ordinary employee work reaches task-specific methods that accept a mutable `Single` contribution amount. The relevant work methods have the employee as `this`, and `UpdateWork()` has the current room reference available.
- **[Inferred from IL behavior]** A narrow Prefix on selected task `Work` methods can adjust only the contribution amount if a scoped employee/current-room context is established around `characterScript.UpdateWork()` and revalidated at the sink. This avoids changing employee attributes or globally changing productivity.
- **[Verified from mod source]** Existing AI Studio validation can check current-company ownership, an exact released version, a passing evaluation, and a supported workflow. Existing assignments, however, are project/workflow-scoped rather than office-scoped.
- **[Unresolved]** The productivity formula, complete specialization-to-work mapping, room ownership/lifecycle contract, and runtime Harmony compatibility are not established. Therefore, the source-level integration path is credible, but implementation should wait for the listed design and identity decisions.
- **[Unresolved]** No build, test, Unity/Harmony integration test, or game launch was performed for this investigation. Metadata and IL inspection do not prove runtime patch compatibility.

## 2. Verified target assembly

| Property | Evidence |
|---|---|
| Path | **[Verified from the official assembly]** `F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2\Mad Games Tycoon 2_Data\Managed\Assembly-CSharp.dll` |
| SHA-256 | **[Verified from the official assembly]** `38E32C3372F9D8D9F1CC472C43B62168F3D4003007ECD13E6A854108D076EA17` |
| Assembly version | **[Verified from the official assembly]** `0.0.0.0` |
| MVID | **[Verified from the official assembly]** `540f0e40-727e-4ed5-a8b6-1d988c4ec8e4` |
| Inspection method | **[Verified from the official assembly]** Reflection-only metadata loading and IL decoding; no game method was invoked. |

## 3. Employee work and contribution paths

### 3.1 Scheduler and room-type dispatch

**[Verified from the official assembly]** `characterScript.UpdateWork()` is a `Void` method. It dispatches from `characterScript.roomS_.typ`; the following are relevant dispatches observed in its IL:

| `roomScript.typ` | `UpdateWork()` calls | Evidence |
|---|---|---|
| `1` | `WORK_Engine(roomScript)`, `WORK_Game(roomScript, Int32)`, `WORK_Update(roomScript)`, `WORK_F2PUpdate(roomScript)` | **[Verified from the official assembly]** IL call sites at `0x059B`, `0x05AB`, `0x05BA`, and `0x05C9`. |
| `3` | `WORK_Bugfixing(roomScript)`, `WORK_GameplayVerbessern(roomScript)`, `WORK_Spielbericht(roomScript)` | **[Verified from the official assembly]** IL call sites at `0x064A`, `0x0659`, and `0x0668`. |
| `4` | `WORK_GrafikVerbessern(roomScript)` | **[Verified from the official assembly]** IL call site at `0x0698`. |
| `5` | `WORK_SoundVerbessern(roomScript)` | **[Verified from the official assembly]** IL call site at `0x06A7`. |
| `10` | `WORK_AnimationVerbessern(roomScript)` | **[Verified from the official assembly]** IL call site at `0x06B6`. |
| Fallback after the room-type dispatch | `WORK_Polishing(roomScript)`, `WORK_ContractWork(roomScript)`, then `WORK_Untersteutzen(Int32)` | **[Verified from the official assembly]** IL call sites at `0x0701`, `0x0710`, and `0x071A`; each preceding Boolean result can return from `UpdateWork()`. |

**[Verified from the official assembly]** The core work methods are instance methods on `characterScript` and return `Boolean`. Their task-specific contribution calls are direct calls from these employee work methods. `WORK_Untersteutzen(Int32)` is an additional dispatch path: it reads `taskUnterstuetzen.rS_` from the support task and invokes employee work methods on that target room, using the same employee instance as `this`.

### 3.2 Main game point contributions

**[Verified from the official assembly]** The principal path is:

`characterScript.UpdateWork()` -> `characterScript.WORK_Game(roomScript, Int32)` -> `roomScript.GetTaskGame()` -> `taskGame.Work(Single, Int32)` -> updates to `gameScript` point fields.

`taskGame.Work(Single, Int32)` is `Void`; it has no employee or office parameter. Its `what` argument selects the point field:

| `what` | Amount source in `WORK_Game` | Applied field |
|---:|---|---|
| `0` | `characterScript.s_gamedesign` | `gameScript.points_gameplay` |
| `1` | `characterScript.s_grafik` | `gameScript.points_grafik` |
| `2` | `characterScript.s_sound` | `gameScript.points_sound` |
| `3` | `characterScript.s_programmieren` | `gameScript.points_technik` |

**[Verified from the official assembly]** Each of those four cases adds the incoming `Single` to its corresponding field. The `WORK_Game` call sites pass these values at `0x029F`, `0x0352`, `0x03E5`, and `0x0499`.

**[Verified from the official assembly]** `WORK_Game` starts with one selected category and can select a second distinct category through its critic path. Category selection consults the game's `gameAP_Gameplay`, `gameAP_Grafik`, `gameAP_Sound`, and `gameAP_Technik` values. Consequently, a work invocation can result in one or two normal point contributions, not necessarily one contribution of every category.

**[Verified from the official assembly]** The normal `WORK_Game` amounts are generated from the relevant employee skill using `Random.Range`, multiplied by a workstation-quality factor, passed through `GetWorkResult(Single)`, and then subject to category-specific perk/development conditions. `GetWorkResult` applies the `personal_druck` factor (`0.8` or `0.6` for the corresponding switch cases; otherwise unchanged) and calls `mainScript.Round(amount, 1)`.

**[Verified from the official assembly]** `taskGame.Work` also receives non-point work values: `what=4` and `what=6` are bug-related paths, and `what=5` is a hype path. These must not be treated as one of the four ordinary AI Studio categories.

**[Verified from the official assembly]** In the `taskGame.Work` branch where `gameScript.devPoints > 0`, the point amount is applied and the method decrements `devPoints` and `devPoints_Gesamt` by one. A separate branch handles the no-remaining-dev-points case. Changing the float therefore does not change the per-call decrement in the positive-devPoints branch.

### 3.3 Specialized game and other development tasks

**[Verified from the official assembly]** The task-specific methods below expose a narrow amount parameter. `GetWorkResult` and employee learning calls remain in the vanilla work methods; the task `Work` methods are the sinks where task state or game point state is changed.

| Employee work method | Signature and task sink | Skill field read | Applied result |
|---|---|---|---|
| `WORK_GrafikVerbessern` | `WORK_GrafikVerbessern(roomScript): Boolean` -> `taskGrafikVerbessern.Work(Single, Int32): Void` | `s_grafik` | **[Verified from the official assembly]** `what=1` adds the amount to `gameScript.points_grafik`; `what=5` is a hype path. |
| `WORK_SoundVerbessern` | `WORK_SoundVerbessern(roomScript): Boolean` -> `taskSoundVerbessern.Work(Single, Int32): Void` | `s_sound` | **[Verified from the official assembly]** `what=2` adds the amount to `gameScript.points_sound`; `what=5` is a separate hype path. |
| `WORK_GameplayVerbessern` | `WORK_GameplayVerbessern(roomScript): Boolean` -> `taskGameplayVerbessern.Work(Single, Int32): Void` | `s_gametests` | **[Verified from the official assembly]** `what=0` adds the amount to `gameScript.points_gameplay`; `what=5` is a separate hype path. |
| `WORK_AnimationVerbessern` | `WORK_AnimationVerbessern(roomScript): Boolean` -> `taskAnimationVerbessern.Work(Single, Int32): Void` | `s_programmieren` | **[Verified from the official assembly]** `what=3` adds the amount to `gameScript.points_technik`, not a distinct animation point field; `what=5` is a separate hype path. |
| `WORK_Engine` | `WORK_Engine(roomScript): Boolean` -> `taskEngine.Work(Single): Void` | `s_programmieren` | **[Verified from the official assembly]** The task amount is subtracted from `engineScript.devPoints`; task completion occurs at zero. |
| `WORK_Bugfixing` | `WORK_Bugfixing(roomScript): Boolean` -> `taskBugfixing.Work(Single): Void` | `s_gametests` | **[Verified from the official assembly]** The amount reduces `taskBugfixing.pointsLeft`; completion removes one unit from `gameScript.points_bugs`. |
| `WORK_Update` | `WORK_Update(roomScript): Boolean` -> `taskUpdate.Work(Single): Void` | `s_programmieren` | **[Verified from the official assembly]** The amount reduces `taskUpdate.pointsLeft` and can complete the task. |
| `WORK_Polishing` | `WORK_Polishing(roomScript): Boolean` -> `taskPolishing.Work(Single, roomScript, Boolean): Void` | Skill depends on the work room type | **[Verified from the official assembly]** The task sink selects `points_gameplay` for room type `3`, graphics for `4`, sound for `5`, and technical for `10`; the Boolean argument enables the separate hype behavior. Normal polishing work uses a skill-derived amount scaled by `0.1`. |

**[Verified from the official assembly]** Several work methods may call their task sink more than once. For example, graphics, sound, gameplay-improvement, animation, engine, bugfixing, and update work have critic-dependent second contribution calls; some also have a separate hype call. A sink Prefix would run once per actual invocation, so it must filter the task's category/flags and must not also apply a bonus in the caller.

**[Inferred from IL behavior]** The float does not mean the same thing for every task: it directly adds game points in the point-producing tasks, subtracts engine/update progress, or advances bugfix task progress. A single shared multiplier would therefore change distinct gameplay semantics and should not be introduced without an approved contribution contract.

### 3.4 Support work and additional task scope

**[Verified from the official assembly]** `WORK_Untersteutzen(Int32)` reads its target room from `taskUnterstuetzen.rS_` and sequentially tries research, engine, game, marketing, update, bugfix, gameplay, graphics, sound, animation, polishing, hardware, and other work methods. It returns as soon as one of those methods reports work handled.

**[Inferred from IL behavior]** In this route, the employee performing support work is `this`, while the `roomScript` argument can be the supported task's room. An office-based bonus must use the employee's actual current room for office assignment, not mistake the target task room for the employee's office.

**[Verified from the official assembly]** `WORK_ContractWork`, `WORK_ArcadeProduction`, hardware/console tasks, F2P updates, and other task methods are separate paths with their own skill inputs and task sinks. Their inclusion in the initial AI productivity scope is not defined by the current four `AIStudioWorkCategory` values.

**[Unresolved]** Whether support, contracts, bug fixing, engine development, game updates, hardware/arcade work, and polishing should receive the benefit must be decided by the feature's compatibility contract. They should not be swept in by a global `GetWorkResult` patch.

## 4. Harmony integration candidates

| Candidate | Verified behavior | Assessment |
|---|---|---|
| `characterScript.UpdateWork()` Prefix/Finalizer | **[Verified from the official assembly]** The scheduler has the employee instance and current `roomS_`; it calls the work methods synchronously in its IL. | **[Inferred from IL behavior]** Suitable as a scope boundary for capturing the employee and current room, but not as the amount-adjustment point. A Prefix alone has no individual contribution amount. |
| `characterScript.WORK_*` Prefix | **[Verified from the official assembly]** The instance method has the employee, and its room parameter may be the target work room. | **[Inferred from IL behavior]** Suitable for validation or a scope, but the amount is computed and stored in locals; a Prefix cannot directly change the particular sink amount. A caller Transpiler would be version-sensitive. |
| `characterScript.GetWorkResult(Single)` Prefix | **[Verified from the official assembly]** It receives a float and has the employee as `this`, but no category/task argument. It is called by many work methods. | **[Inferred from IL behavior]** Unsafe as a global productivity patch: it would not distinguish supported categories from unrelated work and can be called multiple times during a work method. |
| `taskGame.Work(Single, Int32)` Prefix | **[Verified from the official assembly]** It can modify `ref Single` before the amount is applied, and `what` distinguishes point/bug/hype cases; it has no employee or room argument. | **[Inferred from IL behavior]** A viable sink only when combined with a validated, one-use employee/current-room scope. Filter to `what=0..3`; leave `4..6` unchanged unless separately approved. |
| `taskGrafikVerbessern.Work`, `taskSoundVerbessern.Work`, `taskGameplayVerbessern.Work`, `taskAnimationVerbessern.Work` Prefixes | **[Verified from the official assembly]** Each has a mutable `Single` and an integer work selector, but no employee parameter. | **[Inferred from IL behavior]** Viable only with the same scoped context and exact selector filtering; do not adjust separate hype calls. |
| `taskEngine.Work(Single)`, `taskBugfixing.Work(Single)`, `taskUpdate.Work(Single)` Prefixes | **[Verified from the official assembly]** Each receives a task-specific amount but no employee/office identity. | **[Inferred from IL behavior]** Potentially narrow sinks, subject to explicit scope and category approval; their amount changes task progress rather than the same point fields as `taskGame.Work`. |
| `taskPolishing.Work(Single, roomScript, Boolean)` Prefix | **[Verified from the official assembly]** The sink has a room-type argument and a separate hype Boolean, but no employee. | **[Inferred from IL behavior]** Can distinguish normal point work from hype, but still requires the employee scope and validation that the passed room is the employee's current room. This distinction matters for the support-work path. |

**[Inferred from IL behavior]** The least invasive candidate is a dedicated `UpdateWork()` Prefix/Finalizer scope that captures the employee object, employee ID, live `roomS_`, room ID/type, and work-state identity, plus narrowly targeted Prefixes on only approved task sinks that modify `ref __0` once. Each sink should revalidate that the employee still has the same current room (`roomID`, `roomS_` reference, `roomS_.myID`, and `roomS_.typ`) and that the assigned model/version remains eligible. No employee skill or base attribute needs to be written.

**[Verified from mod source]** The current AI Research integration already uses a stack-scoped work-cycle token around `UpdateWork()` and a Finalizer to close it. Its `WORK_Forschung` and `taskForschung.Work` patches are specific to Research Rooms and should not be reused as graphics/audio/programming targets.

**[Verified from mod source]** The AI Research `UpdateWork()` patch also has a narrowly guarded Transpiler and checks for foreign `UpdateWork` Transpilers. A productivity implementation should avoid adding an `UpdateWork` Transpiler; a new Prefix/Finalizer plus task-sink Prefixes avoids that specific conflict pattern.

**[Unresolved]** Harmony patch composition/order, the exact runtime-generated method bodies, and compatibility with other installed patches were not tested. No patch should be described as runtime-safe until it is exercised against the supported game runtime.

## 5. Employee, office, and membership identity

| Finding | Evidence |
|---|---|
| Employee identity fields | **[Verified from the official assembly]** `characterScript.myID` is `Int32`; `roomID` is `Int32`; `roomS_` is `roomScript`; `beruf`, `iDoWork`, workstation ID/reference fields are also present. |
| Room identity/work fields | **[Verified from the official assembly]** `roomScript.myID` and `roomScript.typ` are `Int32`. `roomScript.mitarbeiterZugeteilt` is also `Int32`. |
| `GetMitarbeiter()` meaning | **[Verified from the official assembly]** `roomScript.GetMitarbeiter()` returns `mitarbeiterZugeteilt` directly; it is not an employee roster/list. |
| Live assignment resolution | **[Verified from the official assembly]** `characterScript.UpdateMyRoom()` resolves the name `Room_<roomID>` through `GameObject.Find`, obtains `roomScript`, and clears `roomID` to `-1` when the room cannot be resolved. `UpdateWork()` dispatches using `roomS_`. |
| Pickup/drop changes | **[Verified from the official assembly]** `PickUp()` sets `roomID=-1` and `roomS_=null`. `DropChar(Vector3)` assigns the map's room ID on a valid drop or clears the assignment when the drop is invalid. |
| AI reassignment changes | **[Verified from the official assembly]** `UpdateKI(Boolean)` assigns both `roomS_` and `roomID` from a selected live room. |
| Employee save/load | **[Verified from the official assembly]** `SaveMitarbeiter` serializes `myID` and `roomID` into the saved employee data; `LoadMitarbeiter` restores both fields. `CreateCharacter` receives the ID as an argument, and `CreatePlayer` assigns the player ID as `1`. |
| Room save/load | **[Verified from the official assembly]** `SaveRooms` serializes `roomScript.myID` and `typ`; `LoadRooms` restores them. |
| Fresh room IDs | **[Verified from the official assembly]** `buildRoomScript.CreateRoom(Int32, Int32)` chooses a fresh integer with `Random.Range(100, 999999999)` and uses it in the room GameObject name and `roomScript.myID`. |
| Room replacement | **[Verified from the official assembly]** When `replaceRoomID` is supplied, `CreateRoom` finds `Room_<replaceRoomID>` and assigns that same ID to the replacement room. |
| Uniqueness/reuse guarantees | **[Unresolved]** The inspected creation path has no visible collision-check loop, and the replacement path deliberately reuses an ID. Global uniqueness, reuse after demolition, and safe stale-assignment invalidation are not guaranteed by the inspected metadata. |
| Employee ID uniqueness | **[Unresolved]** Employee IDs are supplied by creation/market data and persisted, but the inspected paths do not establish global uniqueness or non-reuse across employee lifecycle operations. Use the employee object reference for an ephemeral work scope rather than relying on `myID` alone. |
| Office ownership | **[Unresolved]** The inspected `roomScript` identity fields do not expose an obvious company-owner field, and no verified room-to-player-company resolver was found in the inspected work path. The current player-company context used by AI Studio does not itself prove a room belongs to that company. |

**[Inferred from IL behavior]** Hires and transfers can be handled without a cached employee-to-model benefit if the model assignment is resolved at each relevant task sink from the worker's live current room. A worker then stops receiving the bonus after `roomID`/`roomS_` changes; a new worker starts receiving it when the live membership is established. This relies on validating the live object/reference pair at contribution time, not on department names or a stale employee cache.

**[Unresolved]** A persistent office assignment needs an explicit room lifecycle policy. The game saves room IDs across save/load, but room replacement can reuse an ID and fresh IDs are random. Before shipping, define behavior for demolition, redesign, room-type change, duplicate IDs, save restoration, and office ownership validation.

## 6. AI model compatibility and available inputs

| Work/skill evidence | Existing specialization/category data | Finding |
|---|---|---|
| **[Verified from the official assembly]** `WORK_Game` gameplay points use `s_gamedesign`; `WORK_GameplayVerbessern` and gameplay polishing use `s_gametests`. | **[Verified from mod source]** `AIStudioWorkCategory.Gameplay` exists, but the initial workflow catalog registers no specialization for it. `ai-model.game-intelligence` uses the GameTesting skill for training. | **[Inferred from IL behavior]** Game intelligence is a plausible candidate for testing-based gameplay improvement, but it does not match the `s_gamedesign` input used for ordinary `taskGame` gameplay points. An explicit mapping decision is required. |
| **[Verified from the official assembly]** Graphics point work reads `s_grafik` and writes `points_grafik`. | **[Verified from mod source]** `ai-model.graphics` is trained from Graphics and is initially mapped to `AIStudioWorkCategory.Graphics`. | **[Inferred from IL behavior]** This is the strongest existing source-supported category/specialization pairing. |
| **[Verified from the official assembly]** Audio point work reads `s_sound` and writes `points_sound`. | **[Verified from mod source]** `ai-model.audio` is trained from Sound and is initially mapped to `AIStudioWorkCategory.Audio`. | **[Inferred from IL behavior]** This is the strongest existing source-supported category/specialization pairing. |
| **[Verified from the official assembly]** Main technical game points read `s_programmieren` and write `points_technik`; engine/update work also reads `s_programmieren`. | **[Verified from mod source]** `ai-model.programming` is trained from Programming and is initially mapped to `AIStudioWorkCategory.Technical`. | **[Inferred from IL behavior]** The programming-to-technical mapping is source-aligned for these contributions. |
| **[Verified from the official assembly]** Animation-specific work reads `s_programmieren`, but its task writes `points_technik`; animation is dispatched from physical room type `10`. | **[Verified from mod source]** `ai-model.animation` uses GameDesign as a provisional training proxy; the catalog explicitly states that a dedicated animation skill field was not confirmed. No Animation work category is defined. | **[Unresolved]** The existing data does not support a safe animation model compatibility mapping. Do not silently map the animation specialization to Programming or Technical. |
| **[Verified from the official assembly]** Bug fixing reads `s_gametests` and modifies bug/task progress. | **[Verified from mod source]** No separate Bugs work category or initial Game-Intelligence workflow is registered. | **[Unresolved]** Whether bug fixing belongs to Gameplay/Game Intelligence or is excluded must be decided. |

**[Verified from mod source]** `ModelEvaluationResult` exposes `OverallResult`, `Passed`, `Metrics`, criterion results, and provenance. The existing `quality.score` metric is a work-weighted average of consumed training-contribution values; it is not a measured game-output productivity benchmark.

**[Verified from mod source]** `AIModelVersion` retains the exact version ID, specialization, owner campaign/company, release date, passing evaluation, source-version lineage, and an immutable `TechnologySnapshot`. The version constructor requires a released project and its recorded passing evaluation.

**[Inferred from IL behavior]** `Evaluation.OverallResult` is available as structured model-quality data, but the code does not define a conversion from it to an employee work multiplier. The score must not be used as a productivity multiplier without an approved formula, range, rounding rule, and missing-data behavior.

## 7. AI Studio assignment architecture

- **[Verified from mod source]** `AIStudioProjectKey` is `(CampaignId, OwnerCompanyId, VanillaGameId)`. `AIStudioModelAssignment` stores that project identity plus `ModelId`, exact `VersionId`, `SpecializationId`, `WorkCategory`, and a revision.
- **[Verified from mod source]** `AIStudioAssignmentManager` stores project bindings and model assignments keyed by project and work category. A binding is validated against a vanilla game project lifecycle; it is not an office identity.
- **[Verified from mod source]** `AIModelManagerPersistence` has parent `StateVersion=8` and nests the AI Studio payload. The current nested payload is `StateVersion=2` and serializes `ProjectBindings` and `ModelAssignments`.
- **[Verified from mod source]** `AIModelDepartmentAssignmentManager` assigns model-training or technology tasks to mod-managed AI Research departments. It is not the released-model-to-company-office assignment required by this feature.
- **[Verified from mod source]** `AIModelManager.TryGetOwnedModel` verifies current campaign/company ownership. `AIStudioEligibilityValidator.TryValidateModelVersion` checks exact version existence, ownership, supported specialization/workflow, and a passing evaluation.

**[Inferred from IL behavior]** Add a separate office-assignment identity and collection rather than overloading `AIStudioProjectKey`, project workflow assignments, or AI Research task assignments. The office record should bind one office identity to one exact released `VersionId`, specialization, and revision, with explicit replace/remove operations.

**[Inferred from IL behavior]** The existing ownership and exact-version checks can be reused or adapted, but the current workflow catalog must be extended only after the office-to-work compatibility decisions are approved. Office ownership must also be verified independently.

**[Inferred from IL behavior]** The least disruptive persistence route is an additive, versioned office-assignment field under the nested AI Studio payload. Older nested v1/v2 payloads should restore with no office assignments while preserving their existing project bindings. Office restoration should reconcile live rooms and revalidate campaign/company, room identity/type, exact released version, passing evaluation, and compatibility before publishing.

## 8. Reusable AI Research patterns

- **[Verified from mod source]** `AIResearchUpdateWorkPatch` opens a `WorkCycleToken` in a Prefix and closes it in a Finalizer; the service uses thread-local stacks to support nested work frames/cycles.
- **[Verified from mod source]** The Research Room path checks `employee.roomID`, `employee.roomS_`, `room.myID`, `room.typ`, employee profession, work state, workstation allocation, and assignment identity; it revalidates the captured assignment before accepting work.
- **[Verified from mod source]** `AIResearchProgressProcessor` validates contribution identity and assignment, then applies accepted work through `IAIResearchService`.
- **[Inferred from IL behavior]** Reusable patterns are scoped identity tokens, stack-safe cleanup, live assignment revalidation, explicit fail-closed behavior, and keeping contribution acceptance separate from its side effects.
- **[Verified from mod source]** Research-specific targets (`WORK_Forschung`, `taskForschung.Work`) and the Research Room physical type are not ordinary development APIs and should not be reused as productivity patch points.

## 9. Remaining risks and incomplete requirements

- **[Unresolved]** The feature still needs an approved deterministic formula that combines model quality and employee skill, including upper/lower bounds and rounding.
- **[Unresolved]** Gameplay/Game Intelligence and Animation mappings are incomplete or mismatched; additional categories such as bugfixing and contract work have no approved mapping.
- **[Unresolved]** The office-to-player-company ownership resolver and lifecycle behavior for room replacement, deletion, and ID reuse need verification.
- **[Unresolved]** Support-work behavior needs a policy distinguishing the worker's current office from the task room being supported.
- **[Unresolved]** The exact Harmony patches have not been installed or run against the game. Reflection/IL findings do not establish runtime compatibility, patch ordering, or interaction with other mods.
- **[Unresolved]** No local test execution or in-game verification evidence exists for this task. No build, test, or game launch was performed.

## 10. Minimal implementation and verification plan

1. **[Unresolved] Design gate:** Approve the supported contribution set, specialization/category mappings, treatment of support and non-game tasks, model-quality input, deterministic formula, cap, rounding, and invalid-data behavior.
2. **[Unresolved] Identity gate:** Verify office ownership and define room-assignment behavior for save/load, demolition, redesign, type changes, replacement ID reuse, and duplicate/random IDs.
3. **[Inferred from IL behavior] Assignment backend:** Add one versioned office assignment per verified office identity, exact released-version references, replacement/removal APIs, and backward-compatible restoration without altering the meaning of project assignments.
4. **[Inferred from IL behavior] Runtime adapter:** Establish an employee/current-room scope around `UpdateWork()` with Prefix/Finalizer tokens. Add only approved task-sink Prefixes that modify the incoming float once; revalidate the employee, live room, model version, and category at the sink. Do not modify employee skills or use a global multiplier.
5. **[Unresolved] Focused local tests for the future implementation:** Test the pure calculator, exact model/version ownership and workflow checks, one-assignment-per-office replacement/removal, save migration, room-change behavior, supported sink/category filters, preservation of unrelated task values, and exactly-once application across critic/bonus calls. Add structural Harmony tests against the verified assembly that fail closed when signatures or IL shape change.
6. **[Unresolved] Runtime verification:** After local validation, run a controlled game integration check in the project's full integration phase; do not treat metadata or structural tests as in-game evidence.

## 11. Reviewed evidence

- **[Verified from the official assembly]** Target `Assembly-CSharp.dll` at the path and identity recorded in Section 2; inspected `characterScript`, `roomScript`, work/task classes, `savegameScript`, `buildRoomScript`, and `mapScript` metadata/IL.
- **[Verified from mod source]** `Patches/AIResearch/AIResearchWorkPatches.cs`
- **[Verified from mod source]** `Systems/AIResearch/Work/AIResearchWorkService.cs` and `AIResearchProgressProcessor.cs`
- **[Verified from mod source]** `Systems/AIResearch/Departments/AIResearchDepartmentManager.cs`
- **[Verified from mod source]** `Systems/AIModels/AIModelType.cs`, `AIStudioWorkCategory.cs`, `AIModelCatalog.cs`, `AIModelVersion.cs`, `ModelEvaluationResult.cs`, `AIModelContributionSkillMetricProvider.cs`, and `AIModelOwnershipValidator.cs`
- **[Verified from mod source]** `Systems/AIModels/AIStudioAssignmentManager.cs`, `AIStudioModelAssignment.cs`, `AIStudioProjectBinding.cs`, `AIStudioEligibilityValidator.cs`, `AIModelDepartmentAssignmentManager.cs`, and `AIModelManagerPersistence.cs`
- **[Verified from mod source]** Prior report `docs/AI-ASSISTED-PRODUCTIVITY-FEASIBILITY-AUDIT.md`, reconciled against the authoritative assembly and current source above.
