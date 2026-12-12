# Phase 6 — Production AI Technology Catalog Design

## Status and recommendation

**Design proposal only — not approved for production registration.**

The codebase has five stable AI model specialization IDs, nine stable AI Research node IDs, and a validated technology-definition/catalog contract. It does not contain production technology definitions, a production progression-policy registry, calibrated technology effects, or released-version technology snapshots. The catalog tree below is a concrete starting proposal, not a set of definitions that should be copied directly into runtime composition.

The smallest safe next task is a product/design decision review to approve:

1. Which proposed specializations and concepts belong in the initial release.
2. The binary/progressive classification and maximum levels.
3. Measurable model and AI Studio effects, including whether they gate availability or alter output.
4. Evidence requirements and policy semantics for acquisition/advancement.
5. Whether Animation and Game Intelligence should gain AI Studio workflows, since the current workflow catalog does not support them.

Until those decisions and the H6-C2-A7 durable accounting/catalog prerequisites are resolved, the production catalog must remain unregistered. No code, tests, schemas, persistence formats, or runtime composition were changed. No game launch, tests, or builds were performed.

## 1. Existing specialization inventory

The stable IDs below are defined by `AIModelType`. These are existing identifiers, not proposals.

| Stable specialization ID | Current display key | Existing focus signal | Existing application ID | Initial AI Studio workflow |
|---|---|---|---|---|
| `ai-model.graphics` | `ai_model.type.graphics` | Employee skill `s_grafik` | `ai-application.graphics` | `Graphics` |
| `ai-model.programming` | `ai_model.type.programming` | Employee skill `s_programmierung` | `ai-application.programming` | `Technical` |
| `ai-model.audio` | `ai_model.type.audio` | Employee skill `s_sound` | `ai-application.audio` | `Audio` |
| `ai-model.animation` | `ai_model.type.animation` | Employee skill `s_gamedesign` (documented source proxy; no dedicated animation skill confirmed) | `ai-application.animation` | None in the initial workflow catalog |
| `ai-model.game-intelligence` | `ai_model.type.game_intelligence` | Employee skill `s_gametests` | `ai-application.game-intelligence` | None in the initial workflow catalog |

The initial specialization definitions all use the existing `ai.foundation.computation` prerequisite and provisional training/compute/evaluation settings. The source explicitly describes the animation skill choice and baseline resource values as provisional. Those values must not be interpreted as technology balance.

`AIStudioWorkflowSupportCatalog.CreateInitial` maps only graphics → Graphics, programming → Technical, and audio → Audio. The four `AIStudioWorkCategory` values are `Gameplay`, `Graphics`, `Audio`, and `Technical`; the existence of `Gameplay` does not mean Animation or Game Intelligence is currently eligible for it. No workflow expansion is proposed by this report.

## 2. Existing AI Research prerequisite inventory

The following IDs are registered by `AIResearchCatalog.CreateDefault`. Their categories and current prerequisite graph are existing data. The research nodes remain organization/company research; they are not model-owned acquired technology and should not be copied into model capability state.

| Stable research ID | Category | Existing prerequisite IDs | Existing unlock-effect ID |
|---|---|---|---|
| `ai.foundation.computation` | Foundations | None | `effect.ai.computation` |
| `ai.foundation.data-analysis` | Foundations | None | `effect.ai.data-analysis` |
| `ai.learning.statistical-models` | MachineLearning | `ai.foundation.computation`, `ai.foundation.data-analysis` | `effect.ai.statistical-learning` |
| `ai.learning.neural-networks` | MachineLearning | `ai.learning.statistical-models` | `effect.ai.neural-networks` |
| `ai.language.text-processing` | Language | `ai.foundation.data-analysis` | `effect.ai.text-processing` |
| `ai.vision.pattern-recognition` | Vision | `ai.learning.statistical-models` | `effect.ai.pattern-recognition` |
| `ai.learning.deep-learning` | MachineLearning | `ai.learning.neural-networks`, `ai.vision.pattern-recognition` | `effect.ai.deep-learning` |
| `ai.decision.reinforcement-learning` | DecisionSystems | `ai.learning.neural-networks` | `effect.ai.reinforcement-learning` |
| `ai.language.conversational-systems` | Language | `ai.language.text-processing`, `ai.learning.deep-learning` | `effect.ai.conversational-systems` |

Technology may require completion of an existing node as an acquisition gate, but must add a model-specific capability not already provided by that research effect. No proposal here duplicates generic computation, statistical learning, neural networks, text processing, vision, deep learning, reinforcement learning, or conversational systems as another organization-level unlock.

## 3. Existing technology contracts and design implications

The current contracts support:

- Stable globally unique technology IDs, display/description localization keys, and capability IDs.
- Explicit applicable specialization IDs.
- `Binary` versus `Progressive` progression types and mode-specific maximum-level validation.
- Typed research-node requirements and typed technology dependencies with a minimum required development level.
- Dependency existence, applicability, level compatibility, self-reference, and cycle validation.
- Model/project technology state, objectives, evidence allocations, and progression records.
- Versioned progression policy identity (`Id`, positive `Version`) and policy outcomes for eligible, insufficient-evidence, or invalid results.

Important gaps:

- There are no production technology definitions or production technology catalog registrations.
- The technology catalog remains mutable and has no freeze, catalog version, or deterministic fingerprint contract.
- `AIModelTechnologyDefinition` has no per-technology work threshold or effect magnitude field. These cannot be smuggled in through `MaximumDevelopmentLevel`.
- The progression policy interface receives the objective, definition, current state, and evidence allocations, but no generic definition-level evidence threshold. Numerical evidence requirements therefore need an explicit policy/configuration design.
- `CapabilityId` is a validated identifier, not an implemented effect or calculation.
- The current `AIModelVersion` has no immutable technology/capability snapshot. Future strength or gameplay consumers must not read mutable latest-project state or infer strength from the version number.
- Current `AIStudioWorkflowSupportCatalog` maps specialization to work category; it does not inspect technology state. Any technology-based workflow gating/effect needs a separate explicit, version-aware integration contract.

The existing Phase 7 capability architecture recommends a single technology catalog filtered by specialization, per-project candidate state, and immutable released-version snapshots. The proposal follows those constraints but does not implement them.

## 4. Proposed initial technology tree

Every technology ID below is a **new proposal**, not an existing or registered ID. Definitions should use `ApplicableSpecializationIds` containing only the listed specialization. `CapabilityId` proposals are stable keys for future capability/effect contracts; they do not activate effects. All progressive maxima of 3 are provisional structural suggestions, not calibrated value tiers. They require approval before use.

The proposal intentionally keeps trees small: one model-specific progressive capability line and one binary capability per specialization. Edges use only existing typed requirement/dependency concepts.

### Graphics AI — `ai-model.graphics`

| Proposed technology ID | Type / max | Existing research requirement | Technology dependency | Intended effect (not active) | Proposed policy |
|---|---|---|---|---|---|
| `ai-technology.graphics.texture-synthesis` | Progressive / 3 | `ai.vision.pattern-recognition` | None | Model-specific ability to synthesize texture variants for Graphics work. Levels would represent quality/complexity stages only after their semantics and effects are calibrated; no numeric bonus is proposed. Capability key: `ai-capability.graphics.texture-synthesis`. | `ai-technology-policy.progressive-evidence`, v1 |
| `ai-technology.graphics.material-consistency` | Binary / 1 | `ai.learning.deep-learning` | `ai-technology.graphics.texture-synthesis` ≥ 1 | Unlock a consistent-material capability for a released graphics model; do not directly add points or imply all graphics output improves. Capability key: `ai-capability.graphics.material-consistency`. | `ai-technology-policy.binary-evidence`, v1 |

Possible AI Studio target is the already-supported `Graphics` workflow. Whether the binary capability gates assignment, changes output, or is only descriptive requires a product decision.

### Programming AI — `ai-model.programming`

| Proposed technology ID | Type / max | Existing research requirement | Technology dependency | Intended effect (not active) | Proposed policy |
|---|---|---|---|---|---|
| `ai-technology.programming.code-synthesis` | Progressive / 3 | `ai.language.text-processing` | None | Model-specific code synthesis capability for Technical work. Level effects must be defined against actual game-facing outputs; no speed or quality multiplier is proposed. Capability key: `ai-capability.programming.code-synthesis`. | `ai-technology-policy.progressive-evidence`, v1 |
| `ai-technology.programming.static-analysis` | Binary / 1 | `ai.learning.neural-networks` | `ai-technology.programming.code-synthesis` ≥ 1 | Unlock model-specific static-analysis suggestions. This must not duplicate existing AI Research completion or imply a particular bug-detection accuracy. Capability key: `ai-capability.programming.static-analysis`. | `ai-technology-policy.binary-evidence`, v1 |

Possible AI Studio target is the already-supported `Technical` workflow. Whether static analysis affects project selection, work, or output is unresolved.

### Audio AI — `ai-model.audio`

| Proposed technology ID | Type / max | Existing research requirement | Technology dependency | Intended effect (not active) | Proposed policy |
|---|---|---|---|---|---|
| `ai-technology.audio.sound-synthesis` | Progressive / 3 | `ai.learning.neural-networks` | None | Model-specific sound generation capability for Audio work. Levels are not a direct sound-quality score without an evaluation/normalization decision. Capability key: `ai-capability.audio.sound-synthesis`. | `ai-technology-policy.progressive-evidence`, v1 |
| `ai-technology.audio.mix-analysis` | Binary / 1 | `ai.foundation.data-analysis` | `ai-technology.audio.sound-synthesis` ≥ 1 | Unlock a model-specific audio-mix analysis capability. It does not claim to replace existing research or alter work amounts. Capability key: `ai-capability.audio.mix-analysis`. | `ai-technology-policy.binary-evidence`, v1 |

Possible AI Studio target is the already-supported `Audio` workflow. Effects and any game-facing outcome need design validation.

### Animation AI — `ai-model.animation`

| Proposed technology ID | Type / max | Existing research requirement | Technology dependency | Intended effect (not active) | Proposed policy |
|---|---|---|---|---|---|
| `ai-technology.animation.motion-synthesis` | Progressive / 3 | `ai.vision.pattern-recognition` | None | Model-specific motion/animation synthesis capability. The existing game-design skill proxy is not evidence for animation quality or an effect magnitude. Capability key: `ai-capability.animation.motion-synthesis`. | `ai-technology-policy.progressive-evidence`, v1 |
| `ai-technology.animation.motion-validation` | Binary / 1 | `ai.learning.deep-learning` | `ai-technology.animation.motion-synthesis` ≥ 1 | Unlock a model-specific motion-validation capability; no collision, quality, or production-time benefit is assumed. Capability key: `ai-capability.animation.motion-validation`. | `ai-technology-policy.binary-evidence`, v1 |

No current AI Studio workflow supports this specialization. Do not expose it through `Gameplay` or another category until a separate workflow-support and eligibility decision is approved.

### Game Intelligence AI — `ai-model.game-intelligence`

| Proposed technology ID | Type / max | Existing research requirement | Technology dependency | Intended effect (not active) | Proposed policy |
|---|---|---|---|---|---|
| `ai-technology.game-intelligence.behavior-modeling` | Progressive / 3 | `ai.decision.reinforcement-learning` | None | Model-specific behavior-pattern modeling capability for a future game-intelligence consumer. A level does not mean a given player-success or game-quality percentage. Capability key: `ai-capability.game-intelligence.behavior-modeling`. | `ai-technology-policy.progressive-evidence`, v1 |
| `ai-technology.game-intelligence.adaptive-testing` | Binary / 1 | `ai.learning.deep-learning` | `ai-technology.game-intelligence.behavior-modeling` ≥ 1 | Unlock an adaptive test-case recommendation capability; no test coverage or defect-reduction rate is asserted. Capability key: `ai-capability.game-intelligence.adaptive-testing`. | `ai-technology-policy.binary-evidence`, v1 |

No current AI Studio workflow supports this specialization. A possible Gameplay workflow is only a future candidate, not an implied mapping.

### Dependency graph

For each specialization, the proposed binary node depends on the corresponding progressive root at level 1. This keeps the example graph acyclic and specialization-local. Research requirements use the existing `AIModelTechnologyDefinition.RequiredResearchNodeIds`; technology edges use `AIModelTechnologyDependency` with a minimum development level. Registration must still validate every dependency and specialization against the exact runtime catalogs.

## 5. Progression policy identities and behavior

The two policy identities in the tables are proposals:

- **`ai-technology-policy.binary-evidence`, version 1:** evaluates a binary acquisition objective. It returns `InsufficientEvidence` without consuming/discarding evidence unless a successful progression operation commits the required evidence; it returns `Eligible` with acquired state only after the approved acquisition threshold and all requirements are met.
- **`ai-technology-policy.progressive-evidence`, version 1:** evaluates one explicit progressive transition at a time, never beyond the definition's maximum. It returns `InsufficientEvidence` while required evidence is not yet met; accumulated eligible evidence remains available for a later operation. It must not infer a level from training weeks, raw employee skill, version number, or contribution count.

These policies are identity/behavior proposals only. The existing policy API does not provide a threshold in the definition. Before implementation, the design must decide where versioned evidence thresholds live and how they are represented in objectives or policy configuration. A successful transition must use the durable allocation/commit boundary described in H6-C2-A7; policy evaluation alone is not consumption or commitment.

The current technology system's evidence inputs and allocation model must also be reconciled with H6-C2-A7 task-bound accounting. In particular, existing `AIModelTechnologyEvidence` is based on Phase 6-consumed training contributions; it is not a production path for new technology-task work. This catalog proposal does not choose between or silently conflate those evidence sources.

## 6. AI Studio and model capability/strength implications

The existing mapping establishes only:

| Specialization | Existing AI Studio category |
|---|---|
| Graphics | `AIStudioWorkCategory.Graphics` |
| Programming | `AIStudioWorkCategory.Technical` |
| Audio | `AIStudioWorkCategory.Audio` |
| Animation | No initial mapping |
| Game Intelligence | No initial mapping |

Technology definitions may declare a capability key that a future model-version snapshot can preserve. They must not mutate AI Studio assignment state or change the workflow catalog in this design task.

When implemented, model technology should be staged on the training project and copied into the exact newly released `AIModelVersion` as an immutable snapshot. The snapshot should include stable technology IDs and validated levels plus a catalog/snapshot schema identity. Earlier versions and AI Studio assignments pinned to their exact `VersionId` must remain unchanged when later versions gain capabilities. No automatic migration to latest model version is allowed.

Model strength remains a separate future calculation based on the released version's immutable capability snapshot and its evaluation results. Do not equate higher version number, technology count, progressive level sum, raw work, or research completion with strength. No formula, normalization, weighting, or gameplay multiplier is included here.

## 7. Numerical and product decisions that cannot be inferred

The following are deliberately not assigned values:

1. Required evidence amount for binary acquisition and each progressive level.
2. Whether evidence is task-bound technology work, Phase 6-consumed work repurposed as evidence, or a separately approved source. Avoid double spending and respect the established conservation contract.
3. Whether a project can accumulate evidence across weeks, objectives, or source-version changes, and when insufficient evidence remains eligible.
4. Whether level 1 is acquisition plus initial development or a separate acquisition step for progressive technologies.
5. What each of the three progressive stages means in user-facing or gameplay terms.
6. Whether capabilities unlock a model use, alter model output, modify a game-side result, or only support future evaluation. No numerical bonus or threshold is evidenced in source.
7. Whether any effect is limited to AI Studio work, whether it applies to project results, and how the effect is observed/calibrated.
8. Whether Animation or Game Intelligence should receive AI Studio workflows, and if so which category and eligibility rules.
9. How to extend strength/evaluation scoring without treating the existing provisional and unbounded `quality.score` as a normalized strength measure.
10. Authoritative production technology definitions and a compatible production progression-policy registry.
11. Catalog version/fingerprint, immutability/freeze behavior, and compatibility rules for restoring nonempty technology state.

Until these decisions are approved, the proposed maxima, edges, effects, and policies are not safe to register as production facts.

## 8. Future expansion candidates

Keep these out of the initial tree until a concrete game-facing need and measurable effect are approved:

- Conversational dialogue generation and narrative adaptation, despite the existing `ai.language.conversational-systems` research node.
- Cross-specialization shared technologies or capabilities.
- Physical compute infrastructure, hardware acceleration, memory/storage, facilities, or new furniture.
- New employee professions or room types.
- Animation/game-intelligence AI Studio workflow mappings.
- Model-to-model transfer, fine-tuning markets, capability licensing, or company-wide shared technology state.
- Direct strength bonuses, percentage multipliers, or game-wide AI performance ratings.
- Technologies that merely rename existing AI Research unlocks.

The existing conversational-systems research node is a valid research prerequisite identifier, but it does not automatically justify an additional model capability in the initial release.

## 9. Smallest safe implementation task

The next task should be a design approval and catalog-source prerequisite, not code registration:

1. Approve/revise the proposed tree and specialize each technology's intended actual effect.
2. Decide the numeric evidence/balance model and define versioned policy configuration.
3. Establish authoritative production definitions and policies plus a stable catalog compatibility version/fingerprint and freeze point before AIModels restore.
4. Resolve schema v8 work-accounting DTOs and migration requirements from H6-C2-A7 before any catalog can produce durable task-bound technology state.
5. Only then implement catalog composition and catalog-validation tests, without enabling weekly technology intake/progression.

**Readiness:** requires user/product decisions before production definitions or progression policies can be implemented. The current report provides an initial tree for review; it is not a ready-to-register catalog.

## Source references

- [`AIModelType`](../../Systems/AIModels/AIModelType.cs) — existing specialization IDs.
- [`AIModelCatalog`](../../Systems/AIModels/AIModelCatalog.cs) — initial specialization definitions, shared `ai.foundation.computation` prerequisite, skill/application mappings, and provisional baseline values.
- [`AIResearchCatalog`](../../Systems/AIResearch/AIResearchCatalog.cs) — existing research IDs, prerequisite DAG, categories, and unlock-effect IDs.
- [`AIModelTechnologyDefinition`](../../Systems/AIModels/AIModelTechnologyDefinition.cs), [`AIModelTechnologyCatalog`](../../Systems/AIModels/AIModelTechnologyCatalog.cs), [`AIModelTechnologyRequirementEvaluator`](../../Systems/AIModels/AIModelTechnologyRequirementEvaluator.cs), [`AIModelTechnologyState`](../../Systems/AIModels/AIModelTechnologyState.cs), and [`AIModelTechnologyProgressionPolicy`](../../Systems/AIModels/AIModelTechnologyProgressionPolicy.cs) — current typed technology contracts.
- [`AIStudioWorkflowSupportCatalog`](../../Systems/AIModels/AIStudioWorkCategory.cs) — initial specialization/category mapping.
- [`AIModelVersion`](../../Systems/AIModels/AIModelVersion.cs) — current released-version contract; no technology snapshot field exists.
- [Phase 7D-G capability architecture](../../PHASE-7D-G-Technology-Capabilities-Architecture.md), [graphics strength audit](../../PHASE-7D-Graphics-Strength-Audit.md), and [H6-C2-A7 readiness report](./H6-C2-A7-Work-Accounting-Contract-and-Catalog-Readiness.md).

## Scope confirmation

This report is codebase analysis and design only. It does not modify production code, tests, schemas, persistence formats, runtime composition, AI Studio mappings, weekly processing, technology intake, model release behavior, or gameplay effects.
