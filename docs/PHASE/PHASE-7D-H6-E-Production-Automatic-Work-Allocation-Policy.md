# Phase 7D-H6-E — Production Automatic Work Allocation Policy

**Status:** Blocked before implementation; no production allocation policy was added.  
**Reason:** The current approved inputs define eligibility and upper bounds, but no approved balancing objective determines how to choose between eligible training and technology destinations.  
**Source/test/project/persistence changes:** None.  
**Runtime verification:** Not performed.

## 1. Existing architecture inspected

### Source and reports

- `Systems/AIModels/AIModelAutomaticWorkAllocation.cs`
- `Systems/AIModels/AIModelManager.cs`
- `Systems/AIModels/AIModelWorkBudget.cs`
- `Systems/AIModels/AIModelTechnologyObjectiveLifecycle.cs`
- `Systems/AIModels/AIModelTechnologyDevelopmentObjective.cs`
- `Systems/AIModels/AIModelTechnologyProgressionPolicy.cs`
- `Systems/AIModels/AIModelTrainingProgressionProcessor.cs`
- `Systems/AIModels/AIModelTrainingProject.cs`
- `Systems/AIModels/AIModelTrainingWeekIdentity.cs`
- `Plugin.cs`
- `PHASE-7D-H6-A-Authoritative-Evidence-Automatic-Allocation.md`
- `PHASE-7D-H6-B-Manager-Owned-Budget-Objective-Lifecycle.md`
- `PHASE-7D-H6-C-Atomic-Joint-Weekly-Progression.md`
- `PHASE-7D-H6-C-Architecture-Resolution-Proposal.md`

### Verified current contracts

- `IAIModelAutomaticWorkAllocationPolicy` receives one immutable `AIModelAutomaticWorkAllocationInput` and returns an `AIModelAutomaticWorkAllocationResult`.
- Input includes one campaign/company/week identity, one model, specialization and source-version lineage, a collection of contribution offers, a collection of destination caps, and allocation/budget revisions. Constructors defensively copy and deterministically order entries.
- A destination exposes type, project ID, optional objective ID, `RemainingWork`, and `AvailableCapacity`. These are limits, not preference scores.
- Each offer carries its accepted contribution record, unallocated work, and maximum allocatable amount. The manager validates offers against accepted contribution identity and its current budget before calling the policy.
- Decisions identify contribution, destination, project/objective, and a positive decimal amount. The manager/ledger validates destinations and cumulative limits before a candidate can be staged.
- The registry registers exact `(ID, version)` pairs, rejects invalid/duplicate registrations, and resolves only an exact version whose implementation still reports the registered identity.
- The manager checks policy identity/result and catches evaluation exceptions. Its current standalone allocation candidate cannot be published; it returns `WeeklyIntegrationRequired`.
- `AIModelAutomaticWorkAllocationResult.Success` and ledger result validation currently require at least one decision. A valid no-op result is not representable.
- The current ledger validation compares allocation work amounts against `RemainingWork` and, for training, `AvailableCapacity`. Phase 6 compute capacity is a distinct unit and cannot be used as employee-work capacity without a separately verified contract.
- `Plugin` currently does not instantiate/register an allocation policy or a policy registry. Existing policy registry use is in tests. `AIModelTrainingProgressionProcessor` still invokes the Phase 6 training-only weekly route; this task must not change that route.
- H6-A receipts mean already-consumed Phase 6 training work. H6-B available work is based on accepted contribution value less manager-authoritative training consumption and reserved/allocated work. Neither receipt type is a valid technology-work budget source.
- Technology objective lifecycle status is available in the H6-B contract, but no production manager-owned objective registry feeds destinations to a production allocator. H6-C owns the manager integration.

## 2. Production policy identity and version

No production policy ID/version was selected or registered. Choosing an identity without implementing a valid, approved allocation behavior would create the appearance of a usable policy while failing the primary H6-E requirement.

After the owner approves the allocation objective, the implementation should introduce one stable ID and positive version, register it once during `Plugin` composition, and pass that exact identity to manager-controlled resolution. It must not choose a latest version, infer an ID from registration order, or silently substitute another policy. The registry already supplies exact-key duplicate rejection and resolution; H6-C must remain responsible for authoritative invocation and commit.

## 3. Allocation behavior and the missing balancing decision

### Verified available inputs

The policy can observe:

- The amount available from each accepted contribution.
- Exact contribution campaign/company/model/project/specialization/source-version identity.
- Canonically ordered eligible destination records.
- Destination remaining-work caps and a current capacity field.
- Canonical week and ledger/budget revisions.

These inputs allow the policy to validate bounds and return deterministic decisions. They do **not** establish which eligible destination should receive a work unit when both training and technology are eligible.

### Why the behavior cannot be safely chosen here

The following all require an unapproved balancing objective:

- Sending work to the first destination in sorted order.
- Always preferring training or technology.
- Splitting evenly or proportionally.
- Prioritizing the destination with less remaining work.
- Maximizing the number of objectives/projects touched.
- Rotating priorities across weeks.
- Any “fairness,” utility, or weighted score rule.

Deterministic ordering guarantees repeatability; it does not make the first item more deserving. Treating order as the destination choice would disguise a balancing rule as an implementation detail. Remaining work and available capacity are ceilings only. No verified contract defines a relative utility or conversion between employee work and a technology objective.

**Exact owner decision required:** Specify the policy’s approved allocation objective/selection rule for periods in which both at least one training project and at least one technology objective are eligible. The rule must state how the policy chooses work destinations without inventing numerical values and how it treats multiple eligible destinations within either class. Until that is approved, no production policy can satisfy both automatic competition and the prohibition on hidden priority/ratios.

This decision is separate from the already stated outcomes:

- Ineligible destinations receive no work.
- Work the approved policy does not assign remains available for a later week.
- No eligible destination yields a valid no-op.
- A valid partial result is allowed.
- Technology work remains attributed to its objective if it is later cancelled.

Those rules govern outcomes and evidence retention, but do not determine the balancing choice when both destination classes are eligible.

## 4. Eligibility and destination validation

Eligibility is authoritative manager work, not a policy-created claim. The eventual manager must build inputs only from:

- Training destinations whose live project/model ownership, specialization, source lineage, remaining requirement, and existing Phase 6 compute gate are valid.
- Technology objectives in an eligible lifecycle state, associated with a manager-owned technology aggregate and matching the exact live project/model/source identity.
- Accepted contribution offers whose manager budget and ledger revisions are current.

The pure policy should only choose among supplied immutable destinations. It must not create destinations or decide that a blocked, cancelled, completed, invalidated, stale-source, foreign, or unknown objective is eligible.

The current input is scoped to one model/specialization/source version, and a decision's project must match the contribution's training project. H6-C's manager coordinator must group and validate projects/objectives appropriately and enforce all authoritative campaign/company/project/model/source identities. H6-E must not broaden this into a second allocation authority.

The current `AvailableCapacity` field needs an approved contract interpretation before using it as a work cap. Phase 6 compute units and employee contribution work units are distinct. A production policy must not compare or convert them.

## 5. No-op, partial, and failure semantics

### Current behavior

- A successful policy result can contain only a nonempty decisions list; ledger validation rejects zero decisions.
- Missing exact policy resolution returns failure.
- The manager treats an exception or invalid result as an invalid allocation.
- Candidate validation rejects unknown contribution/destination, duplicated or invalid decisions, and over-allocation.

### Required contract correction before a production implementation

The result contract should distinguish:

1. **Allocated:** one or more validated decisions.
2. **Valid no-op:** no eligible destinations or no work assigned; empty decision list is valid and consumes nothing.
3. **Invalid policy result:** malformed identity/data, unknown or ineligible destination, over-allocation, or inconsistent output.
4. **Missing/unsupported policy:** registry cannot resolve exact ID/version.
5. **Evaluation exception:** explicit fail-closed error with no manager mutation.

A valid partial allocation leaves the remainder unreserved and available in the authoritative budget. A valid no-op creates no allocation ledger records and does not advance destination progress. Manager validation remains mandatory even when the policy itself is correct. H6-C must not fall back to `ProcessTrainingWeek` if the joint policy path fails or cannot resolve.

## 6. Compatibility

### H6-A

Preserve accepted contribution and receipt identity/revision validation. H6-A training evidence continues to represent work already consumed by Phase 6; the production allocation policy must use only manager-supplied pre-consumption offers and must not construct technology availability from receipts.

### H6-B

Preserve the manager-owned work-budget source, exact ownership/source-lineage validation, immutable input, exact policy registration concepts, and lifecycle states. H6-B's manager-owned candidate ledger remains unpublished until H6-C's joint commit. H6-E does not add objective storage or publish allocation state.

### Phase 5 and Phase 6

No Phase 5 employee work integration, contribution intake, skill weighting, or Phase 6 consumption math was changed. H6-E does not invoke weekly processing or change compute capacity. The policy's work amounts remain separate from compute capacity.

### Persistence ownership

No schema, sidecar, SaveKey, migration, or `CampaignIdentityManager` change was made. H6-D remains unstarted.

## 7. Files changed

No source, test, project, or runtime files were changed. This report is the only file created.

## 8. Tests and build results

No tests or builds were run because no source code was changed and no production implementation was added. H6-E completion criteria are **not met**.

No runtime or in-game verification was performed.

## 9. Remaining H6-C dependency and exact blocker

H6-E cannot safely provide a real automatic work allocator until the owner approves the balancing objective described in Section 3. Implementing exact registration alone, a no-op-only policy, a greedy order, an even split, or an arbitrary priority would not meet the approved design. A no-op result contract correction is independently identifiable, but implementing only that contract would still leave H6-E without a production allocator and is therefore deferred pending owner direction.

After approval, H6-E can implement and test the pure production policy and exact registration lifecycle without altering the weekly transaction. H6-C can then consume its exact decisions, create distinct manager-authoritative technology allocation provenance, and publish training/technology/ledger state atomically. H6-C remains responsible for ensuring the policy cannot bypass manager validation.

H6-C, H6-D, and runtime verification were not performed.

## 10. Completion status

**H6-E is blocked and not complete.** The required owner decision is the policy objective/selection rule for allocating work when both training and technology destinations are eligible, including how to choose among multiple eligible destinations of each type. No allocation ratio, hidden priority, or fallback was invented. Work stopped before source changes as required.
