# Phase 7D-H2 — Technology Requirement Evaluation

**Status:** Complete. Static/domain implementation only; no runtime or gameplay verification.

## 1. Files inspected

- `Systems/AIModels/AIModelTechnologyDefinition.cs`
- `Systems/AIModels/AIModelTechnologyDependency.cs`
- `Systems/AIModels/AIModelTechnologyProgressionType.cs`
- `Systems/AIModels/AIModelTechnologyCatalog.cs`
- `Systems/AIModels/AIModelCatalog.cs`
- `Systems/AIModels/IAIModelSpecialization.cs`
- `Systems/AIModels/AIModelPrerequisiteChecker.cs`
- `Systems/AIResearch/AIResearchPrerequisiteAdapter.cs`
- AI Research node/catalog and prerequisite-status contracts
- `Tests/AIModelTechnologyCatalogTests.cs`
- TestRunner registrations and selector conventions
- `PHASE-7D-Graphics-Strength-Audit.md` (including H1 status)
- `PHASE-7D-G-Technology-Capabilities-Architecture.md`

## 2. Files created and modified

**Created**

- `Systems/AIModels/AIModelTechnologyRequirement.cs`
- `Systems/AIModels/AIModelTechnologyState.cs`
- `Systems/AIModels/AIModelTechnologyEvaluationContext.cs`
- `Systems/AIModels/AIModelTechnologyRequirementResult.cs`
- `Systems/AIModels/AIModelTechnologyEvaluationResult.cs`
- `Systems/AIModels/AIModelTechnologyRequirementEvaluator.cs`
- `Tests/AIModelTechnologyRequirementTests.cs`
- `PHASE-7D-H2-Technology-Requirement-Evaluation.md`

**Modified**

- `Systems/AIModels/AIModelTechnologyCatalog.cs` — known research-prerequisite and specialization lookups.
- `Tests/TestRunner.cs` — H2 focused selector and suite registration.

No H1 definition/catalog behavior was otherwise changed.

## 3. Evaluation architecture

`AIModelTechnologyRequirement` is an immutable, identified requirement containing a kind, stable reference ID, and minimum development level. H2 supports:

- `ResearchNodeCompleted`
- `TechnologyAcquired`
- `TechnologyDevelopmentLevel`

Research and acquisition requirements use canonical minimum level 1. The evaluator handles unrecognized enum values with `UnsupportedRequirementKind`; it does not execute caller-supplied callbacks or code.

`AIModelTechnologyEvaluationContext` snapshots the supplied research and technology maps into read-only dictionaries. It also carries campaign, owner-company, target-model, and target-specialization identifiers. These are evaluation inputs only; they do not prove ownership and are not resolved from mutable global state.

The evaluator uses the H1 catalog definitions and validates target specialization, registered technology/research references, applicability, and supplied state. Results identify the requirement and reference, expose a typed status and explanation, and aggregate in deterministic traversal order. Evaluation has no state mutation.

## 4. Failure and unavailable-state behavior

The typed statuses distinguish satisfied/not satisfied, unavailable research, missing technology state, unknown references, incompatible specialization, invalid requirement, invalid context, and unsupported requirement kind.

- A missing research map, missing required research entry, or explicitly unavailable research state returns `ResearchStateUnavailable`.
- A supplied map with an unacquired or absent technology returns `NotSatisfied`; a wholly unavailable technology map returns `TechnologyStateMissing`.
- Unknown references are rejected even if the caller supplies a matching key/state.
- Invalid identity, duplicate state keys, malformed research status, or definition-inconsistent technology state fails closed.
- A progressive-level request for a binary definition, or a request above the definition's maximum, returns `InvalidRequirement`.
- Unsupported requirement kinds return `UnsupportedRequirementKind`.

## 5. Dependency evaluation

H1 remains responsible for dependency-reference, compatibility, level-bound, and cycle validation. H2 traverses dependencies deterministically by stable technology ID. A dependency must have acquired state meeting its configured level before its own research and dependency requirements are recursively evaluated; merely having its definition in the catalog is insufficient. Shared dependencies are evaluated once per traversal. Missing or invalid state is surfaced rather than treated as acquired.

## 6. Verification

All commands below completed successfully:

| Verification | Result |
|---|---:|
| H2 requirement tests | 22 passed, 0 failed |
| H1 catalog tests | 34 passed, 0 failed |
| AI Research regression | 140 passed, 0 failed |
| AI Model management/persistence regression | 40 passed, 0 failed |
| Training contribution regression | 33 passed, 0 failed |
| Training progression/evaluation regression | 38 passed, 0 failed |
| AI Studio assignment regression | 26 passed, 0 failed |
| AI Studio persistence regression | 24 passed, 0 failed |
| Full TestRunner | 1,534 passed, 0 failed |
| `Mgt2Mod.csproj` Release build | 0 warnings, 0 errors |
| `Tests\TestRunner.csproj` Release build | 0 warnings, 0 errors |

The full TestRunner and both Release builds were rerun after the final H2 test update.

## 7. Deferred work and compatibility risks

This layer only evaluates explicitly supplied state. Authoritative campaign/company/model ownership validation, state acquisition or mutation, training/progression integration, persistence, release snapshots, model strength, and gameplay effects remain deferred to later tasks. Callers must not use the context identity fields as ownership evidence.

The H1 catalog and existing AI Research contracts remain the source of valid definition and prerequisite references. No SaveKey, persistence schema, model manager, lifecycle, AI Studio, or gameplay integration was introduced or changed.

## 8. Scope confirmation

No technology acquisition/development, training integration, progression policy, model-manager integration, improvement inheritance, version snapshot, persistence/schema migration, strength calculation, Graphics AI effect, Harmony patch, or UI was implemented. H2 is limited to deterministic, typed, side-effect-free requirement evaluation.
