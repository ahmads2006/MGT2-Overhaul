# H6-C2-A7 — Joint Work Accounting Contract & Runtime Catalog Readiness

## Verdict

**READY WITH CONDITIONS**

The accounting and task-lifecycle rules can be specified without changing current Phase 6 behavior. However, the durable facts required for those rules do not fit the current v7 payload, and the production composition has no complete technology catalog or production technology definitions to inject. Joint progression is therefore **not ready for implementation or activation**.

No production code, tests, schemas, persistence formats, or runtime behavior were changed. No game launch, tests, or builds were performed. The catalog provider was deliberately not wired: an empty or incomplete catalog would not meet the stated restore-safety requirement.

## 1. Contribution conservation contract

For each new, task-bound accepted contribution `C`, the durable accounting projection is:

`AcceptedWork(C) = Phase6Consumed(C) + TechnologyCommitted(C) + ExplicitTerminalUnapplied(C) + Pending(C)`

All quantities are nonnegative decimals. Each committed/terminal amount is attributed once to exactly one category. The implementation must reject over-allocation, duplicate disposition identities, arithmetic overflow, and any candidate whose sum differs from accepted value.

### Derivation and authority

- **AcceptedWork:** the immutable `ContributionValue` on the task-bound contribution identified by `ContributionId`.
- **Phase6Consumed:** derived from the existing `TrainingContributionConsumption[ContributionId]` cumulative ledger. Missing entry means zero. It applies only to training contributions. Do not copy this value into another mutable counter.
- **TechnologyCommitted:** sum of durable, immutable technology-commit allocation facts for the contribution. Each fact must identify the operation, contribution, original task, destination objective/technology and amount. Evidence is not committed merely because it was offered or evaluated; publication of the technology progression and its durable commit fact must be one transaction.
- **ExplicitTerminalUnapplied:** sum of durable terminal-disposition facts for the contribution, each with a stable operation identity, terminal reason, originating task, and amount. This represents permanent unusability, not an ordinary pause or temporary lack of evidence.
- **Pending:** calculated, never independently mutated: `AcceptedWork - Phase6Consumed - TechnologyCommitted - ExplicitTerminalUnapplied`. A negative result is invalid.

For training contributions, Phase 6's cumulative ledger remains the sole consumption authority. A settlement view may expose the derived `Phase6Consumed` quantity, but must not persist a second independently mutable training-consumed total. For technology contributions, the Phase 6 term is zero.

Repeated processing with the same operation identity and fingerprint is a no-op. A repeated operation identity with different input is rejected. New dispositions must have unique stable IDs and cannot exceed the currently derived pending amount.

## 2. Record types and identity relationships

These are distinct records and must not be conflated:

| Record | Identity and provenance | Accounting role |
|---|---|---|
| Accepted task-bound employee work | `ContributionId` (nonempty GUID), unique `SourceEventId`, campaign/company, department/physical room, employee, date, value, skill snapshot, processor version, stable `TaskId`, `TaskRevisionAtAcceptance`, and typed destination | The accepted-value source for conservation. Immutable after acceptance. |
| Phase 6 compatibility contribution | Existing training contribution with the same `ContributionId`/`SourceEventId` as its task-bound training counterpart | Compatibility input for existing Phase 6 progression; it is not a second accepted amount. |
| Training-consumption fact | Existing cumulative ledger keyed by `ContributionId` | Sole authority for actual Phase 6 consumption. |
| Technology-commit allocation | Unique `AllocationId` and `OperationId`, `ContributionId`, original `TaskId`, objective/technology identity, committed amount, operation date, and policy identity/version | Durable technology committed amount. Must publish with corresponding technology state/evidence. |
| Terminal-unapplied disposition | Unique `DispositionId`/`OperationId`, `ContributionId`, original `TaskId`, amount, terminal reason, and task lifecycle revision at disposition | Durable permanently unused amount; no refund or transfer. |
| Unassigned room-owned work | Unique `RoomWorkId`, source event, campaign/company, room/department, employee, date, value, skill snapshot, processor version; **no TaskId** | A separate pending room-owned source. It is not a task contribution and cannot be consumed before explicit assignment. |
| Room-work assignment | Unique `AssignmentOperationId` and deterministic fingerprint, `RoomWorkId`, original room identity, target `TaskId` and assignment revision, and assigned date | One-time explicit transition from unassigned room work to task eligibility. Preserves source provenance; does not create an additional quantity of accepted work. |
| Legacy-unbound Phase 6 contribution | Existing compatibility record represented as `IsLegacyUnbound=true`, null `TaskId` and task revision | Remains outside task-bound conservation and keeps Phase 6-only behavior. Never infer a task ID. |

For room-work assignment, replay of the same operation/fingerprint returns the same result; reusing the operation ID with different room-work or task identity fails. A room-work record can be assigned at most once. Its immutable source room must equal the target task's room when assigned; no cross-room assignment is valid. Assignment must not silently rewrite the work's source identity. The assigned representation references the same `RoomWorkId` so it cannot be counted twice.

### Value production dependency

The current training processor computes contribution value using the specialization weights from a successfully routed active training task. It does not have a task-independent value algorithm for a room with no eligible task. Therefore an unassigned room-work record cannot be safely produced by simply omitting `TaskId`: before implementation, define a stable, destination-independent work-value/skill-snapshot algorithm and processor version. Do not borrow an arbitrary specialization's weights or invent a task identity.

## 3. Unassigned room-owned work contract

The future record is distinct from both task-bound contributions and legacy-unbound Phase 6 records:

- It has stable `RoomWorkId` and `SourceEventId`, campaign/company identity, physical type-2 room/department ID, employee ID, work date, positive work value, stable skill snapshot, and processor version.
- It has no task ID or task revision, including in its serialized form.
- It remains attached to its originating room for its entire life. No global pool and no automatic cross-room movement.
- While unassigned, it is ineligible for training/technology allocation and causes no consumption. Insufficient technology evidence similarly leaves eligible pending evidence for later weeks; evaluation without a successful committed progression is not consumption.
- It survives save/load until explicitly assigned or otherwise resolved under a separately defined disposition. Only an explicit assignment operation can bind it to a task.
- Assignment preserves the room-work identity and provenance, and is idempotent as above. It cannot change the room, company, campaign, employee, date, or source value.

The current v7 schema has no room-owned work or assignment-operation section. This requires new durable DTO data and therefore a schema version beyond v7. The record is specified here only; it is not implemented.

## 4. Task revision and lifecycle contract

### Pause and resume

- `TaskId` is stable because it is derived from the stable destination identity, not from the revision.
- New employee work may be accepted only against the currently active, eligible task and its current revision.
- Existing contribution provenance keeps its original `TaskRevisionAtAcceptance`. A later pause/resume revision does not erase, rewrite, or rebind it.
- Pending work remains attributed to the same task while paused. It is not consumed while the task is ineligible; if the same task is validly resumed, its pending work may again be considered under that same stable target identity. Eligibility must check task ID and exact stable target, not require equality to the current revision.

### Task replacement

When room R changes from task A to task B, A's accepted work remains bound to A. The existing assignment manager represents replacement by transitioning A to `Paused/ReplacedByPlayer` and activating B. A's pending work waits with A and is not refunded, moved to a pool, or offered to B. If A is later resumed in the same room and remains a valid target, its own pending work can again become eligible. New employee work binds to B only after B's activation and room validation have succeeded.

### Cancellation and invalidation

Cancellation does not refund or transfer work. Existing task contributions remain attributed to the cancelled task. Unconsumed work becomes a terminal-unapplied disposition, bounded by the derived pending amount, with the cancellation reason and stable operation identity. Project cancellation currently invalidates applicable tasks with `ProjectCancelled`, but no durable settlement operation is recorded.

Other invalidation reasons must be handled according to whether the task can ever resume. `DepartmentInvalidated` currently pauses a task and is therefore nonterminal. Permanent reasons such as project cancellation, target invalidation, stale source version, or unavailable objective may only terminally dispose pending work once the lifecycle owner has made that terminal decision. A temporary outage or missing weekly evidence is not terminal.

### Completion

Once task completion is durable, any remaining pending surplus becomes an explicit terminal-unapplied disposition with reason `TargetCompleted`. No automatic redirection to another task occurs. The Phase 6 amount already consumed remains counted only through the Phase 6 ledger.

### Representation limits

Current v7 task identity, current lifecycle state/reason, department binding, and revision can express stable identity and current eligibility. Typed task contributions preserve the revision at acceptance. These fields are sufficient to preserve the proposed pause/resume and task-replacement provenance without modifying old contribution revisions.

They do **not** contain transition history, transition operation IDs, transition dates, durable terminal dispositions, technology commit totals for task-bound contributions, or settlement idempotency records. Current `AIModelContributionSettlement` values are mutable runtime state and are not serialized. Thus cancellation/completion rules are definable, but not durably implemented by v7.

## 5. Technology catalog dependency analysis

### Existing catalog behavior

`AIModelTechnologyCatalog` is constructed from an `IAIModelSpecializationCatalog` and an `AIResearchCatalog`. It stores stable-ID definitions, filters definitions by applicable specialization, and validates:

- all applicable specialization IDs exist;
- required AI Research prerequisite IDs exist;
- technology dependencies exist, have a compatible maximum development level, and apply to the dependent definition's supported specializations;
- no self-dependency or dependency cycle exists.

The full-definition constructor validates a staged set, allowing dependencies to be registered together. `TryRegister` validates incrementally and requires dependencies to have been registered first. Catalog state is mutable after construction; there is no freeze or catalog-version/fingerprint contract.

`AIModelTechnologyRequirementEvaluator` takes a catalog instance and resolves requirements and dependencies from its definitions. `AIModelTechnologyStateSet.Create` validates every serialized technology ID/state/level against its catalog. V7 technology restore also requires a catalog, validates objectives and state sets against it, and rejects unavailable definitions rather than inventing fallback state.

### Production readiness

- `Plugin.Awake` creates the model specialization catalog using `AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault())`.
- No production code constructs `AIModelTechnologyCatalog`, calls its `TryRegister`, or supplies any `AIModelTechnologyDefinition`. The concrete technology definitions and registrations located by search are in tests, not in production composition.
- The current `AIModelManager` constructor supports an optional `Func<AIModelTechnologyCatalog>` provider. `TryStageLoad` invokes it before v7 deserialization, and a nonempty `TechnologyProjects` section is rejected if no provider/catalog is available. This strict failure behavior is correct and must remain.
- `Plugin` currently does not pass a provider. ModManager registers the `CampaignIdentityManager` first, constructs model dependencies, attaches the manager, registers systems, then initializes ModManager. The manager object exists before load callbacks, but a catalog must be complete before the first AIModels `TryStageLoad`, not created lazily after restoration.
- The v7 schema has no catalog version/fingerprint. Validation confirms referenced definitions exist and satisfy state constraints; it cannot prove that a supplied catalog is the complete, intended definition set. The mutable catalog can also change after restore.
- No production technology progression policy registry is composed either. Objective policy IDs/versions are persisted, but a catalog alone does not make later progression safe.

### Wiring decision and future safe path

Do **not** wire a new empty catalog. It would have no definitions, and the codebase has no authoritative production definition set to populate it. Wiring a provider before those prerequisites could either reject all real technology state or permit state against an unintended partial definition set. No code change is made.

Once authoritative definitions and progression policies exist, the narrow path is:

1. Construct one `AIResearchCatalog` and one `AIModelCatalog` from the real production definition sources.
2. Construct and fully validate one `AIModelTechnologyCatalog` from those exact specializations, research definitions, and authoritative technology definitions before registering/loading persisted systems.
3. Ensure the catalog is complete for the supported catalog version, then pass a provider returning that same catalog instance to `AIModelManager`.
4. Supply that same immutable/frozen catalog instance to technology state creation, requirement evaluation, and later progression. Add a stable catalog version/fingerprint to persisted technology state or another verifiable compatibility contract before claiming completeness across upgrades.
5. Keep restore failure explicit when a referenced technology, specialization, prerequisite, policy, or version is unavailable. Do not bypass v7 validation.

## 6. Schema v7 compatibility assessment

V7 already represents:

- typed task identities, current lifecycle state/reason/revision and department binding;
- task-bound contribution provenance including stable task revision at acceptance;
- explicit legacy-unbound wrappers without invented task IDs;
- technology projects, objectives, state sets, evidence allocations, and progression records;
- the Phase 6 cumulative training consumption ledger;
- embedded AI Studio state and the other existing model/project fields.

V7 does **not** represent:

- unassigned room-owned work and explicit room-to-task assignment operations;
- durable settlement/disposition facts for task-bound work;
- task-bound technology-commit allocation facts sufficient for the conservation equation;
- stable fingerprints for assignment/disposition/weekly accounting operations;
- an authoritative catalog version/fingerprint;
- task transition operation identity/history.

Existing technology progression allocations/records are not a substitute for the missing task-bound commitment facts: current evidence allocation is based on Phase 6 training contributions/consumption, and does not provide the general link and conservation semantics required for task-bound technology work.

### Is schema v8 required?

**Yes, before implementing the full requested durable contract.** At minimum v8 needs:

1. `RoomOwnedWork`: stable room-work identity, original room and source provenance, measured value/skills/processor version, and assignment status represented without a fabricated task ID.
2. `RoomWorkAssignments`: stable operation ID/fingerprint and immutable link from a room-work ID to one same-room task identity/revision.
3. Append-only task-work disposition facts: technology committed allocations and explicit terminal-unapplied dispositions, with stable operation/allocation IDs, contribution/task/destination identity, amount, date, and reason/policy references.
4. A durable idempotency/weekly operation record sufficient to reject replay with changed input. It must not duplicate the Phase 6 consumed total.
5. A technology catalog compatibility version/fingerprint (or equivalent validated compatibility token) for nonempty technology state.
6. A per-contribution accounting-baseline status for pre-v8 task-bound records whose historical terminal or technology dispositions cannot be proven from v7 data.

No separately persisted `PendingWork` or training-consumed counter is required: pending is calculated from accepted value, the authoritative Phase 6 ledger, and durable technology/terminal facts.

### v7-to-v8 migration

Migration must be deterministic and additive:

- Copy every v7 model, project, assignment, contribution, consumption-ledger, compute-capacity, processed-week, task, technology, and AI Studio field unchanged.
- Initialize room-owned work and room-work assignment operations empty. Do not manufacture room work or task IDs.
- Preserve `IsLegacyUnbound`, null task IDs/revisions, and Phase 6-only behavior exactly.
- For existing task-bound training contributions, derive Phase 6 consumed work only from the v7 cumulative ledger. Do not persist a duplicate consumed total.
- Do not infer prior task-bound technology commits from v7 technology evidence or project progression records. Their existing linkage is not equivalent to the new task-bound commit contract.
- V7 did not persist settlement/disposition facts. For every pre-v8 task-bound contribution whose complete historical technology-commit and terminal-disposition totals cannot be established from exact, validated durable sources, persist an unresolved accounting-baseline marker keyed by `ContributionId` and retain its provenance. Do not silently call the unknown amount pending or terminal. Existing save/load compatibility should be preserved; v8 migration must not discard the contribution. Joint processing must reject or exclude an unresolved contribution until an explicit compatibility/reconciliation rule resolves it.
- Newly accepted v8 task-bound contributions start with zero technology committed and zero terminal-unapplied amounts; pending is derived. Any v7 unresolved records require an explicit compatibility policy before joint processing can consume them.

The catalog compatibility token cannot be backfilled by guessing. If v7 contains nonempty technology state, the migration/restoration path must continue to require a real compatible catalog. Missing definitions remain a strict rejection/preservation condition.

## 7. Remaining blockers for joint weekly progression

1. **Production definitions:** no authoritative technology definition registry or complete catalog exists in production. No catalog provider can be wired safely now.
2. **Policy readiness:** no runtime progression policy registry is composed. Persisted policy IDs/versions cannot be executed merely by loading the catalog.
3. **Value basis for unassigned work:** the existing amount is specialization/task-weighted; there is no task-independent room-work value algorithm.
4. **Schema v8 durable facts:** v7 cannot persist room-owned work, assignments, task-bound technology commitments, terminal dispositions, or accounting operation fingerprints.
5. **Migration baseline:** v7 did not persist settlements. Existing pre-v8 contribution facts with unknown prior dispositions must be preserved and kept out of joint accounting until explicitly reconciled.
6. **Single commit boundary:** Phase 6, technology progression, terminal disposition, allocation records, and joint-week identity still lack one staged atomic publication boundary.
7. **SaveManager boundary:** H6-D2 documents that a per-SaveKey capture failure can be caught while SaveManager continues writing other keys. This task must not claim stronger global durability or change SaveManager.

## 8. Recommended smallest implementation sequence

1. **Resolve catalog source and lifecycle:** specify/register authoritative production technology definitions and policies, build/validate the complete catalog before AIModels load, define catalog fingerprint/version and immutability, then add a focused provider composition test. Do not activate progression.
2. **Specify unassigned value measurement:** define a stable task-independent room-work value and skill snapshot/processor-version contract. Do not infer weights from a future task.
3. **Implement v8 DTO/migration as a separate persistence task:** preserve all v7 content, legacy-unbound behavior, unresolved historical accounting, and AI Studio state; add room-owned work, explicit assignments, disposition/commit facts, and operation identity without adding redundant counters.
4. **Implement task lifecycle settlement contract:** terminalize only permanent cancellation/completion/invalidation; keep pause/replacement pending and task-bound; test replay and conservation.
5. **Implement the joint candidate and atomic manager publication:** only after catalog, migration, and durable accounting are complete. Preserve Phase 6 ledger authority and keep weekly dispatch unchanged until the transaction owns every state it updates.
6. **Enable technology intake/weekly activation last**, in a separately scoped task after tests prove room isolation, conservation, idempotency, persistence, and failure atomicity.

## 9. Required tests for subsequent tasks

### Catalog composition and restore

- Production catalog construction uses the exact authoritative definition set; duplicate, missing, invalid specialization/research/dependency references and cycles fail startup/configuration visibly.
- Catalog is complete/frozen before AIModels restore and the exact instance is reused for state creation, requirement evaluation, and progression.
- Empty, incomplete, changed-version, or missing-reference catalog rejects nonempty persisted technology state without partial publication; active state and rejected payload remain intact.
- Missing policy ID/version fails technology evaluation before publication.

### Work records and lifecycle

- Unique `RoomWorkId`/source identities; room/campaign/company/employee/date/value/skill provenance round-trips; serialization contains no task ID for unassigned work.
- Unassigned work cannot be consumed; insufficient technology evidence remains pending across weeks.
- Explicit same-room assignment preserves source provenance, is idempotent for identical operation/fingerprint, rejects changed-input replay, and cannot be applied twice or across rooms.
- Pause/resume retains the stable TaskId and original accepted revision while permitting only currently eligible new intake.
- Replacing A with B preserves A-bound pending work and sends new work to B only after B is active; no automatic transfer.
- Cancellation, permanent invalidation, and completion create exactly bounded terminal dispositions; pause, replacement, department invalidation, and missing evidence do not.
- Conservation property tests assert nonnegativity, no overlap, exact sums, and no mutation on duplicate/rejected operations.
- Legacy-unbound records remain taskless and outside settlement under all v7/v8 round trips.

### Persistence, transaction, and replay

- v7-to-v8 round-trip/migration preserves all model, Phase 6, task, technology, and AI Studio state; migration is deterministic.
- Existing Phase 6 consumed amounts are read only from the cumulative ledger and no second mutable consumed total exists.
- V7 unknown pre-contract task accounting remains preserved and blocks joint consumption where facts cannot be established.
- Technology committed facts, terminal facts, assignments, fingerprints, and joint operation identity serialize deterministically and restore idempotently.
- Injected failures during catalog resolution, policy evaluation, arithmetic, staging, revalidation, publication, and serialization leave active state unchanged.
- Repeated same-week/same-operation input does not change totals; reusing an identity with changed input rejects.
- Regression tests prove no change to Phase 6 ordering, compute capacity, consumption, weekly dispatch ordering, or vanilla save format.

## Files changed and verification

- Created: `docs/reports/H6-C2-A7-Work-Accounting-Contract-and-Catalog-Readiness.md`
- No production code, tests, schemas, or runtime wiring changed.
- No builds/tests run because this remains a read-only contract/readiness report.

## Scope confirmation

No joint weekly progression, callback ordering, Phase 6 consumption, technology intake, technology evidence processing, objective activation, work pooling, compute-capacity behavior, SaveManager behavior, SaveKey ownership, or vanilla save format was changed.
