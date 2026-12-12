# AIS-BE-03 — AI Studio Project Content Input Audit

## Executive finding

One genuine project-content source is available: the structured design configuration held by the vanilla `gameScript` for a game currently in development. It contains selected gameplay and engine features, genre/theme choices, platform choices, and allocated design points. Vanilla save/load code persists these values, and vanilla review logic consumes related fields.

This is **not** source code, a project-authored texture/material, or project audio. The investigated `gameScript` exposes configuration and review metrics, not those underlying artifacts. Of the proposed directions, a deterministic **project design-configuration fit review** has the strongest input evidence, but it is **conditional, not ready for implementation**: the existing game computes feature-fit data and has design-menu button methods named for selecting matching gameplay features, the current AI Studio workflow catalog has no `Gameplay` specialization mapping, and there is no verified meaningful role for an assigned model or its technology snapshot. The button methods' full behavior was not independently decompiled, so their exact overlap remains to be confirmed.

Accordingly, no first AI Studio capability is recommended for implementation yet. The smallest prerequisite is a focused product decision defining one player action the capability enables that vanilla's existing feature-selection and review feedback do not already provide, plus whether model specialization is merely an eligibility gate or must contribute a real, deterministic behavior. If no such behavior can be defined without inventing model effects, stop rather than implementing a decorative report.

## Scope, method, and assembly provenance

This was a read-only repository and assembly investigation. No source code or game behavior was changed. The assembly inspection used reflection metadata and method IL from a local assembly copy; it did not use an installed decompiler or add a dependency.

The configured reference in [Mgt2Mod.csproj](../Mgt2Mod.csproj) points to:

`F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2\Mad Games Tycoon 2_Data\Managed\Assembly-CSharp.dll`

That file is not present in the configured directory. The inspected copy is instead:

`F:\Games-Mood\MGT2-RoomProbe-Test\Mad Games Tycoon 2_Data\Managed\Assembly-CSharp.dll`

The copy is 3,034,624 bytes, reports file/product version `0.0.0.0`, has MVID `540f0e40-727e-4ed5-a8b6-1d988c4ec8e4`, and SHA-256 `38E32C3372F9D8D9F1CC472C43B62168F3D4003007ECD13E6A854108D076EA17`. Since it is outside the configured game directory, this report does **not** establish that the copy is the exact assembly for the supported installation. Verify the same findings against the configured/target game build before implementation.

## Production project lookup, ownership, and lifecycle boundary

The existing production integration is a useful boundary for any later input capture:

- [VanillaAIStudioProjectResolver.cs](../Systems/AIModels/VanillaAIStudioProjectResolver.cs) resolves a project from `Main` and the game registry's `arrayGamesScripts`, matches `gameScript.myID`, derives lifecycle from `inDevelopment` and `isOnMarket`, and recognizes the player's company through `developerID` and `IsMyGame()`.
- [AIStudioEligibilityValidator.cs](../Systems/AIModels/AIStudioEligibilityValidator.cs) requires an in-development project and validates current campaign/company identity and project ownership before allowing an operation.
- [AIStudioAssignmentManager.cs](../Systems/AIModels/AIStudioAssignmentManager.cs) separates active assignment retrieval (`GetAssignmentsForProject`) from historical reads (`GetHistoricalAssignmentsForProject`). Any future execution/input-capture path must use the active route and must not use historical reads as authorization.
- The game project object is a Unity `gameScript` component. A future adapter should capture on the game/main thread, copy only required primitive values and arrays into mod-owned data, and avoid retaining Unity component references or mutating the project.

This gives a production ownership/lifecycle check, but it does not make every field on `gameScript` safe to consume. A capability must still validate field presence, lengths, ranges, and catalog mapping after resolution.

## Project-content sources found

### Structured design configuration — verified input source

The inspected `gameScript` includes project identity/ownership and development state (`myID`, `developerID`, `ownerID`, `inDevelopment`, `isOnMarket`) as well as configuration fields including:

- `maingenre`, `subgenre`, `gameMainTheme`, and `gameSubTheme`;
- `gameGameplayFeatures` and `gameEngineFeature`;
- platform selections such as `gamePlatform`;
- design-point allocations such as `gameAP_Gameplay`, `gameAP_Grafik`, `gameAP_Sound`, and `gameAP_Technik`;
- design-focus arrays including `Designschwerpunkt` and `Designausrichtung`.

These are real game-project settings, not inferred inputs. The project is created as a `gameScript` component by the game's project registry. `savegameScript.SaveGames` writes project feature fields, and `savegameScript.LoadGames` restores them when rebuilding game objects. This is evidence that the data belongs to the project and survives ordinary game save/load; it is not permission for the mod to rewrite vanilla save data.

The related `gameplayFeatures.GetBonus(int, int, int)` method reads the vanilla `gameplayFeatures_GOOD` and `gameplayFeatures_BAD` tables. `gameScript.CalcReview(bool)` consumes project feature/engine configuration and genre-related data. `Menu_DevGame.BUTTON_AllPassendenGameplayFeatures` and corresponding addon/change-gameplay menu methods reference the gameplay-feature catalog. Their names indicate likely overlap with a fit advisory, but their full behavior was not independently decompiled. The configuration has real gameplay semantics; vanilla certainly calculates reviews, while the precise player-facing feature-fit feedback still needs confirmation.

`gameScript.beschreibung` is a description string, not source code. No project source representation or code-analysis input was found.

### Textures/materials — no project-authored input verified

No project-owned `Texture2D`, material, shader, or project asset collection was found on the inspected `gameScript` surface. `gameScript.GetScreenshotTexture2D()` delegates to `genres.GetScreenshotTexture2D(genre, graphicsPoints)`; the associated screenshot textures are held by the genre catalog. That is a genre/catalog screenshot, not evidence of an image authored for or stored by the project. Global Unity materials/textures elsewhere in the assembly are not project assets and should not be repurposed as such.

### Audio — no project audio sample verified

The project exposes values such as `points_sound`, sound-review data, `soundStudio`, and `gameAP_Sound`. These describe project configuration or outcomes; they are not audio samples, PCM buffers, or project-associated `AudioClip` inputs. Sound playback objects and environmental audio fields elsewhere in the assembly do not establish project ownership.

## Candidate comparison

| Candidate | Required project input and evidence | Gameplay value and deterministic feasibility | Model/snapshot fit | Assessment |
|---|---|---|---|---|
| Static Analysis | Requires source text, syntax trees, or project code artifacts. The inspected `gameScript` provides configuration and `beschreibung`, not source code. | No safe project input was identified; analysis would require inventing or scraping code. | A programming specialization cannot make absent source data available. | **Unavailable** |
| Material Consistency | Requires project material/texture assets and their references. No project-owned assets were found. The screenshot method resolves genre/catalog imagery. | No valid project input; analyzing global/catalog assets would misrepresent them as the project's work. | Graphics specialization and technology snapshots have no project asset to operate on. | **Unavailable** |
| Mix Analysis | Requires project audio samples, stems, or a measurable project mix. The project exposes sound settings and scores, not samples. | No raw project audio input was found for deterministic analysis. | An audio specialization cannot infer a mix from a score or studio flag. | **Unavailable** |
| Design-configuration fit review | Requires current genre/theme, feature selections, point allocations, focus, and catalog interpretation. Those values exist on `gameScript` and are consumed by vanilla review logic. | A deterministic explanation of feature/genre fit is technically plausible, but existing vanilla review and matching-feature controls may already provide the actionable result. | The work is gameplay/design-oriented, but `Gameplay` is not wired to a supported specialization in `AIStudioWorkflowSupportCatalog.CreateInitial`; the current catalog maps graphics, programming-to-technical, and audio only. No meaningful model contribution or technology-snapshot gate is established. | **Conditional; strongest input candidate, not implementation-ready** |

`gameplayFeatures.GetBonus` is a potentially useful read-only source for vanilla's feature-fit result. Its inspected IL reads catalog tables and returns a value; it does not establish a novel AI Studio outcome. Do not call `gameScript.CalcReview` from an advisory path without separately proving its side-effect behavior: it is a broad review calculation, not an established pure query API.

## Recommended direction and readiness

The strongest direction to investigate further is a **design-configuration fit review**, not static analysis, material analysis, or mix analysis. This is a recommendation for the next product/architecture decision, **not approval to implement a capability**.

An eventual input snapshot would need, at minimum:

- campaign ID, player company ID, vanilla game ID, and a resolved `InDevelopment` state;
- the exact genre/subgenre/theme selections;
- feature and platform selections, point allocations, and design-focus values;
- the game/catalog build identity and a verified mapping from positional feature indexes to semantic identifiers.

The positional arrays and catalog indexes are a compatibility risk: stable semantic IDs were not verified in the inspected API. A future snapshot must not silently reinterpret an index under a different game/catalog build. Localized display names alone are not suitable stable identifiers.

No output contract is recommended yet. A report that repeats vanilla's existing fit calculation is not sufficient justification. Before implementation, define a specific, player-actionable result that adds value beyond existing selection controls and reviews. Also decide whether the assigned model only authorizes the operation or has a supported deterministic role. Do not claim that a model performs inference, do not add arbitrary multipliers, and do not invent effects for technology snapshots.

The existing [AIModelVersion.cs](../Systems/AIModels/AIModelVersion.cs) preserves exact released model-version identity and an immutable `TechnologySnapshot`. That provenance is suitable for a later execution record, but it does not itself supply capability behavior. [AIStudioWorkCategory.cs](../Systems/AIModels/AIStudioWorkCategory.cs) defines `Gameplay`, while `AIStudioWorkflowSupportCatalog.CreateInitial` does not register a gameplay specialization. Routing this candidate through `ai-model.programming` would be unjustified because no source code is available.

## Minimum future integration boundary

If the prerequisite decision approves a non-duplicative result, keep the first implementation narrow:

1. Capture a validated, detached snapshot only from an active, player-owned, in-development project through the existing resolver/assignment boundary.
2. Validate every selected index and point value against the matching loaded catalog/build; reject unknown, malformed, or mismatched content explicitly.
3. Use a typed input/result for that single behavior. Reuse an existing side-effect-free vanilla query only after its contract is verified; do not modify vanilla state or save data.
4. Require the exact released assignment and model version for the active workflow; separately define and test the role of specialization and any named technology snapshot requirements before making them execution preconditions.
5. Persist mod-owned result/provenance only after the behavior and compatibility semantics are approved. Preserve exact campaign/company/project/model/version identities and the source catalog/build fingerprint.

No registry framework, scheduler, retries, or asynchronous service is justified by the evidence gathered here.

## Focused testing strategy for a later approved capability

No capability tests can be specified as passing before its behavior is approved. A future local suite should include:

- active player project capture and a deterministic repeated result for identical snapshots;
- missing project, wrong campaign/company, released/shelved project, and malformed/null/short feature arrays rejected without mutation;
- out-of-range or unknown catalog indexes rejected, and build/catalog mismatch never silently remapped;
- exact released model/version accepted, unreleased/unknown version and incorrect specialization rejected;
- technology snapshot absent/present cases only after explicit requirements are defined;
- parity checks against the verified vanilla fit query where the approved contract relies on it;
- persistence round-trip for project/campaign/company identity, exact model/version IDs, result, and catalog/build provenance;
- historical assignment retrieval remains read-only and never authorizes capture or execution.

## Risks and unresolved decisions

1. **Assembly provenance:** the configured game's `Assembly-CSharp.dll` is unavailable; the inspected copy may differ from the supported target build.
2. **No source/assets/audio:** the three previously investigated content types have no verified project-owned input.
3. **Value duplication:** vanilla already computes review/feature-fit data and exposes matching-feature selection. The unique player action from an AI Studio result is undefined.
4. **No gameplay specialization mapping:** current initial workflow support does not register `AIStudioWorkCategory.Gameplay`.
5. **No model effect established:** exact model/version provenance exists, but no model inference or technology-snapshot semantics for this candidate were found.
6. **Catalog compatibility:** positional project arrays need a stable, build-aware interpretation before snapshots can be safely persisted or compared.
7. **Side effects:** do not assume broad vanilla calculation methods are pure; inspect any chosen call path and prove it does not mutate live game state.

## Next-phase task breakdown

1. Confirm the target `Assembly-CSharp.dll` provenance and repeat the narrow API checks against that exact supported build.
2. Compare native design-feature feedback and `GetBonus` behavior with a proposed player action; write an acceptance criterion that demonstrates non-duplicative gameplay value.
3. Decide whether an approved design-review capability can legitimately use an assigned model (eligibility/provenance only) or requires a real, deterministic model/technology behavior. If the latter cannot be supported without invented effects, reject this candidate.
4. Verify stable feature/catalog identifiers and build compatibility; define a detached snapshot only after that mapping is established.
5. Only then create a separate implementation task with a precise input/result contract and focused local tests.

## Verification performed

- Read the configured project reference, AI Studio project resolver, eligibility, assignment, and workflow/model-version boundaries, and the prior backend-status and first-capability design documents.
- Inspected the local `Assembly-CSharp.dll` metadata and IL for project feature-fit/review methods, project creation/screenshot access, and vanilla project save/load.
- No source files were modified. No game was launched. No Unity/Harmony integration tests, builds, or local test suites were run.
