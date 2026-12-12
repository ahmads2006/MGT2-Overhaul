# Phase 7D-H6-C Architecture Resolution Proposal

**Purpose:** Design-only resolution proposal for the H6-C blockers.  
**Status:** For owner review; no implementation authorized by this report.  
**Code, tests, project files, persistence, runtime behavior:** Not modified.  
**Runtime verification:** Not performed.

## 1. Executive summary

The H6-C audit identified three blockers to a safe joint weekly transaction:

1. **Production allocation policy is absent.** H6-A/B provide an exact-version policy contract and registry, but no production policy is registered in `Plugin`. H6-C requires fail-closed resolution while H6-E owns production policy selection/balancing.
2. **H4 evidence currently means work already consumed by training.** H6-A receipts and H4's `AIModelTechnologyEvidence` describe actual Phase 6 consumed work. Reusing them for a technology destination would double-count the same work.
3. **Technology aggregate state is outside the manager.** `AIModelProjectTechnologyState` is immutable and has guarded live-project APIs, but `AIModelManager` does not own the aggregate and the production plugin does not create/register it.

The recommended resolution is to preserve one authority boundary: `AIModelManager` owns the work ledger, technology project states, and a single weekly coordinator. Allocation policy is a separately registered pure component with immutable ID/version; technology evidence is issued from the *technology-destined allocation candidate*, never from a training-consumption receipt; and manager-owned immutable project aggregates are published with training progress and allocation history in one commit.

No allocation weights, ratios, conversion rates, thresholds, or default routing policy are proposed. A production policy can be implemented by H6-E against the existing automatic allocation abstraction, but H6-C cannot safely activate until an exact production policy and version are approved and registered. H6-D should persist the new authoritative state before the feature is enabled for saves that must survive reload.

### Recommendation at a glance

- Keep H6-A/H6-B complete and preserve their receipt meanings.
- Obtain owner approval for the allocation policy identity/version and the behavior of valid unallocated remainder.
- Use H6-E to supply/register the explicitly approved production allocation policy; it must not be a hidden training-first or technology-first default.
- Implement the manager-owned evidence and joint transaction in H6-C.
- Implement H6-D persistence for the resulting objective, allocation, and idempotency state before production activation across save/load.

## 2. Scope, evidence, and verified current facts

The following are **verified implementation facts** from the current source and existing H5/H6 reports. Recommendations below are **proposed design**, not current behavior.

### 2.1 Sources inspected

- `Systems/AIModels/AIModelManager.cs`
- `Systems/AIModels/AIModelWorkBudget.cs`
- `Systems/AIModels/AIModelAutomaticWorkAllocation.cs`
- `Systems/AIModels/AIModelTechnologyObjectiveLifecycle.cs`
- `Systems/AIModels/AIModelTechnologyDevelopmentObjective.cs`
- `Systems/AIModels/AIModelTechnologyProgressionPolicy.cs`
- `Systems/AIModels/AIModelTechnologyEvidence.cs`
- `Systems/AIModels/AIModelTechnologyEvidenceAllocation.cs`
- `Systems/AIModels/AIModelProjectTechnologyState.cs`
- `Systems/AIModels/AIModelTrainingProgressionProcessor.cs`
- `Systems/AIModels/AIModelTrainingContribution.cs`
- `Systems/AIModels/AIModelTrainingContributionProcessor.cs`
- `Systems/AIModels/AIModelTrainingProject.cs`
- `Systems/AIModels/AIModelTrainingWeekIdentity.cs`
- `Systems/AIModels/AIModelManagerPersistence.cs`
- `Systems/AIModels/CampaignIdentityManager.cs`
- `Plugin.cs`
- `Core/ModManager.cs`
- `Core/Lifecycle/GameLifecycleCoordinator.cs`
- `Patches/Lifecycle/TimeProgressionPatch.cs`
- `Tests/AIModelTrainingProgressionTests.cs`
- `Tests/AIModelProjectTechnologyTests.cs`
- `Tests/TestRunner.cs`, `Tests/TestRunner.csproj`, and `Mgt2Mod.csproj`
- `PHASE-7D-H5-Technology-Development-Integration-Audit.md`
- `PHASE-7D-H6-A-Authoritative-Evidence-Automatic-Allocation.md`
- `PHASE-7D-H6-B-Manager-Owned-Budget-Objective-Lifecycle.md`
- `PHASE-7D-H6-C-Atomic-Joint-Weekly-Progression.md`

### 2.2 Existing Phase 6 transaction

`AIModelManager.ProcessTrainingWeek` takes the manager `_lock`, validates campaign/company/week identity and duplicate/stale weeks, calculates capacity, stages projects/consumption/assignments, revalidates context, and publishes them with `_lastProcessedTrainingWeek`. Projects are ordered by project ID; contributions are consumed in deterministic date/source-event order. Failed pre-commit processing does not publish staged state.

`AIModelTrainingProgressionProcessor.OnDayPassed` is registered once through `Plugin` and is the current weekly route. The lifecycle coordinator deduplicates calendar callbacks; the manager also rejects an already-processed campaign/company/week. There is no separate production technology weekly processor.

### 2.3 H6-A/B state

- H6-A's manager-issued training evidence receipts prove **already-consumed Phase 6 training work**. They are revision/epoch checked and must keep that meaning.
- H6-B budget snapshots resolve manager-accepted contribution records, validate identity/source lineage, and compute `ContributionValue - training consumption - ledger allocations`.
- The H6-B manager owns an immutable allocation ledger and stages automatic-policy results under the manager lock. Candidate publication is deliberately refused with `WeeklyIntegrationRequired`.
- H6-B's project technology aggregate stores immutable objectives, evidence allocations, candidate technology states, and progression records, but it is not stored in `AIModelManager`.
- `Plugin` does not construct or register a production automatic-allocation policy or a technology progression policy.
- `CampaignIdentityManager` is the sole AIModels SaveKey owner. H6-C does not authorize changing persistence ownership or schema.

## 3. Recommended production allocation policy architecture

### 3.1 Separate policy contract from policy selection

The automatic allocation contract can be finalized independently of balancing:

- Keep `IAIModelAutomaticWorkAllocationPolicy` as a deterministic, side-effect-free evaluator of immutable input.
- Resolve an explicit `(PolicyId, PolicyVersion)` selected by approved configuration/composition code.
- Register that exact implementation once during plugin composition. Reject invalid IDs, nonpositive versions, duplicates, or an implementation whose identity changes after registration.
- Pass the resolved policy identity into the weekly operation. Do not have the manager search for “the latest” or choose an implicit default.
- Have the manager validate the returned policy ID/version and every decision against authoritative contribution offers and current eligible destinations.
- Keep policy evaluation free of global game state and manager mutation. The manager supplies the complete snapshot; the policy returns decisions only.

This defines how policy identity, registration, and resolution work without specifying a production allocation formula. H6-E can select and implement the approved production policy. H6-C can implement the coordinator against that policy contract, but it cannot safely enable the production weekly route if the exact policy is not registered.

### 3.2 Fail-closed outcomes

- **Missing or unsupported allocation policy:** reject the weekly transaction before any work or project state is published. Do not call the old training-only path as a fallback after the joint path is activated.
- **Missing/unsupported technology progression policy for an objective:** the objective lifecycle should mark it Blocked with the existing typed reason before it is offered as a technology destination. If an objective is still marked Active but its exact policy cannot resolve during the joint transaction, reject the complete transaction rather than allocating work to an invalid destination.
- **Policy exception, malformed result, unknown destination, identity mismatch, or over-allocation:** reject the complete candidate transaction.
- **Valid policy result that leaves some work unassigned:** do not consume the remainder. It remains available for a later eligible week, unless the owner explicitly approves a policy contract requiring complete assignment. Never turn “unassigned” into an implicit training or technology choice.

The current `AIModelAutomaticWorkAllocationResult.Success` requires at least one decision. A future contract should distinguish a valid “no work assigned this week” result from an invalid/missing policy result. This is necessary for periods with no eligible destination; it is not a fallback allocation policy.

### 3.3 Capacity units need an explicit correction

The current allocation destination contract has `AvailableCapacity`; candidate validation compares a decision's work `Amount` directly against this value. Phase 6's compute capacity is a separate throughput gate: it determines whether a project's required compute for the week can be allocated, while contribution points are work units. Compute units must not be treated as employee work units.

Before H6-C, clarify the contract to represent, separately:

- **Training eligibility/compute grant:** whether the existing all-or-nothing Phase 6 compute gate admits the project for this week, and the compute units reserved.
- **Training work limit:** remaining required work and authoritative work budget available to allocate.
- **Technology objective capacity:** remaining objective/evidence capacity, if any is defined by the objective contract.

Do not compare compute units directly with work amount or derive a work conversion rate. Preserve Phase 6's deterministic project ordering and compute grant behavior.

## 4. Separate authoritative technology allocation evidence

### 4.1 Meaning and authority

Add a distinct internal manager-issued technology allocation receipt/provenance record. It represents work that the canonical weekly transaction assigned to one specific technology objective, not work consumed by training. It should include at least:

- Unique allocation ID and weekly operation ID.
- Contribution ID and immutable accepted contribution identity.
- Campaign, company, model, training project, specialization, and exact source-version number/ID.
- Technology objective ID and destination type.
- Exact allocated decimal amount and canonical game-week identity.
- Allocation policy ID/version.
- Allocation-ledger revision and manager authority generation (or equivalent restore epoch).

The manager creates this provenance only after resolving the contribution from its accepted registry, validating the live owning project/model/objective and current available budget, and staging the allocation in the weekly candidate. The staged receipt is not exposed as authoritative before commit. At commit the allocation ledger and matching H4 aggregate evidence are published together; on failure the receipt and all candidates are discarded.

### 4.2 Exclusive budget accounting

The available amount for a contribution must reconcile exactly:

`ContributionValue = Available + TrainingConsumed + TechnologyCommitted + InFlightReserved`

`InFlightReserved` exists only inside the isolated weekly candidate; it is not externally spendable. The committed historical allocation ledger may retain both destination types for audit, but budget calculation must count only the *unsettled destination ownership*, not blindly sum every historical entry.

Specifically:

- Training-destined work becomes the existing cumulative Phase 6 training consumption at the same commit point. Its allocation record is historical provenance and must not also be subtracted as a reservation.
- Technology-destined work becomes committed technology evidence/allocation and is excluded from all later work budgets. It must not be added to training consumption.
- Unassigned work remains available.
- A work unit has one committed destination and cannot be reallocated.

This corrects an accounting ambiguity in current H6-B: `GetAllocatedWork` currently sums all ledger entries, while the budget separately subtracts consumed training work. A joint implementation must add a settlement/destination-state model or equivalent totals so a committed training allocation is not counted twice. H6-C should not publish an intermediate “reserved” ledger and later attempt compensation.

### 4.3 H4 consumption

H4 should consume only committed technology-allocation receipts:

1. Validate receipt provenance against the same staged operation, objective, contribution, project/model/source identity, week, and manager ledger revision.
2. Convert the receipt to an immutable technology evidence allocation inside the copied H4 aggregate.
3. Reject duplicate allocation IDs/operation IDs and evidence already allocated to any objective.
4. Evaluate the objective policy over its deterministic set of accumulated technology evidence.
5. If the policy says evidence is insufficient, keep the newly allocated work attached to that objective as accumulated evidence but do not change the technology state. This is a valid no-transition outcome, not a failed transaction.
6. If the policy returns an invalid proposal, throws, or cannot resolve its exact version, reject the joint transaction and publish nothing.
7. If eligible, validate the proposed state against H1-H3 definitions and H4 transition rules, then stage the progression record and objective completion.

Allocated technology work is not refunded or reassigned if an objective is later cancelled/invalidated. Reclaiming it would reopen the same work unit to a second destination. This is the safest default and requires owner confirmation because cancellation can strand already-allocated work.

The existing H6-A `AIModelTrainingEvidenceReceipt` and `AIModelTechnologyEvidence.TryCreateFromConsumedContribution` remain historical training-consumption contracts. They must not be used by the new joint path.

## 5. Manager-owned technology objective state

### 5.1 Ownership and creation

`AIModelManager` should own a private map of immutable project technology aggregates keyed by `ProjectId` (or an equally canonical composite key). The manager is the only publisher. Callers receive immutable snapshots; there is no public “replace aggregate” or candidate commit API.

Provide an authorized creation/registration method on the manager that:

- Resolves the current player campaign/company context.
- Looks up the project and model by their authoritative IDs in manager-owned registries.
- Validates ownership, target model, specialization, project state, and exact source-version lineage.
- Requires a known/complete baseline obtained from an approved source; does not create a baseline by assuming legacy technology state is empty.
- Validates technology catalog, requirement evaluator, and exact progression policy IDs/versions.
- Rejects duplicate project technology state or duplicate objective IDs.
- Stages the immutable aggregate internally and publishes it under the manager lock.

Objective creation chooses the technology goal/policy identity, not employee work points or a destination allocation amount. Automatic weekly policy retains all control over how employee work is routed.

### 5.2 Lifecycle and weekly staging

- `Active`: exact live project/model/source identities and exact progression policy are valid; eligible for policy input.
- `Blocked`: a typed prerequisite, baseline, or policy-availability reason prevents work. It is not an allocation destination.
- `Completed`: terminal; progression record retained.
- `Cancelled`: terminal; allocated evidence remains historical and is not refunded.
- `Invalidated`: terminal; stale source lineage or changed/closed identity cannot be redirected to a newer version.

Before each weekly policy input is constructed, the manager revalidates the live project and model. A stale improvement source invalidates the objective; it never switches to the model's current version. State updates use copied immutable aggregates and only the manager's joint commit publishes them.

Multiple project aggregates must be staged in stable project ID order, with objectives and evidence ordered by stable IDs. Any invalid state that would make the candidate ambiguous rejects the whole week.

### 5.3 Persistence boundary

H6-C may add in-memory manager ownership without changing the AIModels persistence schema. However, newly accumulated technology state would not survive a save/load until H6-D persists it. That is a release/activation risk, not something to “fix” with a second SaveKey or hidden state.

`CampaignIdentityManager` remains the sole owner of the AIModels SaveKey. H6-D must persist the manager-owned technology aggregate, committed technology allocations/evidence, allocation settlement state, policy identities, week/operation idempotency records, and revisions in the existing inner payload/sidecar. Legacy saves must initialize to “technology state unavailable/unknown” or no registered technology aggregate according to the agreed migration contract; they must not invent historical technology state.

## 6. Proposed joint weekly transaction

The current lifecycle callback remains the sole weekly entry point. The processor should call one manager operation; it must not invoke a separate training-only mutation followed by technology work.

```mermaid
sequenceDiagram
    participant L as Weekly lifecycle callback
    participant M as AIModelManager transaction
    participant P as Exact allocation policy
    participant T as Technology project aggregates
    participant C as Compute capacity service

    L->>M: ProcessJointWeek(date, exact policy identity)
    M->>M: Lock; validate owner, week, duplicate/stale marker
    M->>M: Capture accepted contributions, projects, models, budget, revisions
    M->>M: Determine Phase 6 compute grants in existing stable order
    M->>M: Build eligible training/objective destinations
    M->>P: Evaluate immutable input (no global state or mutation)
    P-->>M: Deterministic destination decisions
    M->>M: Validate partition, amount, identity, capacity, IDs, revisions
    M->>M: Stage Phase 6 project progress and training consumption
    M->>T: Stage tech receipts, H4 evidence, objective results and records
    T-->>M: Immutable technology aggregate candidates
    M->>M: Stage allocation ledger and all manager state
    M->>M: Revalidate owner/project/model/source identities
    M->>M: Publish all candidates + weekly marker at one commit point
    M-->>L: Processed result
```

### Detailed sequence

1. **Enter one manager transaction.** Serialize all weekly progression calls using the same manager synchronization boundary. Resolve owner context and construct canonical campaign/company/week identity. Reject duplicates and older weeks before calling policy code.
2. **Snapshot authoritative state.** Under the manager lock, capture accepted contributions, training projects, models, training consumption, allocation ledger and revision, technology aggregates/revisions, and the committed week marker. Include only eligible, manager-owned records and validate exact source version IDs.
3. **Compute budget.** For each contribution, derive the remaining amount from its accepted value minus authoritative training consumption and committed technology allocations. Validate exact reconciliation and source-project ownership. No historical receipt supplies budget.
4. **Stage compute eligibility.** Use the existing capacity service and stable Phase 6 project ordering/compute gates. Compute units are not work units. Mark a training destination eligible only if it meets the existing compute gate; preserve the existing remaining-work ceiling.
5. **Build automatic-allocation input.** Include eligible contribution offers and training/active technology destinations, project/objective identity, remaining work, exact campaign/company/model/project/specialization/source lineage, and all relevant revisions. Sort deterministically.
6. **Resolve/evaluate exact policy.** Resolve the composition-selected exact policy ID/version. Missing or unsupported policy fails closed before any candidate is published. Evaluate an immutable snapshot. The manager validates policy identity again after evaluation.
7. **Validate decisions.** Validate finite positive decimal amounts, accepted contribution IDs, exact destination membership, objective lifecycle and identities, per-contribution totals no greater than available work, aggregate destination limits, unique IDs, canonical week, and stable operation fingerprint. Preserve unassigned remainder as available; do not silently re-route it.
8. **Stage Phase 6 training.** Run the existing training mathematics against training-destined amounts only. Preserve contribution date/source-event order, compute grants, project ordering, minimum-week progression, state transitions, and evaluation/release behavior. Stage cumulative training-consumption deltas, project state, and assignments without publishing.
9. **Stage technology.** Build manager-issued technology provenance from technology-destined decisions only. Apply each immutable receipt to the matching copied objective aggregate. Keep accumulated evidence if the exact progression policy validly returns “insufficient evidence”; otherwise stage a validated transition and immutable progression record. Reject invalid/missing policy results, stale objectives, or invalid state transitions.
10. **Stage ledger and final validation.** Append immutable decision/provenance records with clear settled destination semantics. Verify training and technology work are disjoint and their totals do not exceed the pre-week available amount. Revalidate manager ownership context, current project/model/source identities, objective revisions, consumption revision, ledger revision, and week marker.
11. **Single commit.** Replace the manager-owned projects, consumption ledger, assignments, technology aggregate map, allocation ledger, manager revision, and weekly marker together while still holding the lock. Advance revisions only as part of this publication.
12. **Return deterministic result.** The callback reports the committed week or a typed failure. A failed operation leaves every pre-transaction structure and marker unchanged; a retry uses the same canonical week/operation identity and recomputes from current authoritative state.

### 6.1 Phase 6 semantics to preserve

The joint path changes the *source of each project's per-contribution allowance*, not Phase 6's work math. The Phase 6 loop may only consume each contribution's training-destined amount. Existing compute allocation and minimum-week behavior must remain as-is. Contribution weighting/intake, ownership validation, evaluation, release rules, and project/consumption idempotency remain unchanged.

The old public/internal training-only `ProcessTrainingWeek` route must not be reachable from the production weekly processor after joint activation. It can be removed, narrowed to a test seam, or delegate to the joint operation only if its semantics are unambiguous. There must be exactly one production callback and no post-week technology processor.

## 7. Failure, retry, idempotency, and concurrency

### Atomic failure

All work occurs in local immutable/copy-on-write candidates. Policy exceptions, invalid decisions, capacity failures, objective-state failures, stale identities, and final validation failures discard all candidates. Do not publish and then compensate. The committed week marker is the final field published with the state, not an early reservation marker.

### Retry

Failed transactions do not consume a week identity or retain allocation operation IDs. Retrying the same week after correcting a transient cause is allowed. Stable operation/allocation IDs should be deterministic from canonical week identity plus a stable transaction sequence/input fingerprint, or be created once at attempt start and included only in the candidate. A committed operation ID replay returns the deterministic already-processed result and cannot add more work.

### Concurrency

All manager state mutators that affect transaction inputs must use the same lock/revision discipline. Calls for the same week serialize; the winner commits and the next sees `AlreadyProcessed`. If implementation evaluates policy outside the lock, it must add a global manager-state revision that changes for every relevant intake/project/model/objective/ledger mutation and perform compare-and-swap validation before commit. The simpler safe initial implementation is to evaluate the pure policy while holding the manager lock, provided it cannot call back into manager/global state and no other lock-order inversion is introduced.

### Previous weeks

The last committed marker and prior ledger/technology/training state are not changed by a failed later week. Persisted prior revisions must be validated on restore in H6-D; stale or malformed persisted totals should fail load atomically rather than clamping or inventing work.

## 8. Ownership boundaries

| Component | Owns | Must not own/do |
|---|---|---|
| `AIModelManager` | Accepted contribution authority; manager lock; canonical week marker; work budget; training-consumption ledger; allocation ledger; manager-owned technology aggregate map; staging and single publication point | Delegate authority to caller-created/forked aggregates; infer consumed evidence; apply fallback routing |
| Phase 6 training staging | Existing capacity and training calculations using only the transaction's training allocation | Publish independently, consume technology-assigned work, change contribution weighting |
| Technology project aggregate | Immutable objective state, technology evidence allocations, candidate technology state, progression records | Establish ownership from identity fields alone; publish itself; consume Phase 6 receipts |
| Allocation policy registry/policy | Exact ID/version registration and deterministic decisions from immutable input | Access global game/manager state, mutate aggregates, select implicit “latest/default” policy |
| `AIModelTrainingProgressionProcessor` | One weekly callback; invokes joint manager operation and reports result | Call training-only and technology processors separately |
| `CampaignIdentityManager` / H6-D persistence | Existing AIModels SaveKey owner and sidecar persistence of committed manager state | Create another SaveKey owner or invent legacy technology state |

```mermaid
flowchart LR
    C[Accepted contributions] --> M[AIModelManager authority]
    M --> B[Pre-consumption budget]
    B --> I[Immutable allocation input]
    R[Exact policy registry] --> P[Pure versioned policy]
    I --> P
    P --> D[Validated exclusive decisions]
    D --> S[Joint staged transaction]
    S --> T[Training candidate]
    S --> E[Technology receipts and H4 candidates]
    S --> A[Allocation ledger candidate]
    T --> K{One manager commit}
    E --> K
    A --> K
    K --> V[Coherent committed manager state]
    V --> H[H6-D sidecar persistence]
```

## 9. Alternatives considered

1. **Keep the old training-only weekly route and run technology after it.** Rejected: the same contribution can be consumed by training before technology allocation sees it; two commits permit partial success and violate exclusive allocation/atomicity.
2. **Reuse H6-A consumed-work receipts as technology evidence.** Rejected: they describe work already consumed by training, so this is double-counting, not a new technology budget.
3. **Send all work to training until a production policy exists.** Rejected: it is an implicit fallback policy and defeats the approved automatic competition model.
4. **Send all work to technology or use a fixed split.** Rejected: it invents a destination/ratio and has no approved balance basis.
5. **Treat missing policy as an empty successful result.** Rejected: that is a success-shaped fallback and current H6-C contract requires fail-closed behavior. A valid no-decision result is a separate explicit outcome requiring owner approval.
6. **Accept arbitrary H4 project-state candidates from callers.** Rejected: immutable copies can fork and independently commit; only manager-owned live state prevents stale or duplicate publication.
7. **Publish training first and roll it back if technology fails.** Rejected: rollback/compensation is error-prone and violates the required single publication boundary.
8. **Persist with a new AIModels SaveKey.** Rejected: `CampaignIdentityManager` must remain the sole owner.

## 10. Compatibility impact

### H6-A

- Preserve H6-A training evidence receipts as proof of *already-consumed training work*.
- Keep manager-issued receipt authority/revision semantics.
- Do not pass these receipts into the new technology allocation flow.
- Reuse H6-A's immutable identity, exact decimal, deterministic ID, and revision-validation patterns.

### H6-B

- Preserve the manager-owned budget snapshot, exact source lineage checks, policy registry concepts, lifecycle states, and manager serialization boundary.
- Extend the allocation ledger from candidate staging to joint commit only; add settlement/destination accounting to prevent training allocations from being subtracted twice.
- Manager-owned objective aggregates are the natural completion of H6-B's live-project API boundary.
- Review current destination `AvailableCapacity` semantics before H6-C: work and compute units must be separately represented.

### Phase 6

- Keep contribution acceptance, skill weighting, compute capacity, project order, contribution order, work arithmetic, minimum-week behavior, evaluation, release, ownership checks, and idempotency unchanged.
- Only restrict each Phase 6 contribution's eligible work amount to the manager-approved training destination.
- Replace, do not supplement, the current weekly training-only invocation after joint operation is activated.

### Phase 5

No Phase 5 code or behavior should change. Automatic work routing is not a player-facing division of points and must not alter existing employee work routing, employee contribution intake, department work, or other Phase 5 systems.

## 11. Recommended order within the existing five tasks

The five-task structure remains exactly H6-A through H6-E; no new H6 task or branch is proposed.

1. **H6-A — Complete (unchanged).**
2. **H6-B — Complete (unchanged).**
3. **Architecture proposal — Owner review/approval (this document; not a new H6 task).**
4. **H6-E — Before production activation:** define and register the owner-approved exact production allocation policy ID/version and selection lifecycle. Do not invent balance values. H6-E may also identify the exact technology progression policy registration expected by objectives.
5. **H6-C — After policy identity and evidence contract approval:** implement manager-owned objective state, technology allocation provenance, work/compute contract clarification, and the atomic joint weekly transaction. Keep persistence schema unchanged.
6. **H6-D — Immediately after H6-C and before feature release/save continuity is claimed:** persist the committed objective state, allocations, receipts/provenance, exact policy identities, settlement state, and revisions through the existing AIModels sidecar owner. Preserve outer envelope and legacy no-invented-history rules.

H6-C can be validated with deterministic in-memory tests before H6-D, but a build containing unsaved technology progress must not be represented as save/load complete. If owner requires production activation in the same H6-C delivery, then H6-D must be reordered before activation or explicitly included earlier within the existing H6-D task; do not silently expand H6-C's persistence scope.

## 12. Decisions requiring owner approval

1. **Production policy ownership and identity:** confirm H6-E will provide an exact stable allocation policy ID/version before H6-C activation. Confirm missing exact policy blocks the whole week, rather than silently retaining the old training-only route.
2. **Unassigned remainder:** may a valid policy leave work unassigned for later weeks, or must every eligible work unit be assigned to exactly one destination each week? The recommended default is that unassigned work remains available and is not consumed.
3. **No eligible destinations:** approve an explicit valid no-op policy result. Current result contracts require at least one decision.
4. **Objective policy unavailable:** confirm an objective is blocked and excluded before allocation, or require the full week to fail closed. Recommended: explicit Blocked state before allocation; if an Active objective becomes unresolvable inside the transaction, fail the whole week.
5. **Cancelled/invalidated objectives:** confirm committed technology work remains irrevocably attributed and is not refunded/reallocated. Recommended for exclusivity and auditability.
6. **Compute/work distinction:** approve contract clarification separating compute grant eligibility from work allocation quantity. No conversion rate will be assumed.
7. **Minimum-week behavior:** confirm that Phase 6's current compute-funded training-week counter continues to advance when the policy assigns zero employee work to training but the compute grant is available. Preserving existing behavior means it does; changing it would alter Phase 6 semantics.
8. **Technology evidence insufficiency:** confirm that policy “insufficient evidence” commits newly allocated work as accumulated objective evidence without changing technology state. Recommended so valid partial work is not discarded or reallocated.
9. **H6-D timing:** confirm H6-D follows H6-C immediately and precedes any claim of save/load-safe production activation, or reorder H6-D before H6-C activation while retaining the five task names.
10. **Baseline source:** identify the authoritative source for a complete project technology baseline at authorized aggregate creation. Legacy technology state must not be invented.

## 13. Risks, unresolved questions, and assumptions

- The H6-B manager budget currently includes only contributions tied to projects in `Training`; owner should confirm whether improvement-project objectives share only that project's newly accepted work, as currently modeled.
- A contribution may contain a remainder after training reaches its required work. Manager budget and ledger semantics must define whether eligible remainder is available for technology while the project remains active, and must stop offering it once project lineage closes.
- Current H4 evidence allocations cap a contribution within an aggregate, but the canonical global manager ledger must enforce the same cap across all objectives and project-state forks.
- Current objective completion evaluates accumulated allocations for that objective. The proposal assumes valid insufficient-evidence results retain allocated evidence for later evaluation; owner confirmation is requested above.
- Technology work allocated to a completed/cancelled/invalidated objective is not returned. This avoids replay but may have gameplay consequences.
- In-memory technology state without H6-D persistence will not survive reload. No source was changed to test this; the risk follows from current persistence ownership and the absence of technology state in the manager payload.
- Holding the manager lock during a pure policy evaluation is simple and serializable, but policy execution time and lock-order behavior should be tested. Evaluating outside the lock requires a comprehensive manager-state revision/CAS scheme.
- Existing lifecycle callback is post-week and deterministic; this proposal assumes the joint transaction replaces the registered training progression call at that boundary, not that another callback is added.
- No production allocation policy, balance value, technology conversion rule, or runtime behavior has been verified or introduced by this design-only task.

## 14. Conclusion

The three H6-C blockers are resolvable without changing Phase 6 work mathematics or reusing consumed-training evidence. The safe design is a manager-owned joint transaction that partitions only genuinely available work, creates distinct technology allocation provenance, stages both domains immutably, and publishes one coherent state. It is **not ready for implementation/activation until the owner approves the policy, remainder, evidence-insufficiency, compute/work, baseline, and H6-D sequencing decisions above**.

No H6 task is marked complete or changed by this proposal. H6-C implementation, H6-D persistence, H6-E production policy implementation, and runtime verification have not been performed.
