# Phase 7D-H6-A — Authoritative Work Evidence & Automatic Allocation Foundation

**Status:** Contract foundation implemented; live exclusive work routing intentionally deferred.  
**Runtime verification:** Not performed. The game was not launched and no save files were accessed.

## 1. Files inspected

### Phase 7D technology contracts

- `Systems/AIModels/AIModelTechnologyDefinition.cs`
- `Systems/AIModels/AIModelTechnologyCatalog.cs`
- `Systems/AIModels/AIModelTechnologyRequirementEvaluator.cs`
- `Systems/AIModels/AIModelTechnologyState.cs`
- `Systems/AIModels/AIModelTechnologyStateSet.cs`
- `Systems/AIModels/AIModelTechnologyStateTransitions.cs`
- `Systems/AIModels/AIModelTechnologyEvidence.cs`
- `Systems/AIModels/AIModelTechnologyEvidenceAllocation.cs`
- `Systems/AIModels/AIModelProjectTechnologyState.cs`
- `Systems/AIModels/AIModelTechnologyProgressionPolicy.cs`
- `Systems/AIModels/AIModelTechnologyProgressionRecord.cs`
- H2, H3, H4 reports and `PHASE-7D-H5-Technology-Development-Integration-Audit.md`

### Training, manager, persistence, lifecycle, and tests

- `Systems/AIModels/AIModelManager.cs`
- `Systems/AIModels/AIModelTrainingContribution.cs`
- `Systems/AIModels/AIModelTrainingProject.cs`
- `Systems/AIModels/AIModelTrainingProgressionProcessor.cs`
- `Systems/AIModels/AIModelTrainingWeekIdentity.cs`
- `Systems/AIModels/AIModelVersion.cs`
- `Systems/AIModels/AIModelManagerPersistence.cs`
- `Systems/AIModels/CampaignIdentityManager.cs`
- `Plugin.cs`
- `Core/ModManager.cs`
- `Core/Lifecycle/GameLifecycleCoordinator.cs`
- `Patches/Lifecycle/TimeProgressionPatch.cs`
- `Tests/AIModelTrainingProgressionTests.cs`
- `Tests/TestRunner.cs`
- `Tests/TestRunner.csproj`
- `Mgt2Mod.csproj`

## 2. Evidence receipt authority and validation

Phase 6 acceptance stores immutable contributions in `AIModelManager`. Their positive `ContributionValue` is calculated from the specialization-weighted skill snapshot. The manager’s weekly transaction consumes some or all of that value directly as model-training work; one contribution point is one work unit. The persisted consumption ledger is cumulative and may be lower than the original value.

`AIModelManager.TryCreateTrainingEvidenceReceipt` now accepts only a contribution ID and resolves it from the accepted registry. Under the manager lock it validates campaign/company context, the exact project and model relationship, specialization, source-version number and derived version ID, and the actual positive amount in the manager consumption ledger. Callers cannot supply a consumed amount or use identity fields as ownership proof.

Receipts are immutable snapshots containing accepted contribution identity and the ledger amount. They carry a private manager authority epoch and consumption revision; `IsCurrentTrainingEvidenceReceipt` rejects a receipt after a new successful weekly ledger commit, state reset/restore, identity mismatch, changed project/model relationship, or source-version mismatch. The receipt amount records work that Phase 6 has already consumed for training. **It is provenance only and is not exposed as work available for technology allocation.**

## 3. Automatic allocation policy contracts

`AIModelAutomaticWorkAllocation.cs` adds immutable internal-construction contracts for:

- The campaign/company/week/model/specialization/source-version input.
- Accepted contribution offers, their unallocated amount, eligible destinations, remaining work, and training capacity.
- Per-contribution destination decisions and typed outcomes.
- Versioned policy registration and exact `(ID, version)` lookup.

Inputs and results defensively copy collections and sort them deterministically. The contracts contain no player-facing amount or destination-selection API. There is no registered production policy, fixed ratio, conversion threshold, or policy execution against gameplay state in this task. If the required policy version is absent, exact lookup fails and no allocation can proceed.

## 4. Allocation ledger design and current boundary

`AIModelWorkAllocationLedger` is an immutable staging representation. It records allocation and operation IDs, destination type/project/objective, amount, contribution and owner/model identity, policy ID/version, and canonical week/date. Its candidate-stage operation validates:

- Source ledger and input revision.
- The policy result’s contribution and destination eligibility.
- Per-contribution offer limits and cumulative allocation limits.
- Aggregate destination work and training capacity.
- Duplicate allocation IDs and operation IDs.
- Idempotent retries using a stable operation fingerprint.
- Deterministic allocation IDs and entry ordering.

A failed stage returns no candidate and leaves the original ledger unchanged. The ledger can stage only from an input snapshot; it is **not yet the manager’s canonical published ledger**, and it does not provide a serialized commit/CAS boundary. Forks of the same ledger can independently produce candidates, so cross-fork/concurrent exclusivity is not claimed at runtime.

The future manager integration must create offers from a validated, genuinely unallocated budget, check the manager-owned ledger revision under its transaction lock, and publish one candidate ledger with the other weekly state. H6-A does not provide a production offer builder or publish path.

## 5. Exclusive allocation and Phase 6 compatibility

The contract-level staging tests demonstrate that one finite offer can be split between training and technology, but the aggregate allocation cannot exceed that offer; separate technology objectives also cannot each spend the same offered amount. This establishes pure candidate validation, not live automatic allocation.

The current Phase 6 weekly loop consumes contribution work directly into training projects. Treating its cumulative `GetConsumedContributionWork` value as technology-available would count the same unit twice. A separate technology ledger alone cannot fix that: the joint weekly operation must first divide the eligible work budget between training and technology, then stage both destinations and publish both allocations/consumption results atomically.

Accordingly:

- `AIModelTrainingProgressionProcessor` behavior and `ProcessTrainingWeek` work-consumption semantics remain unchanged.
- No consumed receipt is passed to the H4 evidence-allocation path.
- No independent post-week processor, gameplay allocation route, or temporary double-spend path was added.
- The data model is ready for that joint boundary, but automatic exclusive allocation is not yet active.

## 6. Atomicity and idempotency guarantees

Receipt issuance reads authoritative manager state and is revision-bound. Allocation candidate staging is immutable and pure: invalid input, stale revision, over-allocation, or duplicate-operation conflict returns without changing the prior snapshot. Repeating an identical operation against its resulting candidate returns `AlreadyApplied`; reusing its operation ID with different decisions is rejected.

These are domain-staging guarantees only. Concurrent commits and atomicity with Phase 6 training are **not** implemented until the future manager-owned weekly transaction coordinates the shared work budget, all destinations, and the single publication point.

## 7. Persistence boundary and H6-D requirements

No persistence schema or `CampaignIdentityManager` behavior was changed. `CampaignIdentityManager` remains the sole owner of the `AIModels` SaveKey.

H6-D will need to persist, within the existing inner AIModels payload:

- The canonical allocation ledger and its revision.
- Allocation IDs, operation IDs, per-contribution totals, and idempotency fingerprints.
- Destination type and project/objective identity.
- Campaign/company/model/specialization/source-version identity.
- Policy ID and exact version.
- Evidence receipt provenance and source ledger revision/epoch semantics (or a validated persisted equivalent).
- Canonical allocation week/date and deterministic ordering.

Legacy saves must not infer technology-available work or invent historical allocation records. The migration must preserve Phase 6 consumption exactly and mark unavailable technology/allocation state explicitly.

## 8. Files created and modified

Created:

- `Systems/AIModels/AIModelTrainingEvidenceReceipt.cs`
- `Systems/AIModels/AIModelAutomaticWorkAllocation.cs`
- `PHASE-7D-H6-A-Authoritative-Evidence-Automatic-Allocation.md`

Modified:

- `Systems/AIModels/AIModelManager.cs` — authoritative receipt issuance/currentness validation and in-memory consumption-ledger revision invalidation only.
- `Tests/AIModelTrainingProgressionTests.cs` — receipt, allocation contract, policy registry, deterministic staging, duplicate-operation, stale-revision, and atomic-failure tests.

No H1-H5 source contracts, `CampaignIdentityManager`, persistence schema, UI, Harmony patches, or production policies were changed.

## 9. Tests and builds

- Focused Release progression/evidence/allocation tests: **55 passed, 0 failed**.
- Complete Release TestRunner suite: **1,610 passed, 0 failed**. The full runner includes the existing technology catalog (H1), requirements (H2), state (H3), project technology (H4), Phase 5/6, and AI Studio suites. H5 is a read-only architecture audit and has no separate executable test suite.
- `dotnet build Mgt2Mod.csproj -c Release`: **succeeded**, 0 warnings, 0 errors.
- `dotnet build Tests\TestRunner.csproj -c Release`: **succeeded**, 0 warnings, 0 errors.

No in-game verification is claimed.

## 10. Remaining work for H6-B through H6-E

- **H6-B — Manager-owned budget and ledger:** introduce a validated work-budget source and canonical manager-owned allocation ledger. Do not treat Phase 6-consumed work as technology-available. The weekly transaction must own the budget before either destination consumes it.
- **H6-C — Joint weekly integration:** execute the selected immutable policy inside `ProcessTrainingWeek` staging; serialize revision checks; atomically publish training progress/consumption, technology allocations/state/records, and the idempotency marker. Add failure, retry, duplicate-week, fork/concurrency, and multi-project rollback tests.
- **H6-D — Persistence:** version and migrate the inner AIModels state through the existing `CampaignIdentityManager` SaveKey owner; validate all references and preserve legacy technology state as unavailable rather than fabricated.
- **H6-E — Production policy and regression gate:** add only explicitly approved policy identity/version and balancing rules, then run focused and full regressions/builds. Do not invent ratios or thresholds.

## Recommendation

**Safe to use as the H6-B contract foundation; not safe for live allocation or the later joint weekly integration until the shared pre-consumption work budget and canonical manager commit are implemented.** The current Phase 6 transaction must be changed only as part of that approved joint boundary. Until then, receipts prove historical training consumption but cannot fund technology development, and no production allocation policy is active.
