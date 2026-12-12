# AI-Assisted Productivity — Approved Calculation Contract

## Status

**Formula and category design finalized from the player's approved decisions. The recommended config bounds still need approval. Implementation is not authorized by this document.**

This is a read-only source/configuration investigation plus documentation. No source, tests, configuration, or persistence models were changed. No build, test, game launch, or office-assignment implementation occurred.

Evidence and decision labels:

- **Player-approved:** explicit product decisions below.
- **Verified:** facts inspected in current mod source or the verified official game assembly.
- **Recommendation:** implementation/configuration guidance not established by existing code.
- **Unresolved:** needs approval, runtime verification, or gameplay calibration before implementation.

## 1. Player-approved decisions

1. Use `quality.score` as a **provisional model-strength proxy**, explicitly not as a measured model-performance percentage.
2. Make the maximum bonus configurable; default `Bmax = 0.20` (20%).
3. Normalize the employee's matching skill linearly: `H = skill / 100`.
4. Use Candidate A:

   `bonusRate = min(Bmax, Bmax * Q * H)`  
   `adjusted = C * (1 + bonusRate)`

5. Initially support only:
   - Graphics model → Graphics
   - Audio model → Audio
   - Programming model → Technical
6. Exclude polishing from the initial release.

## 2. Verified facts and proposed normalizations

### Official game inputs

**[Verified from the official assembly]** The supported game assembly is:

- `F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2\Mad Games Tycoon 2_Data\Managed\Assembly-CSharp.dll`
- SHA-256: `38E32C3372F9D8D9F1CC472C43B62168F3D4003007ECD13E6A854108D076EA17`
- MVID: `540f0e40-727e-4ed5-a8b6-1d988c4ec8e4`

The identity matches the verified-API investigation.

| Category | Live employee field | Type | Approved vanilla point path |
|---|---|---|---|
| Graphics | `characterScript.s_grafik` | `System.Single` | Main game `taskGame.Work` selector `what=1`; direct Graphics-improvement sink selector `what=1`. |
| Audio | `characterScript.s_sound` | `System.Single` | Main game `taskGame.Work` selector `what=2`; direct Sound-improvement sink selector `what=2`. |
| Technical | `characterScript.s_programmieren` | `System.Single` | Main game `taskGame.Work` selector `what=3` only. |

**[Verified from the official assembly]** `characterScript.Learn()` has a hard `100` ceiling for these fields. Its non-specialist cap is `50` normally, `60` with the relevant perk, or `100` under the sandbox skill setting. New-game, labor-market, and save-load paths copy/restore skill values without applying those learning clamps, so `100` is not guaranteed for every externally supplied or restored value.

**[Player-approved calculation rule]** Read the live matching skill at the contribution sink and calculate `H = skill / 100` only for finite inputs in `[0,100]`. Missing, negative, non-finite, or above-100 skill disables assistance for that contribution and preserves the original vanilla amount. Never write to employee skill fields.

### Model metric and `Q`

**[Verified from mod source]** The default evaluation schema `ai-model.evaluation.v1` has one criterion: `quality.score`, weight `1`, minimum score `50`. `AIModelContributionSkillMetricProvider` calculates the metric as a consumed-work-weighted average of training `ContributionValue`s. Those contributions are themselves weighted averages of training employee skill values. The evaluation metric and `OverallResult` have no configured upper bound and are not constrained to a percentage range.

**[Verified from mod source]** The exact released `AIModelVersion` retains its passing evaluation and specialization, but has no normalized productivity strength. With the present single criterion, `OverallResult` equals `quality.score`; do not assume that equality for future multi-criterion schemas.

**[Player-approved proxy; proposed deterministic mapping]** Resolve the exact assigned released version and use its `Evaluation.Metrics["quality.score"]`. Require a passing evaluation, the recognized `ai-model.evaluation.v1` schema, the metric, and score `S >= T`, where the verified default threshold is `T=50`. Define:

`Q = clamp(1 - T / S, 0, 1)`, for valid `S > 0`.

This maps the release threshold to zero and bounds an unbounded score. It is an explicit normalization of a training-contributor skill metric, **not a measured model-performance percentage**. Its relationship to in-game output remains unverified and requires gameplay calibration. Missing or unknown schemas/metrics fail closed; do not substitute a different score.

### Calculation variables

- `C`: original finite, positive vanilla amount at an approved task sink.
- `Q`: normalized exact-version metric above.
- `H`: normalized live employee skill above.
- `Bmax`: live player-configured maximum bonus.

Apply the approved formula:

`bonusRate = min(Bmax, Bmax * Q * H)`  
`adjusted = C * (1 + bonusRate)`

`Q` and `H` are within `[0,1]`; `Bmax` must be finite and within the recommended config range `[0,0.5]` if that range is approved. The bonus is never negative and cannot exceed `Bmax`. With no assistance, invalid inputs, or `C=0`, preserve `C` unchanged.

## 3. Configuration recommendation

### Existing pattern

**[Verified from mod source]** `Plugin.Awake()` registers settings through BepInEx `Config.Bind`, `ConfigEntry<T>`, `ConfigDescription`, and `AcceptableValueRange<T>`. The Research productivity setting is exposed through a static accessor that reads the current `.Value` each time. The AI model base-compute setting is read during manager construction and therefore acts as an initialization value.

**[Verified from mod source]** Existing unrelated ranges include `1.01`–`3.0` for the AI Research multiplier (default `1.25`) and `0.1`–`1000` for base model compute capacity. These show configuration conventions, but do not define a productivity-bonus range for this feature.

### Proposed setting

**[Player-approved default; recommended bounds not yet player-approved]**

| Setting | Recommended value |
|---|---|
| Section | `AI Productivity` |
| Key | `MaximumBonus` |
| Type | `ConfigEntry<float>` |
| Default | `0.20f` |
| Recommended accepted range | `0.0f`–`0.5f` |

Rationale for the proposed bounds:

- `0.0` is a natural player-controlled disable value.
- `0.5` limits any valid calculation to at most `1.5x` the vanilla contribution, even when both normalized factors are maximal.
- The upper bound is a conservative safety guard, not a balance-derived value. The existing Research multiplier reaches `3.0x`, but that different subsystem is not evidence that a comparable value is balanced here.
- No current source convention defines an AI productivity percentage range. The player has approved the 20% default, but **the 50% configurable ceiling still needs approval and later gameplay calibration**.

**[Recommendation]** Read the validated setting live at each contribution sink so a deliberate player configuration change affects all current assignments immediately. Do not snapshot this player-wide preference per office.

Safe invalid-value behavior:

- Missing/unbound entry: use the documented `0.20f` default.
- `NaN`, infinity, or a value outside `[0.0,0.5]`: set the effective cap to zero for that calculation and emit a rate-limited diagnostic; do not clamp malformed input or silently apply a bonus.
- Arithmetic overflow/non-finite adjusted result: preserve the original `C`.

Use the existing BepInEx configuration system; no separate settings system is recommended.

## 4. Exact application rules and sink allowlist

**[Player-approved scope]** Apply the bonus exactly once at the task-specific contribution sink, after the vanilla amount is calculated. Do not adjust both a caller and sink. Every distinct legitimate sink invocation—including a separate critic-driven contribution—may be adjusted once; do not deduplicate separate contributions by employee or work cycle.

| Pair | Initial eligible work | Excluded at that sink |
|---|---|---|
| Graphics → Graphics | Direct ordinary `WORK_Game` → `taskGame.Work` with `what=1`; direct `WORK_GrafikVerbessern` → `taskGrafikVerbessern.Work` with `what=1`. | Hype selector `5`, support-origin calls, polishing. |
| Audio → Audio | Direct ordinary `WORK_Game` → `taskGame.Work` with `what=2`; direct `WORK_SoundVerbessern` → `taskSoundVerbessern.Work` with `what=2`. | Hype selector `5`, support-origin calls, polishing. |
| Programming → Technical | Direct ordinary `WORK_Game` → `taskGame.Work` with `what=3`. | Animation-origin calls, support-origin calls, engine/update progress, and other sinks. |

**[Verified from the official assembly]** `taskGame.Work` also handles bug/hype selectors, dedicated Graphics/Audio/Animation tasks have separate selectors, and Animation writes technical points. Therefore, a matching selector or point destination alone is insufficient: runtime context must validate both the originating employee work method and selector.

**[Player-approved exclusions]**

- Support work (`WORK_Untersteutzen`), even if it reaches an otherwise eligible sink. The employee office and supported task room are different identities.
- Polishing, including category-matched point calls.
- Animation, Gameplay/Game Intelligence, bug fixing, hype, contracts, hardware, arcade, F2P, engine development, updates, and unrelated work.
- Any unsupported or ambiguous caller route.

On missing assignment, assignment replacement/removal, employee transfer, invalid eligibility, unsupported route, invalid input, or zero `C`, the sink receives the unchanged vanilla amount. The assignment and live office membership must be resolved at contribution time; do not cache employee benefits by name or employee ID. Employee skills remain read-only.

Use the vanilla `mainScript.Round(adjusted, 1)` convention used by `GetWorkResult`; its midpoint behavior was not verified. Do not round the bonus separately or force a visible uplift when rounding yields the original value.

## 5. Calculation-contract versioning and persistence

**[Verified from mod source]**

- AIModels parent persistence currently writes `StateVersion=8`.
- Nested AI Studio persistence writes `StateVersion=2` and accepts nested versions `1` and `2`.
- The nested payload currently stores project bindings/model assignments, not office assignments.
- The parent payload deep-clones the nested AI Studio JSON; it does not define office-assignment semantics.

**[Recommendation]**

1. Identify this immutable formula as `ai-productivity-calculation.v1`.
2. Persist that contract ID with every future office assignment. The ID must map permanently to the formula, exact metric ID/schema, threshold `50`, skill normalization/ceiling `100`, and rounding rule. Missing/unknown IDs fail closed; a new formula receives a new ID rather than changing the meaning of v1.
3. Keep `Bmax` as a live global BepInEx setting and do not snapshot it into office assignments. Changing the setting is an explicit player preference change that immediately changes all current bonuses. Formula and normalization semantics remain pinned by contract ID.
4. When office assignment persistence is eventually implemented, add an office-assignment collection and contract IDs in nested AI Studio schema v3. Restore existing v1/v2 project data unchanged and initialize the new office collection empty. The parent AIModels version can remain v8 if only the nested payload changes and the parent shape stays unchanged; any new top-level AIModels field requires a parent version bump.
5. Do not change any persistence schema in this task.

The live-cap choice intentionally prioritizes player control over replaying a prior cap value. If future requirements demand deterministic historical replay, that would require explicitly revisiting and likely snapshotting the effective cap.

## 6. Resolved decisions and remaining risks

### Resolved by the player

- Provisional `quality.score` proxy and its limitations.
- Formula Candidate A.
- Linear `H = skill / 100`.
- Configurable cap with default `0.20`.
- Graphics/Audio/Programming → Graphics/Audio/Technical category pairs.
- Polishing and the other listed unsupported work paths excluded.

### Still requiring approval or investigation

- **Config range approval:** the proposed `0.0`–`0.5` range is reasoned but not player-approved or source-defined.
- **Gameplay calibration:** no evidence establishes the relationship between normalized `quality.score` and real game output or proves that a 20% default is balanced.
- **Office ownership and lifecycle:** verify player-company ownership, room deletion/replacement, ID reuse, and save restoration before assignment persistence.
- **Runtime patch compatibility:** metadata/IL inspection does not prove Harmony patch composition/order or runtime behavior.
- **Origin discrimination:** implementation must prove direct eligible calls are distinguishable from support and Animation routes, including critic repeats, with exactly-once behavior.
- **Migration verification:** nested AI Studio v3 restoration must preserve existing v1/v2 project data and safely default to no office assignments.

## 7. Exact next implementation prerequisites

Do not begin office assignment implementation until these prerequisites are met:

1. Approve or revise the proposed `MaximumBonus` range; retain `0.20` as its default.
2. Resolve and test a reliable live office-to-player-company identity/lifecycle rule, including replacement, deletion, save/load, and ID reuse.
3. Confirm runtime Harmony behavior for direct eligible work calls and prove support/Animation exclusion and per-sink exactly-once semantics.
4. Implement a pure calculator for the versioned formula with focused cases for threshold/missing score, skill bounds, zero contribution, cap bounds, overflow, and exact one-decimal rounding.
5. Implement the BepInEx setting with explicit finite/range validation and disabled-on-invalid behavior.
6. Add future nested AI Studio schema v3 office assignment persistence with `ai-productivity-calculation.v1`; test v1/v2 backward restoration and unknown-contract fail-closed behavior.
7. Only then implement office assignment UI/backend and the narrowly scoped approved sink hooks; leave source and tests unchanged in this design task.

## Evidence reviewed

- **[Verified from the official assembly]** Current official assembly identity, employee skill fields/clamps, work/task contribution sinks, and selectors as recorded in [AI-ASSISTED-PRODUCTIVITY-VERIFIED-API-INVESTIGATION.md](./AI-ASSISTED-PRODUCTIVITY-VERIFIED-API-INVESTIGATION.md).
- **[Verified from mod source]** [Plugin.cs](../Plugin.cs), [AIResearchWorkService.cs](../Systems/AIResearch/Work/AIResearchWorkService.cs), and the AI model evaluation/version sources listed in [AI-ASSISTED-PRODUCTIVITY-CALCULATION-DESIGN.md](./AI-ASSISTED-PRODUCTIVITY-CALCULATION-DESIGN.md).
- **[Verified from mod source]** [AIModelManagerPersistence.cs](../Systems/AIModels/AIModelManagerPersistence.cs) and [AIStudioAssignmentManager.cs](../Systems/AIModels/AIStudioAssignmentManager.cs).
