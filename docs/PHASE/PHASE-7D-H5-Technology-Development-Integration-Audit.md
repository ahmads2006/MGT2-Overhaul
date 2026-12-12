# Phase 7D-H5 — Technology Development Integration Architecture Audit

**Task:** Read-only integration audit  
**Status:** Complete. No source, persistence schema, save files, or runtime state changed. The game was not launched.

## 1. Files and APIs inspected

### Technology domain (H1-H4)

- `Systems/AIModels/AIModelTechnologyDefinition.cs`
- `Systems/AIModels/AIModelTechnologyCatalog.cs`
- `Systems/AIModels/AIModelTechnologyRequirement.cs`
- `Systems/AIModels/AIModelTechnologyRequirementEvaluator.cs`
- `Systems/AIModels/AIModelTechnologyState.cs`
- `Systems/AIModels/AIModelTechnologyStateSet.cs`
- `Systems/AIModels/AIModelTechnologyStateTransitions.cs`
- `Systems/AIModels/AIModelTechnologyDevelopmentObjective.cs`
- `Systems/AIModels/AIModelTechnologyEvidence.cs`
- `Systems/AIModels/AIModelTechnologyEvidenceAllocation.cs`
- `Systems/AIModels/AIModelTechnologyProgressionPolicy.cs`
- `Systems/AIModels/AIModelTechnologyProgressionRecord.cs`
- `Systems/AIModels/AIModelProjectTechnologyState.cs`
- `Systems/AIModels/AIModelProjectTechnologyResult.cs`

### Existing training, identity, persistence, lifecycle

- `Systems/AIModels/AIModelTrainingContribution.cs`
- `Systems/AIModels/AIModelTrainingContributionProcessor.cs`
- `Systems/AIModels/AIModelTrainingProgressionProcessor.cs`
- `Systems/AIModels/AIModelTrainingProject.cs`
- `Systems/AIModels/AIModelManager.cs`
- `Systems/AIModels/AIModelTrainingWeekResult.cs`
- `Systems/AIModels/AIModelGameDate.cs`
- `Systems/AIModels/AIModelVersion.cs`
- `Systems/AIModels/CampaignIdentityManager.cs`
- `Systems/AIModels/AIModelManagerPersistence.cs`
- `Systems/AIModels/IAIModelEvaluationMetricProvider.cs` (`AIModelConsumedContribution`)
- `Plugin.cs`
- `Core/ModManager.cs`
- `Core/Lifecycle/GameLifecycleCoordinator.cs`
- `Patches/Lifecycle/TimeProgressionPatch.cs`
- `Patches/AIResearch/AIResearchWorkPatches.cs`
- Reports `PHASE-7D-H2-Technology-Requirement-Evaluation.md`, `PHASE-7D-H3-Technology-State-Validation.md`, `PHASE-7D-H4-Project-Staged-Technology-Development.md`, and `PHASE-7D-G-Technology-Capabilities-Architecture.md`. H1 status is recorded in `PHASE-7D-Graphics-Strength-Audit.md`; there is no separate H1 implementation report in the workspace.

## 2. Evidence semantics and unit compatibility

### Verified Phase 6 semantics

- `AIModelTrainingContributionProcessor.ProcessWorkContribution` snapshots the employee skills used by the registered specialization and computes:

  `ContributionValue = weightedSkillTotal / totalWeight`

  The value must be positive. The provider does not impose a universal maximum or convert it to a technology level.
- An accepted contribution is an immutable record with contribution ID, campaign/company, employee/department, project/model/source-version/specialization, in-game date, skill snapshot, contribution value, source event ID, and processor version. Acceptance means it was validated and appended to `AIModelManager`; it does **not** mean any of its work has been consumed.
- During `AIModelManager.ProcessTrainingWeek`, `ContributionValue` is consumed in fractional amounts as work against the project's remaining required work. The code explicitly states: “One contribution point is one work unit.” It stages the cumulative per-contribution amount in `_trainingContributionConsumption`.
- `GetConsumedContributionWork(Guid)` reads that authoritative in-memory cumulative ledger under the manager lock. It returns zero if no amount has been consumed. The ledger amount is bounded by the contribution's `ContributionValue` during weekly processing and persisted alongside contributions.
- H4 `AIModelTechnologyEvidence.ConsumedWorkAvailable` is intended to mean already-consumed contribution work. Its factory checks only `0 < supplied amount <= contribution.ContributionValue`. It does not query or prove the manager's actual consumed amount. H4 allocation then caps allocations against that evidence object's supplied amount.

**Unit conclusion:** The quantities are numerically and dimensionally compatible in the current code: `ContributionValue` is contribution points, and the weekly processor explicitly treats one point as one work unit; the consumption ledger stores consumed work in that same unit. H4's comparison to `ContributionValue` is not a unit mismatch. However, it is not a trustworthy availability check: an amount greater than the actual ledger consumption but less than or equal to `ContributionValue` passes H4's current constructor validation. Therefore H4's evidence bound is insufficient for safe integration even though the units agree.

No evidence supports interpreting a work unit as a technology level or policy threshold. A progression policy must define its evidence semantics explicitly and must not infer a conversion rate from these quantities.

## 3. Evidence allocation and double-spending

### Existing protection and gap

Phase 6 stores a cumulative consumed amount keyed by contribution ID, but it does not store H4 technology allocations. H4 stores allocations in an immutable `AIModelProjectTechnologyState` aggregate. It checks allocation totals against `AIModelTechnologyEvidence.ConsumedWorkAvailable`, which the aggregate receives as a supplied snapshot.

The current H4 ledger is not authoritative across competing candidate aggregates: two copies/forks of the same project state can allocate the same receipt independently. The allocation path does not query the live manager ledger, and the internal evidence factory does not establish that the contribution was accepted by the manager or that the supplied amount was consumed. The `_evidenceLimits` snapshot is retained in H4 state, but it does not provide authoritative manager validation or cross-aggregate reservation.

### Recommended design

1. Add an internal manager-owned evidence query/receipt creation boundary. Under the manager lock, it must resolve the contribution by ID from the accepted contribution registry, resolve its project/model, validate campaign/company/specialization/source-version linkage, and read the authoritative consumption ledger.
2. The receipt must contain the accepted contribution identity and a verified consumed-work snapshot (and preferably a manager generation/ledger revision). Do not construct it from caller-provided `ContributionValue` or identities.
3. Keep a separate technology-allocation ledger keyed at least by contribution ID, with each allocation tied to project, objective, and allocation ID. Availability is derived as `authoritativeConsumedWork - totalTechnologyAllocations`. Allocation commits must be serialized with the manager's canonical project technology state so forked states cannot double-allocate.
4. Reject stale receipts at commit if the consumption ledger or the existing allocation total has changed. Recompute the available amount from authoritative state while holding the transaction boundary.
5. Keep Phase 6 consumption unchanged. Before implementation, explicitly decide whether already-consumed work may remain counted toward normal project work while also serving as technology evidence. If it is allowed as provenance/evidence, the separate ledger still limits its use across technology objectives. If it is not allowed, technology allocation would need to reserve or reduce Phase 6 available consumption, which is an explicit Phase 6 behavior change and is outside this audit's approval.

An accepted contribution with zero consumption is not allocatable. Unconsumed work must remain unavailable unless a separate future contract explicitly approves making it available.

## 4. Weekly progression integration and transaction boundary

### Existing Phase 6 guarantees

`AIModelManager.ProcessTrainingWeek` holds its manager lock, validates the campaign/company/week identity, rejects an already-processed week and stale earlier weeks, calculates capacity, clones project/consumption/assignment state, processes training projects in stable `ProjectId` order, and stages consumption. It revalidates player/company context before assigning all staged structures and the week identity. Failures before that assignment return without committing, leaving the same week retryable. The weekly identity is persisted.

The lifecycle callback path is deterministic: `TimeProgressionPatch` dispatches after `mainScript.WochenUpdates`; `GameLifecycleCoordinator` deduplicates calendar callbacks; `ModManager` dispatches registered systems in ascending `Priority` with stable registration order for ties. In `Plugin.cs`, the contribution processor is priority 10 and the weekly progression processor is priority 11. Weekly contribution intake itself occurs through AI work hooks; the weekly processor's callback passes `(year, month, week)` to `AIModelManager`. The monthly callback follows the weekly callback.

### Recommended integration

Technology changes must be part of the same staged transaction and final commit as projects, contribution consumption, assignments, and `_lastProcessedTrainingWeek`.

- Do **not** add an independent priority-12 processor that updates technology after the current manager method returns. That would permit training to commit while technology fails, violating the requested all-or-nothing week boundary.
- Have the manager's existing weekly operation stage the technology objective/state/allocation/record structures alongside its existing dictionaries. For each eligible project, derive new evidence availability from the staged consumed amount, then run only deterministic policy evaluation and stage candidate results.
- Validate all existing identity and source-version rules before accepting technology candidates. Keep the stable project/objective/allocation ordering explicit.
- Revalidate campaign/company context immediately before the single publication point. Publish all staged structures and the weekly identity together; if any technology validation, policy result, arithmetic, or another project fails, discard all staged technology changes and all staged Phase 6 changes for that week.
- Preserve the current idempotency key `(CampaignId, OwnerCompanyId, AIModelGameDate)`. Duplicate callback returns `AlreadyProcessed`; a failed transaction must not publish the week marker, so retrying the same week remains possible.

An internal transaction participant/coordinator may separate technology-domain staging from the manager method, but it must be invoked before the manager's existing commit and be unable to publish independently. The simplest safe boundary is one manager lock and one joint commit, with pure H4 policies called during staging.

## 5. Objective lifecycle and invalidation

H4 currently has only `Active` and `Completed` objective statuses. It has no cancel/invalidate operation and no linkage to a live manager-owned project state. H4 creation rejects closed project states, but it permits some nonclosed states beyond `Training`; it captures identity and source version once. H4 completion validates candidate expected state and objective status, but cannot independently verify the live project/model or current source version.

Recommended lifecycle:

1. **Create:** only for a valid current training project/model pair and a complete, validated candidate baseline; capture project, model, campaign, company, specialization, source `VersionId`, target technology, expected state, and exact policy ID/version.
2. **Activate:** after creation-time H2 requirement checks; do not silently start a missing-policy objective. A missing policy or unsupported version leaves it blocked/uncompletable with an explicit status.
3. **Progress:** only within weekly staged transactions using authoritative consumed receipts. Revalidate exact project/model identity and source version before each allocation and candidate transition.
4. **Complete:** after policy returns an eligible proposal and the H3 transition validates it; atomically append the immutable progression record and replace the candidate state.
5. **Cancel/invalidate:** add explicit terminal statuses/reasons in the future integration. Cancellation, project closure, deleted/mismatched model, stale improvement source, incompatible catalog change, unavailable/malformed baseline, or policy removal/version incompatibility must not mutate released model state. Preserve prior records and allocations for audit; release unused reservations according to an explicit policy.

Improvement projects must remain pinned to their exact source `VersionId`. The existing manager already rejects weekly progression when an improvement project's source version no longer equals the model's current version. Technology staging should follow the same fail-closed behavior; it must never switch to a newer version implicitly. No H4/API path should infer or import the released version's technology state until the separate inheritance/version-snapshot work is approved.

Research/technology prerequisites should be checked when creating/activating an objective and again at the actual completion boundary against the project's current candidate state and current supplied research state. Deterministic results and unavailable-state distinctions from H2/H3 must remain intact.

## 6. Persistence architecture and migration

- `CampaignIdentityManager` is the sole `IModSaveData` owner of SaveKey `"AIModels"` and outer payload version 2. `Plugin.cs` attaches the single `AIModelManager`; `CampaignIdentityManager.SaveData` obtains its state. `AIModelManagerPersistence` serializes the manager's inner state, currently schema version 6. No second SaveKey owner should be introduced.
- Extend the existing manager inner payload and staged `AIModelManagerState`; persist project candidate state, baseline availability, objectives/statuses, allocations, per-contribution technology allocation totals, policy identity/version, progression records, and idempotency data in deterministic order.
- Bump the **inner** state schema (to v7 or the then-current next version) only. Keep the outer envelope/SaveKey unchanged.
- Migrate inner v1-v6 without inventing technology history: legacy released versions and existing projects must receive explicitly unavailable/legacy technology state, not an empty-complete state. An active project with unavailable baseline must not acquire/develop a technology until an approved explicit baseline establishment/recovery path exists.
- Validate the entire technology payload and references against the current catalogs and ownership/source lineage during restoration. Stage all model, project, allocation, and record data and publish it atomically; malformed/stale technology state must not partially restore or discard unrelated preserved payloads. Define a fail-closed preservation/retry behavior consistent with existing AIModels restoration.
- Preserve contribution IDs and consumed amounts exactly. Validate each persisted allocation against its accepted contribution, the persisted consumed ledger, project/model identity, and aggregate allocation ceiling.

No persistence or migration was implemented in this audit.

## 7. Progression policies

Keep the H4 interface's explicit ID/version and pure-evaluation intent, but harden its production contract before registration:

- Register immutable policy implementations during plugin composition before initialization; disallow policy mutation during a campaign transaction or snapshot the registry for the active campaign.
- Resolve exact `(PolicyId, Version)` from persisted objective identity. Never silently substitute the latest version. If the exact version is unavailable, the objective is blocked and its staged evidence remains intact.
- Pass a validated immutable evidence view containing manager-verified allocations, dates/IDs, and exact quantities. The policy must not query globals, mutate state, or decide ownership.
- Validate every policy output against objective operation, expected state, catalog definition, target level, and H3 transition before staging. Treat exceptions, unsupported enum values, null results, or invalid proposals as transaction failure.

Policy **mechanics** (interface, registration, exact-version lookup, deterministic input/output validation, and test doubles) can be implemented without balancing. Production eligibility thresholds, work-to-objective rules, evidence windows/decay, or different requirements per technology require approved gameplay evidence/balance decisions and must not be invented.

## 8. Risks, unresolved questions, and decisions

1. **Evidence authority (required correction):** H4 currently accepts a claimed consumed amount up to `ContributionValue`, not the actual manager ledger. Replace that trust boundary before integration.
2. **Allocation ownership:** H4 allocation state lives in immutable project aggregate instances and cannot prevent double allocation across forks or manager transactions. A canonical manager-owned cross-project allocation ledger is required.
3. **Reuse with Phase 6 work:** decide explicitly whether consumed contribution work remains available to satisfy ordinary model training while being allocated as technology evidence. Avoid silently changing Phase 6 semantics.
4. **Policy decision:** no production policy is registered or approved. Until one is, objectives must remain blocked.
5. **Objective lifecycle:** H4 lacks cancellation/invalidation/blocked statuses and live project/source validation. Add these before exposing operations through a manager.
6. **Baseline provenance:** H4 accepts a supplied state set. Integration needs an authoritative baseline source. Existing versions have no technology snapshots, so legacy baselines cannot be reconstructed.
7. **Improvement inheritance:** no released version carries technology state. The first integration should not pretend that an improvement starts from an inferred source snapshot; explicit baseline behavior remains unresolved until version snapshot work.
8. **Training progression date:** the lifecycle argument named `day` is populated from the verified `mainScript.week` field and converted to `AIModelGameDate(year, month, week)`. New records should use that canonical date, not wall-clock time or a second calendar interpretation.
9. **Atomic boundary:** a separate post-processor cannot preserve all-or-nothing semantics. Integration must stage and publish inside the manager transaction or through a coordinator with the same single commit.

## 9. Proposed small implementation breakdown for the next phase

1. **H6-A — Evidence authority and allocation ledger:** manager-issued consumed-work receipts, accepted-contribution lookup, canonical allocation totals, stale receipt rejection; decide whether consumption is reusable for ordinary model work.
2. **H6-B — Objective lifecycle and policy hardening:** add blocked/cancelled/invalidated states and explicit live identity/source checks; freeze exact policy versions and validate pure results.
3. **H6-C — Joint weekly transaction:** stage technology candidates/allocations/records in `ProcessTrainingWeek` and commit them atomically with Phase 6 data and week identity. Add retry, duplicate-week, stale-source, multi-project rollback, and failure injection tests.
4. **H6-D — Persistence/migration:** extend `AIModelManagerState` and inner schema with fail-closed legacy migration, atomic restoration, deterministic serialization, and tests for malformed/stale payload preservation.
5. **H6-E — Regression gate:** focused technology/manager tests, Phase 5/6 and AI Studio suites, full TestRunner, both Release builds; no gameplay claim until later runtime verification.

## Recommendation

**The current H4 contracts are not sufficient for safe integration.** Before weekly integration, correct the evidence-authority boundary (manager-verified consumed receipts), establish a canonical allocation ledger that cannot be forked or double-spent, and add objective cancellation/invalidation plus live project/source-version checks. The semantics of reusing consumed work alongside ordinary Phase 6 training and the production progression policy must also be explicitly decided. The required implementation order is evidence/ledger and lifecycle/policy hardening first, then joint weekly transaction staging, followed by persistence/migration. No code was changed in this audit.
