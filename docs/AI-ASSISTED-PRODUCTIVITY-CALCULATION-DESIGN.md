# AI-Assisted Productivity — Bonus Calculation Design

## Status and scope

**Read-only calculation design. No calculator, source code, tests, persistence, or game behavior was changed. No build, test, or game launch was performed.**

The player has approved `quality.score` as a provisional strength proxy, a configurable bonus cap with a `20%` default, linear employee-skill normalization, Candidate A, the Graphics/Audio/Technical model-category pairs, and exclusion of polishing from the initial release. Those approvals do not make the score-to-effect mapping or cap empirically calibrated.

Evidence labels distinguish **player-approved decisions**, **verified source/game facts**, and **provisional recommendations** that still need configuration-range approval or gameplay calibration.

This design follows the source-level work paths and evidence labels in [AI-ASSISTED-PRODUCTIVITY-VERIFIED-API-INVESTIGATION.md](./AI-ASSISTED-PRODUCTIVITY-VERIFIED-API-INVESTIGATION.md). The authoritative game assembly inspected there was:

- Path: `F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2\Mad Games Tycoon 2_Data\Managed\Assembly-CSharp.dll`
- SHA-256: `38E32C3372F9D8D9F1CC472C43B62168F3D4003007ECD13E6A854108D076EA17`
- MVID: `540f0e40-727e-4ed5-a8b6-1d988c4ec8e4`
- **[Verified from the official assembly]** Rechecked for this design: the SHA-256 and MVID still match.

The approved numeric defaults and formulas below are **not existing game mechanics or calibrated balance facts**. The earlier [Phase 7D strength audit](./PHASE/PHASE-7D-Graphics-Strength-Audit.md) correctly found that the current evaluation data cannot establish a calibrated gameplay bonus or cap. The player has accepted the current metric as a provisional proxy; later gameplay calibration is still required.

## 1. Verified inputs and numeric limits

### Employee skill inputs

| Approved category | Exact game field | Work relationship |
|---|---|---|
| Graphics | `characterScript.s_grafik` | **[Verified from the official assembly]** Used to calculate Graphics point contributions. The field type is `System.Single`. |
| Audio | `characterScript.s_sound` | **[Verified from the official assembly]** Used to calculate Audio point contributions. The field type is `System.Single`. |
| Technical | `characterScript.s_programmieren` | **[Verified from the official assembly]** Used for the `taskGame.Work` technical point selector (`what=3`). The field type is `System.Single`. |

**[Verified from the official assembly]** `characterScript.Learn()` adds to these fields and then applies a hard `100` ceiling to each. In the non-specialist branch it also applies `GetSkillCap()`: `50` normally, `60` with the relevant perk, or `100` when the sandbox skill setting is enabled. The profession-specific skill can bypass this softer cap, but not the hard `100` check.

**[Verified from the official assembly]** New-game and labor-market setup copy skill fields into employees, and `LoadMitarbeiter` restores saved values. The inspected copies do not apply the `Learn()` clamps. Therefore, `100` is a verified learning-time ceiling, **not a proven invariant for every loaded or externally supplied employee value**. A negative lower bound is not established by the relevant setters.

**[Player-approved calculation rule]** Use linear normalization `H = skill / 100` for a finite skill in `[0,100]`. A missing, negative, non-finite, or above-100 skill disables assistance for that contribution and leaves the vanilla amount unchanged. The field is read-only to the feature; employee attributes are never modified.

### Released model strength inputs

**[Verified from mod source]** The default specialization catalog defines one evaluation criterion, `quality.score`, with weight `1` and a provisional minimum score of `50`. `AIModelContributionSkillMetricProvider` calculates it as:

`sum(ContributionValue * ConsumedWork) / sum(ConsumedWork)`

Each `ContributionValue` is itself the specialization-weighted average of the training employee's selected skill inputs. The provider requires positive consumed work and rejects invalid contribution provenance; it does not impose an upper bound on skill values or on `quality.score`.

**[Verified from mod source]** `AIModelEvaluationService` rejects negative metrics, computes `OverallResult` as a weighted average of criteria, and marks evaluation passed only if every criterion reaches its own minimum. Criterion weights must be positive and minimum scores nonnegative, but neither has a configured maximum. The default currently has one criterion, so its `OverallResult` equals `quality.score`; this equality is not a general contract for future multi-criterion schemas.

**[Verified from mod source]** `ModelEvaluationResult` stores `OverallResult`, `Passed`, `Metrics`, criterion results, evaluator schema/version, and provenance. The result model does not constrain scores to `[0,100]`. `AIModelVersion` is immutable and references its exact passing evaluation, specialization, owner, version identity, and lineage. It does not store a normalized productivity-strength value.

**Range distinctions:**

- **Verified range:** the current default `quality.score` release threshold is `50`.
- **Verified constraints:** evaluation inputs are nonnegative; metric and overall score have no declared upper bound.
- **Not a verified range:** values such as `49`, `50`, `80`, or `100` in test fixtures are synthetic test inputs, not measured in-game model scores.
- **Unresolved:** the runtime distribution of training skills and resulting evaluation scores, and any relationship between `quality.score` and game output.

### Existing bounded productivity modifier

**[Verified from mod source]** AI Research defines a configurable `ResearcherProductivityMultiplier` with default `1.25` and accepted range `1.01`–`3.0`. It multiplies final AI Research work for researcher-profession employees. `AIResearchWorkService` validates finite factors at least `1.0`.

This is evidence that the mod already uses a bounded multiplier, but it is **not** balance evidence for office AI models: it applies to a different work system, has a different purpose, and permits up to a `200%` increase over base.

## 2. Recommended model-strength and employee-skill normalization

### Model factor

**[Player-approved proxy; provisional mapping]** Use the exact assigned released version's `Evaluation.Metrics["quality.score"]`, not the latest version, version number, or unqualified `OverallResult`. Require:

1. The assignment resolves to the exact released version and current-company owner.
2. Its recorded evaluation is passing and uses the currently supported evaluator schema (`ai-model.evaluation.v1`).
3. The expected `quality.score` metric exists and is nonnegative.
4. Its value meets that schema's configured minimum `T=50`.

For this schema, propose:

`Q = clamp(1 - T / score, 0, 1)` when `score > 0`; otherwise the metric is invalid.

This is a deliberate normalization, **not** a claim that the score is a percent. It maps the current release threshold to zero strength and maps an unbounded positive raw metric into `[0,1]` without inventing a maximum score. Illustrative mapping:

| Raw `quality.score` | Proposed normalized `Q` |
|---:|---:|
| `50` | `0` |
| `100` | `0.5` |
| `200` | `0.75` |

The map is mathematically bounded but not empirically calibrated and is **not a measured model-performance percentage**. More importantly, `quality.score` measures the skills of consumed training contributors, not a benchmark of model output. It can therefore reward the training workforce twice when combined with the recipient's skill. This limitation is accepted provisionally; later balance work should compare it to model output or replace it with an independent evaluation metric. Unknown evaluator schemas or missing metrics must not be guessed into a strength value.

### Employee factor

**[Player-approved calculation rule]** For the matching category, use its exact live vanilla skill field and normalize against the verified learning ceiling:

`H = skill / 100`, for finite `skill` in `[0,100]`.

Do not modify the field. Read it at the contribution sink so hires and transfers use their current office membership and current skill. This normalization treats `100` as a design scale based on the vanilla learning ceiling; it does not prove that every loaded value is clamped. Values outside the accepted input range fail closed as described above.

## 3. Candidate calculation approaches

Let:

- `C` = the original finite, positive vanilla contribution amount at the approved task sink.
- `Q` = the normalized exact-version model factor above.
- `H` = the normalized relevant employee skill above.
- `Bmax` = proposed maximum fractional bonus.

### Candidate A — multiplicative skill-and-model gate (player-approved)

`bonusRate = min(Bmax, Bmax * Q * H)`  
`adjusted = C * (1 + bonusRate)`

Both factors must be strong to approach the ceiling. This limits the proportional benefit to weak-skill employees and avoids a fixed addition that could overwhelm a small vanilla contribution. Since vanilla `C` already depends on skill, multiplying by `H` makes skill affect both the original amount and the bonus rate; this deliberate double dependence is an accepted design trade-off to monitor during gameplay calibration.

### Candidate B — weighted-average factors

`bonusRate = min(Bmax, Bmax * (Q + H) / 2)`  
`adjusted = C * (1 + bonusRate)`

This provides more assistance when either model or employee skill is strong, even if the other is weak. At `Q=1, H=0`, it still grants half the cap. That makes the system more forgiving but weakens the requirement that both the model and employee meaningfully contribute to bonus strength.

| Illustrative normalized inputs | Candidate A rate | Candidate B rate |
|---|---:|---:|
| `Q=0.5`, `H=0.5`, `Bmax=20%` | `5%` | `10%` |
| `Q=1`, `H=0`, `Bmax=20%` | `0%` | `10%` |

Candidate A is selected by the player because it makes either a weak model or low matching skill a strong limiter. Candidate B is not selected. Neither formula is an existing game mechanic.

## 4. Approved default, configuration recommendation, and numerical examples

**[Player-approved default; not source-verified balance]** Set the configurable `Bmax` default to `0.20` (20%). This makes the default bonus no greater than one fifth of the original contribution, independent of how large an unbounded evaluation score becomes. The value is not derived from game balance data and remains subject to gameplay calibration.

**[Configuration recommendation; range not yet player-approved]** Register `AI Productivity / MaximumBonus` as a BepInEx `ConfigEntry<float>` with default `0.20f` and `AcceptableValueRange<float>(0f, 0.5f)`. A zero minimum is an explicit disable value. A `0.5` maximum limits the multiplier to at most `1.5x` the vanilla contribution even when both normalized factors are maximal. This is a conservative policy guard, not a balance result. Existing configuration patterns establish the mechanism, but no source-defined general productivity range exists; the proposed upper bound needs player approval and later calibration.

For runtime safety, a missing/unbound setting should use the documented `0.20f` fallback. A non-finite or out-of-range value should disable the bonus (`effective Bmax = 0`) and emit a rate-limited diagnostic rather than silently clamping malformed configuration. Read the setting live at each contribution so a deliberate player configuration change applies to all current assignments.

The following examples use Candidate A. `Q` and `H` are already-normalized illustrative values; they are not claims about measured game distributions.

| Illustrative case | Calculation | Result before/after one-decimal rounding |
|---|---|---|
| Model score `100` gives `Q=0.5`; employee `H=0.5`; `C=10.0` | Rate = `0.20 * 0.5 * 0.5 = 0.05`; adjusted = `10.0 * 1.05` | `10.5` |
| Model score `200` gives `Q=0.75`; employee `H=0.8`; `C=8.0` | Rate = `0.20 * 0.75 * 0.8 = 0.12`; adjusted = `8.0 * 1.12` | `9.0` from `8.96` |
| Strong model `Q=0.9`; low skill `H=0.1`; `C=2.0` | Rate = `0.20 * 0.9 * 0.1 = 0.018`; adjusted = `2.036` | `2.0` |
| `Q=0.9`; `H=0.9`; `C=20.0` | Rate = `0.20 * 0.9 * 0.9 = 0.162`; adjusted = `23.24` | `23.2` |
| Passing score exactly `50` gives `Q=0`; any valid `H` and `C=10.0` | Rate = `0`; adjusted = `C` | `10.0` |
| `C=0` | No bonus calculation; return original | `0` |

The low-skill example shows why the proposed formula cannot create a large flat award for a weak employee. Rounding can make a small positive uplift invisible; it must not be amplified to force a visible increase.

## 5. Calculation and application contract

1. **Resolve eligibility before calculation.** At the sink, resolve the worker's live current office and its one exact released-model version. Require current-company ownership, a passing exact-version evaluation, compatible specialization/category, and the supported calculation/evaluator schema. Do not cache office membership by employee ID or use department names.
2. **Use only the original sink amount.** `C` is the vanilla amount passed to the task-specific sink, after vanilla skill, workstation, random, perk, and personal-pressure calculations. Do not recalculate those factors or change employee attributes.
3. **Fail closed.** Missing assignment, unsupported category or caller route, invalid model/version/evaluation, missing metric, invalid skill, non-finite/non-positive amount, or unsafe arithmetic returns the original sink amount unchanged. Record diagnostics in a rate-limited manner; do not substitute a success-shaped default.
4. **Nonnegative bonus only.** `Q` and `H` are constrained to `[0,1]`; `Bmax` must be finite and within the recommended configuration range `[0,0.5]` once approved. The bonus rate is never negative. A zero original amount remains zero; negative or non-finite vanilla values are passed through unchanged.
5. **Rounding.** Apply the bonus once to `C`, then use the same vanilla `mainScript.Round(adjusted, 1)` convention used by `GetWorkResult`. Do not round the bonus separately. The exact midpoint behavior of the vanilla helper was not established; reuse the helper rather than substituting a different tie rule.
6. **Exactly once per contribution.** Install the adjustment at one task sink only—never both the employee caller and sink. Every distinct vanilla sink invocation (including a legitimate critic-driven second contribution) may receive one adjustment. A single invocation must not be transformed by multiple mod paths. Do not deduplicate all calls by employee or week, since that would suppress distinct vanilla contributions.
7. **Exclude non-point values by selector and origin.** Filter task selectors and the originating employee work method. Do not infer eligibility merely from the task class or destination field: Animation can use technical selector `3`, and support work can invoke otherwise approved sinks.
8. **Support route suppression.** A sink reached through `WORK_Untersteutzen` receives no bonus, even when it targets an approved point category. The employee's office and the supported task's room are different identities in that route.
9. **No assignment means vanilla behavior.** Replacing/removing an office assignment or an employee leaving the office must immediately result in an unchanged contribution at the next sink.

## 6. Initial category allowlist and exclusions

**[Player-approved scope]** The initial allowlist is intentionally narrower than every task that happens to read one of these skills or update a related point field.

| Category/model pairing | Initially eligible sink calls | Explicit exclusions |
|---|---|---|
| Graphics model → Graphics | Direct main `WORK_Game` calls to `taskGame.Work` with `what=1`; direct `WORK_GrafikVerbessern` calls to `taskGrafikVerbessern.Work` with `what=1`. Read `s_grafik`. | Hype selector `5`; support-route calls; polishing. |
| Audio model → Audio | Direct main `WORK_Game` calls to `taskGame.Work` with `what=2`; direct `WORK_SoundVerbessern` calls to `taskSoundVerbessern.Work` with `what=2`. Read `s_sound`. | Hype selector `5`; support-route calls; polishing. |
| Programming model → Technical | Direct main `WORK_Game` calls to `taskGame.Work` with `what=3`. Read `s_programmieren`. | Animation sink calls, engine/update task progress, support-route calls, and all other task sinks. |

The word **direct** means the employee's ordinary work route, not a supported task reached through `WORK_Untersteutzen`. These exact origin checks are essential: the same task sink can be reached from support, and Animation also writes technical points.

Excluded from this initial calculation contract:

- **Animation:** its work sink writes technical points using selector `3`, but the task is dispatched from Animation work and has no dedicated AI Studio Animation category or verified mapping. Do not let a Technical model bonus bleed into it.
- **Gameplay/Game Intelligence:** main gameplay points use `s_gamedesign`; specialized gameplay improvement uses `s_gametests`; the current Game Intelligence specialization trains from GameTesting. There is no approved mapping that resolves this mismatch.
- **Bug fixing:** uses GameTesting skill and reduces bug/task progress rather than an approved Graphics/Audio/Technical point contribution. Bug selectors `4` and `6` remain untouched.
- **Support work:** its employee's office differs from the supported task's room, and support is explicitly outside this phase of the calculation contract.
- **Contracts, hardware, arcade, F2P, engine development, and updates:** these are separate work/progress sinks and are not the approved point categories. A shared Programming skill does not make them Technical point contributions.
- **Hype:** task selector `5` and polishing hype flags are not employee point contributions and must remain unchanged.
- **Polishing:** it can add category-specific points, but it is a separate task path with support-route ambiguity. It is explicitly excluded from the initial release.

## 7. Recommended calculation contract

**Final calculation recommendation based on the approved decisions:**

1. Use exact released-version `quality.score` only for the recognized evaluator schema, normalize it relative to its `50` release threshold using `Q = clamp(1 - 50 / score, 0, 1)`, and treat that mapping as a provisional training-quality proxy rather than a measured model-output percentage.
2. Normalize the live relevant employee skill as `H = skill / 100` only for finite values in `[0,100]`.
3. Use Candidate A with the live configurable `Bmax` (default `0.20`): `C' = Round_1(C * (1 + min(Bmax, Bmax * Q * H)))`.
4. Apply the result once at the exact approved task sink, after vanilla calculation, and fail closed to the original `C` whenever any eligibility or input check fails.
5. Preserve the category allowlist above and suppress support, hype, bug, Animation, Gameplay, polishing, and unrelated task calls.
6. Apply the recommended BepInEx cap setting and runtime validation. If the `quality.score` proxy is unavailable or invalid, leave AI productivity unavailable for that contribution.

This makes the numerical transformation deterministic, bounded, and repeatable. It does **not** establish that the resulting bonus is balanced or that `quality.score` predicts gameplay performance.

## 8. Player decisions and remaining approval/investigation

### Resolved by the player

- `quality.score` is accepted as a **provisional** model-strength proxy; it is not a measured model-performance percentage.
- Candidate A is selected: `bonusRate = min(Bmax, Bmax * Q * H)` and `adjusted = C * (1 + bonusRate)`.
- `H = skill / 100` is the employee normalization.
- `Bmax` is configurable with a default of `0.20` (20%).
- Initial pairs are Graphics → Graphics, Audio → Audio, and Programming → Technical.
- Polishing, support, Animation, Gameplay/Game Intelligence, bug fixing, hype, and unrelated work are excluded.

### Still requiring approval or later investigation

- The proposed configuration upper bound `0.50` is an explicit recommendation, not a player-approved value or source-derived balance limit.
- The `quality.score` normalization and 20% default require later gameplay calibration; static source inspection cannot establish a model-output relationship.
- Office ownership, room lifecycle/ID reuse, and runtime Harmony compatibility remain implementation prerequisites from the verified API investigation.
- The calculation-contract ID and exact persistence migration are recommendations below; they must be implemented and migration-tested before office assignments are persisted.

## 9. Configuration and contract versioning recommendations

### Existing configuration mechanism

**[Verified from mod source]** `Plugin.Awake()` registers settings with `Config.Bind`, `ConfigEntry<T>`, `ConfigDescription`, and `AcceptableValueRange<T>`. `ResearcherProductivityMultiplier` exposes a static property that reads the current `ConfigEntry<float>.Value` each time. By contrast, `AIModelBaseComputeCapacitySetting.Value` is converted and supplied to `AIModelManager` during startup construction, so it is read as an initialization value.

**[Recommendation]** Use the existing BepInEx mechanism; do not introduce a separate configuration system. Expose a static/runtime accessor that validates and reads `MaximumBonus` at each contribution sink. Keep the approved setting out of AIModels save data because it is a player-wide config preference, not an office/model property.

The existing ranges (`1.01`–`3.0` for the Research multiplier and `0.1`–`1000` for base compute capacity) demonstrate range validation patterns, but neither establishes a productivity bonus range. The proposed `[0,0.5]` is justified as a disable-to-`1.5x` safety envelope, not as measured balance.

### Contract identity and save compatibility

**[Verified from mod source]** AIModels parent persistence currently writes `StateVersion=8`; the nested AI Studio payload writes `StateVersion=2` and accepts nested versions `1` and `2`. The parent payload deep-clones the nested AI Studio JSON; current AI Studio persistence contains project bindings and project model assignments, not office assignments.

**[Recommendation]** Identify the formula as `ai-productivity-calculation.v1`. That immutable contract ID must define the formula, score metric/schema, threshold `50`, employee skill ceiling `100`, and rounding rule. Persist the contract ID with each future office assignment; do not reinterpret a stored ID when changing the formula. Missing or unknown IDs fail closed. The configurable `Bmax` remains live/global and is intentionally not snapshotted per office; a player's explicit config edit changes the cap for all current assignments.

When office assignments are eventually implemented, add them and their contract IDs in a new nested AI Studio schema version (recommended v3), preserving existing v1/v2 project data and restoring those older payloads with an empty office-assignment collection. The AIModels parent version can remain v8 if only the nested payload format changes and the parent shape stays unchanged; any new top-level AIModels fields require a parent schema bump. Do not implement this persistence change in the current task.

## Evidence reviewed

- **[Verified from the official assembly]** Official assembly metadata and IL for `characterScript` skill fields, `Learn()`, `GetSkillCap()`, employee initialization/copy/load paths, and previously traced work/task contribution sinks.
- **[Verified from mod source]** [AIModelCatalog.cs](../Systems/AIModels/AIModelCatalog.cs), [AIModelEvaluationService.cs](../Systems/AIModels/AIModelEvaluationService.cs), [AIModelEvaluationCriterionDefinition.cs](../Systems/AIModels/AIModelEvaluationCriterionDefinition.cs), [AIModelContributionSkillMetricProvider.cs](../Systems/AIModels/AIModelContributionSkillMetricProvider.cs), [AIModelTrainingContributionProcessor.cs](../Systems/AIModels/AIModelTrainingContributionProcessor.cs), [ModelEvaluationResult.cs](../Systems/AIModels/ModelEvaluationResult.cs), and [AIModelVersion.cs](../Systems/AIModels/AIModelVersion.cs).
- **[Verified from mod source]** [Plugin.cs](../Plugin.cs) and [AIResearchWorkService.cs](../Systems/AIResearch/Work/AIResearchWorkService.cs) for the existing Research productivity multiplier.
- **[Verified from mod source]** [AIModelManagerPersistence.cs](../Systems/AIModels/AIModelManagerPersistence.cs) and [AIStudioAssignmentManager.cs](../Systems/AIModels/AIStudioAssignmentManager.cs) for parent/nested persistence versions and current payload boundaries.
- **[Verified from prior audit]** [Phase 7D Graphics Strength & Effect Calibration Audit](./PHASE/PHASE-7D-Graphics-Strength-Audit.md), reconciled with the current source and the authoritative assembly above.
