# Phase 7D-H6-C2 — Room-Owned Atomic Weekly Progression Design

**Status:** Architecture reassessment and design only.  
**Runtime, persistence, migration, and Phase 5/6 behavior:** Not changed.  
**In-game verification:** Not performed.

## 1. Executive conclusion

The approved room-owned gameplay model removes the need for a production policy that divides company-wide employee work between training and technology. Each verified AI Research Department room is the work source and the player-selected active task is the exclusive destination. A room's work is routed directly to its task; it is never offered to another room or task.

The previous H6-C2 blocker “no approved/resolvable production allocation policy” is therefore **not applicable** to this design. A global automatic allocation policy, ratio, priority, rotation, or shared work pool must not be added. H6-B's generic company-scoped allocation ledger and policy abstraction should not be the authority for choosing destinations in this design.

However, current source does **not** yet safely support room-owned weekly processing:

1. Accepted training contributions have room/department, project, model, campaign, company and employee provenance, but do not store the exact typed task ID or task revision that was active at acceptance.
2. The current intake processor accepts only training tasks. The typed H6-E router can identify a technology task, but the training processor explicitly rejects it; there is no technology employee-work intake contract.
3. Current weekly training processing consumes project contributions without checking the task binding that existed when they were accepted. It could not implement the required pause/reassignment boundary safely.
4. Task assignments and technology state remain in-memory and are not represented in the current AIModels persisted payload. Safe save/load replay protection requires H6-D.
5. Phase 6 compute capacity is a separate, existing training constraint, currently processed in stable project-ID order. It does not merge work, but its company-level gating can affect which training tasks progress; see the unresolved decision in §9.

Thus, H6-C2 remains blocked, but for room/task provenance, technology intake, settlement, and persistence—not for a central allocation policy.

## 2. Source audit

### Source files inspected

- `Systems/AIModels/AIModelManager.cs`
- `Systems/AIModels/AIModelDepartmentAssignmentManager.cs`
- `Systems/AIModels/AIModelTaskAssignment.cs`
- `Systems/AIModels/AIModelDepartmentTaskRouting.cs`
- `Systems/AIModels/AIModelDepartmentTaskWorkRouter.cs`
- `Systems/AIModels/AIModelTrainingWorkRouter.cs`
- `Systems/AIModels/AIModelTrainingContribution.cs`
- `Systems/AIModels/AIModelTrainingContributionProcessor.cs`
- `Systems/AIModels/AIModelTrainingProgressionProcessor.cs`
- `Systems/AIModels/AIModelWorkBudget.cs`
- `Systems/AIModels/AIModelAutomaticWorkAllocation.cs`
- `Systems/AIModels/AIModelProjectTechnologyState.cs`
- `Systems/AIModels/AIModelTechnologyEvidence.cs`
- `Systems/AIModels/AIModelTechnologyEvidenceAllocation.cs`
- `Systems/AIModels/AIModelTechnologyProgressionPolicy.cs`
- `Systems/AIModels/AIModelManagerPersistence.cs`
- `Systems/AIModels/CampaignIdentityManager.cs`
- `Systems/AIResearch/Departments/AIResearchDepartmentManager.cs`
- `Systems/AIResearch/Departments/AIResearchDepartmentRecord.cs`
- `Plugin.cs`

### Reports inspected

- `PHASE-7D-H6-A-Authoritative-Evidence-Automatic-Allocation.md`
- `PHASE-7D-H6-B-Manager-Owned-Budget-Objective-Lifecycle.md`
- `PHASE-7D-H6-C-Atomic-Joint-Weekly-Progression.md`
- `PHASE-7D-H6-C-Architecture-Resolution-Proposal.md`
- `PHASE-7D-H6-C1-Manager-Owned-Task-Technology-Foundation.md`
- `PHASE-7D-H6-E-Production-Automatic-Work-Allocation-Policy.md`
- `PHASE-7D-H6-E-Department-Bound-Work-Routing.md`

### Verified current contracts

- Department identity is keyed by the AI Research Department's physical `RoomId`, verified against the live room type and department kind/schema. This ID currently serves as `DepartmentId` in task routing and accepted training contributions.
- Each task has a stable typed identity (`TaskId`, task type, campaign/company, project, model, specialization, source-version identity, and optional objective ID) plus a current lifecycle state, department binding, and revision.
- The canonical assignment manager enforces at most one active task per department and at most one active department binding per task. Pausing/replacing/resuming transitions task state and increments its revision; historical revisions are not retained as a task-history collection.
- H6-E resolves a department's active task and revalidates the task ID/revision at training-contribution append time.
- `AIModelTrainingContribution` persists `DepartmentId`, `EmployeeId`, campaign/company, training project, model, specialization, source version, date, skill snapshot, contribution value, source event ID, and processor version. It does **not** persist `TaskId`, task revision, or typed destination.
- The training contribution processor computes the existing weighted employee-skill value and rejects an active `TechnologyDevelopment` task before contribution creation.
- `AIModelManager.ProcessTrainingWeek` processes training projects, then accepts contributions by project/date; it does not revalidate the task active at intake or the contribution's original task revision. It stages training state and the week marker under the manager lock.
- `AIModelTechnologyEvidence.TryCreateFromConsumedContribution` represents already-consumed training work. It must not be used as evidence for room-generated technology work.
- `AIModelManagerPersistence` is state version 6. It serializes legacy department-to-project assignments, training contributions and training consumption, but not the complete typed task registry, technology registry, task-bound contribution provenance, room work settlement, or task revision history. `CampaignIdentityManager` remains the sole AIModels SaveKey owner.
- The plugin registers one `AIModelTrainingProgressionProcessor`. There is no technology employee-work intake or independent technology weekly callback.

## 3. Updated room-owned data flow

The source of work is the room, not a company-wide budget:

1. At employee-work intake, resolve the employee's currently assigned physical department room and validate that it is the live AI Research Department registered for that room ID.
2. Resolve that room's one Active typed task from `AIModelDepartmentAssignmentManager`.
3. Calculate the employee's contribution with the existing accepted employee skill/contribution mechanics.
4. Under the manager's ownership/lock boundary, accept an immutable contribution bound to the exact room ID, task ID, task revision, destination type and destination identity, campaign/company, employee, date, value and source-event identity.
5. At the existing weekly callback, settle each pending contribution only against its bound task. No other task or room receives it.
6. Publish training and technology candidates, contribution settlement records, task-owned progress and the weekly marker together.

No phase creates an offer list spanning rooms. The weekly transaction may batch independent room/task candidates for one atomic commit, but batching is only a transaction boundary: it must not pool, compare, split, or redistribute their work.

### Example with three rooms

| Room | Accepted work source | Active task | Permitted destination |
|---|---:|---|---|
| Room A (`RoomId 11`) | A's employees generate 100 units | ModelTraining → Model 1 project | Only Model 1's exact training task |
| Room B (`RoomId 22`) | B's employees generate 70 units | TechnologyDevelopment → Objective 1 | Only Objective 1 |
| Room C (`RoomId 33`) | C's employees generate 50 units | ModelTraining → Model 2 project | Only Model 2's exact training task |

These are three independently attributable streams: `(11, task A, 100)`, `(22, task B, 70)`, `(33, task C, 50)`. They are not summed into a 220-unit company pool. Room B's 70 technology units cannot be consumed by Model 1 or Model 2; Room A or C's unused units cannot be moved to another room. If a room has no valid active task, it accepts no task work.

## 4. Contribution provenance and accounting

### Required immutable accepted-contribution identity

The existing contribution fields cover much of the source lineage, but a future room-owned contract must additionally bind:

- Stable physical room/department ID and verified department identity (room ID plus current physical kind/schema validation at acceptance).
- Exact typed `TaskId`, task type, and task revision observed and revalidated at append.
- Exact task target: project, model, specialization, source-version number/ID, and objective ID for technology tasks.
- Campaign/company, employee, contribution date, immutable contribution ID, source-event ID, and contribution value.

The source event's current ID already includes campaign/company, date, department ID and employee ID and acts as an intake duplicate key. It does not include task ID/revision. The contribution's own immutable ID must remain the primary settlement identity; the source-event key must continue to prevent repeat intake for that room/employee/week.

The task revision is an **acceptance-time provenance value**, not a requirement that the task still have that exact current revision when the weekly callback runs. Pause/resume necessarily advances the current revision. Weekly settlement must verify that the accepted record was manager-issued for the exact task/room binding when accepted, and that its exact target lineage remains valid; it must never reinterpret the old record as work for a new binding.

### Per-contribution work states

Track the following concepts distinctly for each room-originated work record:

- **Calculated/generated work:** value calculated by employee contribution mechanics before manager acceptance. Rejected intake is not accepted work and must not enter the manager's settlement ledger.
- **Accepted task-specific work:** immutable manager-owned value bound to exactly one room and one typed task destination.
- **Pending weekly work:** accepted value not yet settled; it remains attached to its original task and room provenance.
- **Training-consumed work:** amount actually applied through Phase 6 training calculations and recorded against that exact contribution/task.
- **Technology-committed work:** amount committed to the exact objective by the joint transaction, with distinct manager-issued technology allocation evidence.
- **Processed/replay-protected work:** settled portions identified by contribution ID and transaction/week identity, so retries cannot apply them a second time.

For each accepted contribution, conservation is local to that contribution, not global:

`AcceptedWork = PendingWork + TrainingConsumedWork + TechnologyCommittedWork + OtherExplicitlySettledWork`

`OtherExplicitlySettledWork` must only be used for an explicit, immutable outcome such as an unapplicable remainder after its exact task has completed or been invalidated; it must not conceal a transfer or deletion. `InFlightReservedWork` may be a transient candidate during the manager-owned transaction. Since the transaction publishes atomically, aborted candidates return to pending without becoming durable reservations.

For a training task, the only nonzero destination category is training consumption. For a technology task, the only nonzero destination category is technology commitment. The representation should enforce the type invariant rather than allow a single contribution to fund both destination types.

## 5. Pause, resume, replacement, and settlement

### New intake

- Only a currently Active task in the verified employee room may accept new contributions.
- Paused, completed, invalidated, missing, stale or foreign tasks reject intake.
- Replacing a task pauses the old task and activates the replacement in that room; it does not change the old task's target or erase progress.
- A task may be active in only one room. Resume in another room changes the active binding/revision; intake thereafter records the new room ID and current revision.

### Accepted work pending at a pause

Recommended settlement rule: **keep already-accepted work attached to its original task and settle it exactly once to that task, even if the task was paused or resumed in another room before the weekly callback.** This is historical room output, not new work for a paused task. It may advance the same task's accumulated progress; it may never be credited to the replacement task or treated as output from the new room.

This interpretation preserves the approved statement that paused tasks retain valid historical work attribution while ensuring the resumed room's future contributions have new room/task-revision provenance. If the owner intended that pending pre-pause contributions must not advance after the task is paused, they should be retained as explicitly unspent/stranded historical records instead; the system must not silently discard or redirect them. The implementation should confirm this settlement choice before coding because it affects gameplay.

### Duplicate prevention and invalid targets

- Each accepted contribution ID has a settlement receipt with committed amount and transaction/week identity; partial consumption subtracts only the amount already settled.
- Resuming a task does not reset contribution settlement receipts, consumed totals, or task progress.
- Old room contributions remain keyed to their original task and cannot be selected by a different project/task's weekly scan.
- If an exact target is completed, cancelled, invalidated, or source lineage becomes stale before settlement, do not advance another target. Retain the immutable historical contribution and record an explicit terminal/unapplied outcome; do not make its value available to another room.
- If the task is merely Paused or active in another room, pending old contributions remain attributable to it under the recommended settlement rule above.

## 6. Independent training and technology progression

### Training room

For a room whose bound task type is `ModelTraining`, apply only contributions whose stored task ID/revision-at-acceptance, room, project/model/source identity and campaign/company match the exact task. Preserve Phase 6 employee-value calculation, contribution ordering, compute gating, minimum-week semantics, project transitions, evaluation, release and receipt meaning. Add the task-bound eligibility/settlement gate around those calculations rather than deriving new contribution values.

### Technology room

For a room whose bound task type is `TechnologyDevelopment`, intake must accept an immutable technology-task work record using the established employee contribution calculation, but it must not pass through the training-only processor or be converted into H6-A training receipts. The weekly transaction must produce distinct immutable evidence from the exact room contribution and commit it to that exact objective. Objective policy evaluation and technology state transition are staged in the same transaction. Evidence may accumulate across weeks; cancellation preserves prior committed history but accepts no new work.

Technology and training rooms are separate destinations because task assignment already determines each contribution's type. There is no decision point at which a policy selects between them. The joint manager operation exists to make publication of all room results atomic, not to centrally allocate their work.

## 7. Atomic weekly transaction and lifecycle integration

Use the existing manager-owned weekly lifecycle and `AIModelManager` lock. Keep exactly one registered weekly processor; replace its call to the training-only mutation with one joint manager operation only when the full implementation is ready. Do not call training first and technology second, add a second callback, or retain the old training-only path as a failure fallback.

Proposed transaction:

1. Resolve campaign/company and construct the canonical week identity; reject duplicate/stale weeks.
2. Acquire the existing manager transaction lock.
3. Snapshot immutable accepted room contributions, exact task bindings/revisions, training projects/models, technology project/objective states, contribution settlement ledgers, compute capacity input, policy identities and all relevant revisions.
4. Validate every pending record's exact source room, accepted task identity/revision provenance, target ownership, task type, model/project/source lineage and duplicate state. No cross-room or cross-task assignment is permitted.
5. Partition only by already-bound destination type and exact task. This is classification, not balancing.
6. Stage each training task using unchanged Phase 6 work/compute/minimum-week/evaluation rules, with eligible contribution amounts limited to its own pending room-bound work.
7. Stage each technology objective from only its own room-bound technology contributions, creating distinct technology work evidence and applying its exact progression policy.
8. Stage per-contribution settlement records, task/project/objective candidates, history and the single weekly marker. Check exact conservation for every accepted record.
9. Revalidate manager revisions, live room identities, campaign/company, task lifecycle/binding history, exact target identities and all captured policy versions.
10. Publish all candidates and the marker in one manager commit section. On any failure, publish none; all accepted work stays pending and retryable.

The current training processor does publish its training candidates together under the manager lock, but it processes every active training project and directly consumes project contributions without the typed task eligibility test. It is not safe to extend by merely adding technology after the existing call. The exact accepted contribution must be selected by its manager-issued task provenance and only the joint transaction may mark settlement.

### Compute capacity caveat

Compute capacity is not employee work and must never be compared or converted to contribution units. Existing Phase 6 code applies compute capacity globally across training projects in stable project-ID order; technology progression currently has no corresponding training-compute consumption. Keeping that behavior preserves Phase 6 semantics, but it means compute capacity may still gate training tasks independently of room-generated work. It does not permit employee work to move between rooms. See §9 for the remaining compatibility decision before implementation.

## 8. Persistence requirements and compatibility

No persistence changes were made. To restore room-owned processing safely, H6-D must define and persist at least:

1. **Room identity and bindings:** AI Research Department room ID, verified room kind/type/schema, active typed task binding, and invalidation/move handling. Physical room IDs are reused as department IDs today; if the game can reuse IDs across room lifetimes, persist a generation/identity token or invalidate all bound tasks and pending work before reuse.
2. **Task identity/lifecycle:** exact typed task target, campaign/company, project/model/specialization/source lineage/objective, task ID, lifecycle state/reason, current revision, active room ID, and sufficient lifecycle/binding history to validate acceptance-time revisions after pause/resume.
3. **Task progress:** model training progress/weeks and technology objective accumulated state, progression records and historical evidence.
4. **Accepted work provenance:** contribution ID, room/department ID, employee, exact task ID/type/revision, exact destination target, campaign/company, source lineage, date/value, skills/processor version and source-event duplicate key. Technology contributions need their own validated serialization contract.
5. **Settlement and replay protection:** per-contribution pending/consumed/committed amounts, immutable training receipts and distinct technology commitment records, transaction/week identity, operation IDs/fingerprints and monotonic revisions. This allows partial work and safe retry without replay after reload.
6. **Weekly marker:** campaign/company/week identity published only with the joint state commit.

`CampaignIdentityManager` remains the sole owner of the AIModels SaveKey. Do not introduce a second save owner or store these records in unrelated sidecars.

### Legacy migration considerations

- Existing v1-v6 training contributions have no task ID/revision. Their `DepartmentId` and project identify source and target candidates, but do not prove which task revision was Active at acceptance. A migration must not fabricate exact task provenance from the *current* assignment.
- Safe options for those records require an explicit compatibility decision: (a) migrate as legacy training-only work with a clearly versioned one-time settlement rule that validates the historical project/department relationship as far as the old data permits, or (b) preserve them as legacy-unbound and do not consume them through the new room-task path. Do not silently drop, duplicate, or redirect their value.
- Current save payload's `Assignments` are a legacy department-to-project map; the full typed task lifecycle, paused tasks, technology objectives and ledger are not restored by it. Migration must preserve existing training state while explicitly treating absent technology/task history as unknown, not as evidence of empty historical activity.
- Save migration must be atomic: malformed or conflicting room/task/contribution bindings reject or quarantine the affected state according to the agreed migration policy; never restore one side of a task/work binding without the other.

## 9. Risks and unresolved decisions

1. **Pre-pause pending settlement:** This design recommends settling already-accepted contributions once to the same task, even if paused/resumed before the callback. Confirm whether that is the intended reading of “only the new room's future employee contributions may advance it.” The alternative is to retain those pending values as explicitly unspent history without applying them.
2. **Legacy contribution migration:** Historical contributions cannot prove task ID/revision. Owner must choose a one-time legacy training settlement rule or retain them unbound; no safe exact reconstruction exists in current data.
3. **Compute capacity across rooms:** Preserve the existing shared compute cap and deterministic training-project ordering to maintain Phase 6 semantics, or approve a separate compute policy if gameplay requires room-independent compute. Do not conflate this with employee work or silently change the current compute contract.
4. **Contribution/task revision history:** Current task manager retains only the latest assignment revision. The design needs durable manager-issued acceptance provenance and validation semantics across lifecycle transitions; a full event log may not be needed if immutable accepted records are sufficient, but that contract must be specified and tested.
5. **Technology intake/progression:** The current employee intake is training-only. Technology needs a parallel typed record path or a generalized immutable task-work contract, and distinct technology evidence/progression integration; it must not reuse consumed training receipts.
6. **Task completion with pending remainder:** Define an explicit terminal settlement outcome for accepted work exceeding remaining task need. It cannot transfer to another room/task; history and accounting must remain intact.
7. **Atomicity versus save timing:** In-memory weekly atomic publication prevents partial manager updates, but durable save/load replay protection depends on H6-D persisting the marker and all settlement state coherently.

## 10. Recommended implementation sequence for the next task

1. Obtain owner decisions for pending pre-pause settlement, legacy contribution migration, compute-capacity compatibility, and completed-task remainder.
2. Define immutable task-bound contribution and settlement contracts: exact room/task provenance, typed destination, partial settlement receipt, idempotency key and conservation validation. Preserve the existing Phase 6 contribution calculation/versioning.
3. Extend manager intake so training and technology work are accepted only against the exact Active task in the verified room; technology intake must remain distinct from H6-A consumed-training evidence.
4. Add focused tests for room isolation, task/revision binding, task replacement, pause/resume across rooms, no double settlement, legacy records, technology contribution identity, and invalidated targets before integrating weekly mutation.
5. Refactor the existing manager weekly staging path—not add another callback—so training and technology use task-bound pending records and share one candidate/commit boundary. Keep the existing callback registered once and remove the training-only mutation route when the joint route is enabled; no fallback.
6. Stage and validate all room/task state and contribution settlement receipts under the manager lock, then publish the whole week atomically. Add fault-injection tests at each stage and conservation assertions per contribution.
7. Implement H6-D persistence/migration for room/task/contribution/settlement/marker state under the existing AIModels SaveKey owner before production activation across save/load.
8. Run focused tests, the full `TestRunner`, and Release builds for both projects; then perform separate in-game verification only if explicitly in scope.

## 11. Validation and scope confirmation

This task was an architecture reassessment only. No tests or builds were run because no source, test, project or persistence files were changed. No runtime source, persistence schema, migration, Phase 5/6 code, vanilla research behavior, or plugin registration was modified. H6-C2 implementation and H6-D remain unstarted.
