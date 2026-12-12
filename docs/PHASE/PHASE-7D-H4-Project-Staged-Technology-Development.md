# Phase 7D-H4 — Project-Staged Technology Development

**Status:** Complete. Domain implementation only; no gameplay or runtime verification.

## 1. Files inspected

- H1/H2/H3 technology definitions, catalog, requirement, evaluator, state, state-set, and transition contracts under `Systems/AIModels`.
- `Systems/AIModels/AIModelTrainingProject.cs`
- `Systems/AIModels/AIModelTrainingContribution.cs`
- `Systems/AIModels/AIModelTrainingProgressionProcessor.cs`
- `Systems/AIModels/AIModelManager.cs` — accepted contribution registry, contribution consumption ledger, and weekly staged commit.
- `Systems/AIModels/AIModelConsumedContribution` in `IAIModelEvaluationMetricProvider.cs`
- `Systems/AIModels/AIModelGameDate.cs`
- Existing immutable project transition/evaluation/version contracts.
- `Tests/AIModelTechnologyCatalogTests.cs`
- `Tests/AIModelTechnologyRequirementTests.cs`
- `Tests/AIModelTechnologyStateTests.cs`
- `Tests/TestRunner.cs`
- H1 status in `PHASE-7D-Graphics-Strength-Audit.md`; the repository has no separate H1 implementation report.
- `PHASE-7D-H2-Technology-Requirement-Evaluation.md`
- `PHASE-7D-H3-Technology-State-Validation.md`
- `PHASE-7D-G-Technology-Capabilities-Architecture.md`

## 2. Files created and modified

**Created**

- `Systems/AIModels/AIModelTechnologyDevelopmentObjective.cs`
- `Systems/AIModels/AIModelTechnologyEvidence.cs`
- `Systems/AIModels/AIModelTechnologyEvidenceAllocation.cs`
- `Systems/AIModels/AIModelTechnologyProgressionPolicy.cs`
- `Systems/AIModels/AIModelTechnologyProgressionRecord.cs`
- `Systems/AIModels/AIModelProjectTechnologyStatus.cs`
- `Systems/AIModels/AIModelProjectTechnologyResult.cs`
- `Systems/AIModels/AIModelProjectTechnologyState.cs`
- `Tests/AIModelProjectTechnologyTests.cs`
- `PHASE-7D-H4-Project-Staged-Technology-Development.md`

**Modified**

- `Systems/AIModels/AIModelTechnologyRequirementEvaluator.cs` — internal catalog-identity check for objective validation.
- `Tests/TestRunner.cs` — H4 focused selector and full-suite registration.

No changes were made to `AIModelManager`, `AIModelTrainingProgressionProcessor`, contribution consumption, H1 definitions/catalog, persistence, or released-version contracts.

## 3. Objective and staged-state contracts

`AIModelTechnologyDevelopmentObjective` is immutable and captures objective/project/model/campaign/company/specialization identity, exact source-version number and derived `VersionId` when applicable, target technology, operation kind, expected starting state, target level, required policy ID/version, and active/completed status.

Objective creation validates:

- Project/model identity, specialization registration, and source-version lineage.
- Complete baseline availability and the candidate's actual current state.
- Technology registration and specialization applicability.
- Binary acquisition or progressive acquisition/one-level advancement rules, including duplicate acquisition, non-trainable advancement, and maximum-level rejection.
- H2 technology requirements using the same technology catalog as the staged candidate.

`AIModelProjectTechnologyState` is a separate immutable aggregate, scoped to one project/model. It starts from an explicit state set and retains the exact improvement source version. Complete empty, incomplete, unavailable, and malformed baselines are not conflated. Operations are blocked unless candidate state is complete. Each successful operation returns a new candidate set; no model, project, baseline, or released version object is mutated. Improvement state is explicitly supplied; no version-state inheritance is performed.

## 4. Evidence allocation design

`AIModelTechnologyEvidence` wraps an immutable accepted contribution plus an explicit positive consumed-work amount, bounded by the contribution value. Its consumed-evidence factory is internal to the mod assembly. Allocation validates exact project, model, campaign, company, specialization, and source-version match.

Allocations identify allocation/objective/contribution IDs and exact amount. Partial allocations are supported. The project ledger fixes each contribution object identity and tracks the supplied consumed-work ceiling; the sum allocated across all objectives cannot exceed that ceiling. Duplicate allocation IDs, mismatched records, and over-allocation fail without replacing the original aggregate. Contribution snapshots remain immutable.

**Integration boundary:** this task deliberately does not read `AIModelManager` or change its consumption behavior. A future approved caller must source the explicit consumed amount from the existing manager consumption ledger (for example `GetConsumedContributionWork`) and pass an accepted contribution object from the manager registry. This pure domain layer does not treat caller-supplied identity fields as proof of ownership or reach global state implicitly.

## 5. Progression policy contract

`IAIModelTechnologyProgressionPolicy` has a stable ID and positive version. The registry resolves exact ID/version pairs; an absent policy or unsupported version blocks completion. There are no production policies or balance values.

Policies receive the immutable objective, registered definition, current state, and validated allocations, then return an explicit eligible/insufficient/invalid result with a proposed technology state. The transaction verifies the proposal against the H3 transition operation and objective target. Missing policies cannot complete objectives. Tests use a threshold policy only as a test double; it is not registered as production content.

## 6. Atomicity and idempotency

Objective creation, allocation, and completion return immutable candidate results. All relevant state, policy, evidence, and identity checks occur before a replacement aggregate is created. Failure results reference the exact original aggregate, leaving its objectives, candidate set, allocations, evidence ledger, and records unchanged.

Completion rejects duplicate operation IDs, already-completed objectives, stale expected states, insufficient evidence, invalid policy proposals, and illegal transitions. Successful records capture in-game `AIModelGameDate`, operation/objective/project/model/owner/specialization/technology/source-version identity, previous/resulting state, policy ID/version, and deterministically ordered allocation/contribution IDs. No wall-clock time is used.

## 7. Identity validation boundaries

Existing project/model/contribution identity fields are compared exactly as domain consistency checks. Campaign/company/model IDs supplied to these pure APIs are not proof of player ownership. Authoritative ownership remains for future manager integration; no second ownership system was added.

## 8. Verification

All commands passed:

| Verification | Result |
|---|---:|
| H4 project-staged technology tests | 31 passed, 0 failed |
| H1 catalog tests | 34 passed, 0 failed |
| H2 requirement tests | 22 passed, 0 failed |
| H3 technology state tests | 28 passed, 0 failed |
| AI Research regression | 140 passed, 0 failed |
| AI model management/persistence regression | 40 passed, 0 failed |
| Training contribution regression | 33 passed, 0 failed |
| Training progression/evaluation regression | 38 passed, 0 failed |
| AI Studio assignment regression | 26 passed, 0 failed |
| AI Studio persistence regression | 24 passed, 0 failed |
| Full TestRunner | 1,593 passed, 0 failed |
| `Mgt2Mod.csproj` Release build | 0 warnings, 0 errors |
| `Tests\TestRunner.csproj` Release build | 0 warnings, 0 errors |

The full suite includes Phase 5/6 and AI Studio regressions; the corresponding focused selectors above were also run.

## 9. Deferred work and compatibility risks

The consumed amount passed into evidence creation must come from the authoritative Phase 6 manager ledger when a future integration calls these domain APIs. This release intentionally does not add that manager adapter. Policy eligibility is also intentionally unavailable until an approved policy is registered. Staged technology state is in-memory only in H4.

## 10. Scope confirmation

No automatic weekly technology progression, changes to `AIModelTrainingProgressionProcessor`, Phase 6 contribution-consumption changes, AIModelManager wiring, improvement-version inheritance, released-version technology snapshots, persistence/schema migration, CampaignIdentityManager changes, SaveKeys, model strength, Graphics AI bonus, gameplay effect, Harmony patch, UI, or production technology tree was implemented.
