# AIS-BE-04 — First Capability Product Decision

## 1. Executive decision

**Decision: REJECT — do not implement Design-Configuration Fit Review as the first AI Studio capability under the current product and backend contracts.**

The candidate has real structured project inputs. The two identical local binaries expose per-feature genre fit, associated gameplay/stat effects, costs and prerequisites, and a one-click operation that selects eligible genre-matching gameplay features; their review screen also presents category percentages and narrative feedback. These observations are not certified against the configured target build. Independently, the repository does not establish a legitimate model role for the candidate: an exact model version can currently provide eligibility and provenance only, with no gameplay specialization or production technology path. A report that repeats the observed vanilla values would be duplicative, and the missing model relationship alone prevents approval under the current contracts.

More importantly, no legitimate AI Model role is currently established. The production system has no gameplay specialization mapping, no capability execution runtime, and no registered technology catalog/progression path. An exact model version can currently provide eligibility and provenance only; its version or technology snapshot does not change this analysis. This does not meet the task's approval bar.

**No player action is approved.** A possible future action—choose a cost-constrained subset of gameplay features with explained trade-offs—would need a product-defined objective and evidence that it is not merely a restatement of vanilla's existing feature controls. No such decision or model relationship is established here.

This verdict is about the candidate and current architecture, not a claim that the available assembly copies are the configured supported build. Their vanilla behavior evidence is detailed below with that limitation.

## 2. Assembly provenance

The configured reference in [Mgt2Mod.csproj](../Mgt2Mod.csproj) is:

`F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2\Mad Games Tycoon 2_Data\Managed\Assembly-CSharp.dll`

That configured file is **missing**.

Two known local game/test locations contain `Assembly-CSharp.dll`:

| Location | Length | SHA-256 | MVID |
|---|---:|---|---|
| `F:\Games-Mood\MGT2_OverhaulMod\Mad Games Tycoon 2\Mad Games Tycoon 2_Data\Managed\Assembly-CSharp.dll` | 3,034,624 | `38E32C3372F9D8D9F1CC472C43B62168F3D4003007ECD13E6A854108D076EA17` | `540f0e40-727e-4ed5-a8b6-1d988c4ec8e4` |
| `F:\Games-Mood\MGT2-RoomProbe-Test\Mad Games Tycoon 2_Data\Managed\Assembly-CSharp.dll` | 3,034,624 | `38E32C3372F9D8D9F1CC472C43B62168F3D4003007ECD13E6A854108D076EA17` | `540f0e40-727e-4ed5-a8b6-1d988c4ec8e4` |

The workspace game folder also has `Mad Games Tycoon 2.exe` reporting Unity `2022.3.2f1 (d74737c6db50)`. Both assemblies report identity `Assembly-CSharp, Version=0.0.0.0`; that assembly version does not identify a game release.

The two local copies are byte-identical by SHA-256 and have the same MVID. This does **not** prove either copy is the assembly at the configured SteamLibrary path or establish that it is the supported target build. **Provenance confidence:** high that the two inspected local files are identical; low/unverified that they match the configured/supported target. No other installation locations were searched.

The method observations in this document come from reflection/IL inspection of those identical local copies. They are useful corroboration, not target-certified behavior. The repository-backed decision remains no-go even without treating these DLL-specific observations as definitive: [AI-STUDIO-BACKEND-STATUS.md](AI-STUDIO-BACKEND-STATUS.md) and [AI-STUDIO-FIRST-CAPABILITY-DESIGN.md](AI-STUDIO-FIRST-CAPABILITY-DESIGN.md) establish that production has no capability executor, no model inference, no gameplay specialization mapping, and no registered technology progression path.

## 3. Vanilla behavior comparison

### What feature data and tooltips expose

In the inspected copies, `gameplayFeatures.GetBonus(int featureIndex, int mainGenre, int subGenre)` reads the `gameplayFeatures_GOOD` and `gameplayFeatures_BAD` tables and returns the vanilla genre-fit factor (`1.5` for good cases, `0.1` for bad cases, and `1` for neutral cases, with main/subgenre combinations considered). Its body only reads those tables and returns a factor; it does not write project fields. It is the clearest read-only query found for genre fit.

`gameplayFeatures.GetTooltip(...)` builds a localized feature tooltip. `Item_DevGame_GameplayFeature.SetData()` assigns it to the UI tooltip. It includes the feature name, description/date, numerical contributions in gameplay/graphics/sound/technical areas, the good- and bad-genre lists, prerequisites, online requirements, and development cost. The UI also renders a good/neutral/bad icon using `GetBonus`.

Thus a player can inspect **why a feature relates to genres and what else it contributes or costs**, not just receive an unexplained AI Studio score.

### What the automatic feature button does

`Menu_DevGame.BUTTON_AllPassendenGameplayFeatures()` is not a read-only query. Its inspected method body:

1. Requires a main genre; otherwise it displays a message.
2. If any gameplay feature is already selected, calls `DisableAllGameplayFeatures()` and returns.
3. Otherwise iterates the gameplay-feature UI items and clicks each eligible item whose `GetBonus(...)` is greater than `0.9` and whose gameplay contribution is available.

The click path reaches `Menu_DevGame.SetGameplayFeature`, changing the menu's selected feature array and recalculating development costs/points. Therefore vanilla already provides an actionable bulk feature-selection operation as well as manual selection and per-feature feedback. It does not appear to solve a user-defined budget-optimization problem, but adding such an objective would be a new product rule, not a verified existing gap.

### What review calculation and report present

`gameScript.CalcReview(bool)` computes actual review values from point totals and game state, including year/difficulty-dependent review curves, platforms, studio configuration, and engine-feature obsolescence. Its method body mutates date/review fields, uses `Range` calls, clamps category/total values, and can call award handling. It also returns immediately when a review is already recorded. It is **not a safe read-only preview API** and must not be called by an advisory capability to estimate a counterfactual.

`Menu_Review.Init(gameScript)` displays review narrative and the `reviewGameplay`, `reviewGrafik`, `reviewSound`, and `reviewSteuerung` percentages; its update path animates the total. `reviewText.GetReviewText(gameScript)` selects localized review text, loads the language review file, uses random selection when text indices are unset, and writes the chosen indices back to the game object. That is also **not a pure query**.

The inspected `CalcReview` body uses already-computed point values and engine data; it is not a pure function that accepts a candidate feature set and returns an advisory result. Reimplementing it to make an AI Studio preview would risk diverging from vanilla behavior.

### Is there a meaningful gap?

The inspected local binaries show a native workflow for inspecting feature effects and genre associations and for selecting currently eligible/non-bad gameplay features. Their review screen shows category outcomes and narrative review text. These are the same broad inputs and player decision a Design-Configuration Fit Review would likely summarize, if this behavior is confirmed for the configured target.

A potentially distinct operation would be a player-approved, cost-constrained ranking of alternative feature subsets, with trade-offs the native all-matching button does not optimize. The repository and inspected methods do not define its objective, demonstrate that the player needs it, or identify a model behavior that makes its results AI Studio results rather than a generic optimizer. It is therefore not a sufficient basis for approval.

## 4. Player-facing value proposition

**Not approved.** No player action and benefit are accepted for implementation.

The only plausible differentiated action identified is: *select or replace a subset of gameplay features that fits a declared development-point budget and show the expected vanilla-defined trade-offs before the player accepts the choice*. The expected benefit would be faster planning under a budget, rather than a repeated genre-fit report.

This remains a hypothesis, not a product requirement. Existing per-feature tooltips already present contribution/cost/prerequisite information, and the bulk button selects eligible features. Before reconsidering, product must establish that budget-aware selection is a real unmet player need, define the objective using documented vanilla semantics, and decide why an assigned AI Model is involved.

## 5. AI Model and technology role

| Role | Current assessment |
|---|---|
| **A. Eligibility/provenance only** | Exact assignment/version checks are supported, but every eligible version would produce the same deterministic result. This is not a meaningful capability relationship by itself and risks using model assignment as a label or paywall. |
| **B. Specialization selects analysis** | Not currently supported for this candidate. `AIStudioWorkCategory.Gameplay` exists, but `AIStudioWorkflowSupportCatalog.CreateInitial` maps Graphics, Programming-to-Technical, and Audio only. No gameplay-design specialization is registered. Adding one would be a product/domain change, not a discovered model behavior. |
| **C. Technology snapshot selects a named rule** | The immutable snapshot contract exists, but production does not register technology definitions/progression policies. No established design-fit technology ID or deterministic rule-set gate exists. A multiplier or invented quality bonus is disallowed. |
| **D. No legitimate role currently established** | **Selected.** The current repository supports exact provenance, not execution behavior, and neither specialization nor snapshot semantics connect a model version to this analysis. |

The production facts are documented in [AI-STUDIO-BACKEND-STATUS.md](AI-STUDIO-BACKEND-STATUS.md) and [AI-STUDIO-FIRST-CAPABILITY-DESIGN.md](AI-STUDIO-FIRST-CAPABILITY-DESIGN.md). No inference, trained weights, quality multiplier, or undocumented game effect is assumed.

## 6. Input compatibility and data semantics

The inspected game project stores gameplay selections in positional `gameScript.gameGameplayFeatures` boolean arrays. `Menu_DevGame.Init_GameplayFeatures()` aligns feature entries to indices in catalog arrays such as `gameplayFeatures_LEVEL`, and UI item `myID` is the index. The `gameplayFeatures` catalog exposes parallel arrays for category contributions, level, cost, prerequisites, localized `NAME_*`/`DESC_*` values, and `GOOD`/`BAD` genre tables. No stable semantic feature-ID array was found in the inspected fields.

Consequences for any future input snapshot:

- Do not persist or compare a bare feature index across game/catalog versions.
- The game build and catalog must be identified. At minimum, record the exact `Assembly-CSharp` SHA-256/MVID plus a versioned fingerprint of the loaded feature and genre catalog data. Assembly identity alone is insufficient if serialized catalog data can change independently.
- Localized display names are not stable identifiers and must not be used to silently remap indexes.
- Unknown/out-of-range indexes, mismatched parallel-array lengths, missing catalogs, and fingerprint mismatches must fail explicitly. Never drop an entry or guess a replacement.
- A detached snapshot is technically feasible by reading project identity/state and copying only primitive fields and arrays on the game thread, then checking that the current player-owned project remains `InDevelopment`. The snapshot must retain its catalog fingerprint and avoid Unity object references.
- Snapshotting does not make `BUTTON_AllPassendenGameplayFeatures`, `SetGameplayFeature`, `CalcReview`, or `reviewText.GetReviewText` safe to call. Do not invoke those mutating/UI paths to create an advisory.

No snapshot was implemented.

## 7. Explicit acceptance criteria for any future reconsideration

Do not open an implementation task for this rejected candidate unless all of the following are satisfied:

1. The supported game installation is identified and its `Assembly-CSharp.dll` fingerprint is verified against the actual configured/target build; the local-copy limitation is resolved.
2. Product approves a concrete player action that is distinct from the existing feature tooltip, eligible-feature bulk selection, and post-review feedback. A cost-constrained alternative recommendation is only a candidate, not an accepted behavior.
3. The objective, constraints, tie-breaking, and explanation are specified using verified game semantics; the result is deterministic and does not claim to predict `CalcReview` by calling or approximating its stateful/random flow.
4. A legitimate model role is approved and implemented: a supported gameplay specialization or an explicitly named, production-available technology-snapshot gate. Eligibility/provenance alone is not sufficient for this proposal; no arbitrary model/version/technology multipliers are allowed.
5. Capture validates campaign, company, project identity, and active `InDevelopment` lifecycle, copies data into an immutable snapshot, and never authorizes from historical assignments.
6. Catalog identity, build fingerprint, index mapping, input limits, and fail-closed behavior for unknown/malformed indexes are defined and tested.
7. Results are advisory and mod-owned; the feature operation changes no vanilla project state unless a separate safe, explicit acceptance path is approved.
8. Focused local tests cover deterministic output, invalid/mismatched catalog input, ownership/lifecycle rejection, exact assigned model/version, the approved model/snapshot rule, and no mutation. Do not claim test success until executed.

## 8. Rejected alternatives

- **Static Analysis:** no project source input is verified; `gameScript.beschreibung` is a description, not code. It cannot be the first capability without a new, genuine input source.
- **Material Consistency:** no project-authored material/texture input is verified. A genre screenshot or global Unity asset would be the wrong subject.
- **Mix Analysis:** project sound metrics/settings are not project audio samples or PCM.
- **Design-Configuration Fit Review:** the input exists, but the inspected local copies' tooltips and feature-selection actions already expose and act on genre-fit information. This overlap is not target-certified, and no distinct approved outcome or model role remains in the repository.
- **Calling `CalcReview`/review text for a preview:** rejected as an integration approach because those methods mutate game state, use random behavior, load localized files, and/or update UI/review fields.

## 9. Recommended next task

Do **not** proceed to a capability implementation or technology-gate task for Design-Configuration Fit Review. The next task, if work continues, should be a bounded **first-capability reselection**: identify a candidate with a verified player-owned input, a distinct player action not already provided by vanilla, and an approved model-specialization or named technology-snapshot role. Reconfirm assembly provenance before relying on any game-specific API. If no candidate meets all three conditions, record that AI Studio has no approved first capability and stop.

## Verification and scope

- Inspected the three requested AI Studio documents, the configured reference in `Mgt2Mod.csproj`, and the two known local game/test assembly copies.
- Compared both available assembly copies by SHA-256 and MVID; they are identical. The configured reference remains unavailable, so target-build provenance is unresolved.
- Inspected IL/reflection for `gameplayFeatures.GetBonus`, `gameplayFeatures.GetTooltip`, `gameScript.CalcReview`, `Menu_DevGame.BUTTON_AllPassendenGameplayFeatures`, relevant feature item/selection UI methods, and `Menu_Review`/`reviewText` presentation methods.
- No source files were modified. No game was launched. No tests or builds were run. No Unity/Harmony integration tests were run.
