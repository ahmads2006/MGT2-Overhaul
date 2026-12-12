# Phase 7D-H6 Department-Assignment Architecture Reassessment

**Purpose:** Design-only reassessment of H6-E, H6-C, and H6-D against the owner-approved independent department workflow.  
**Status:** For owner review.  
**Source, tests, projects, persistence schemas, and runtime behavior:** Not modified.  
**Builds/tests/runtime:** Not executed.

> **Authoritative owner-decision update (2026-11-05):** Section 15 incorporates the final approved assignment, vanilla-research, and pause/resume rules and supersedes any conflicting earlier proposal in this report. In particular, vanilla research is outside AI-assignment exclusivity; stopping/replacing an AI assignment pauses it rather than cancelling or deleting its progress; and an exact assignment may be active for only one department at a time. This report remains design-only.

## 1. Executive summary

The approved workflow replaces the proposed global training-versus-technology allocator with a simpler, department-scoped rule:

- Each verified AI Research Department has at most one active assignment.
- That assignment identifies exactly one training project or technology objective, and that exact task may be actively bound to only one department.
- Employees in that department produce work only for that selected destination.
- Different departments can work independently on different tasks, including different destination types.
- Stopping or replacing an assignment pauses its exact task, preserves progress, and releases the department. Another eligible department may explicitly resume that task. No assignment is selected automatically.
- Vanilla research-node selections remain unchanged and outside this AI-system assignment rule.

This removes the need for a production policy that decides how to divide a shared work pool between training and technology. Destination selection is made explicitly by player assignment; work routing is a deterministic lookup of the department's active typed assignment. H6-C still needs one atomic weekly transaction for training and technology progression, but it no longer needs a global allocation-balancing stage.

There are important integration gaps (the vanilla-research question noted in the original assessment is now resolved by Section 15):

1. `AIModelDepartmentAssignmentManager` already maps one department to one training project, permits many departments to share a project, and replacement assignment overwrites that department's old project. It has no technology destination type or assignment lifecycle record.
2. `AIResearchDepartmentSelectionManager` separately maps each department to a vanilla research node. The owner has explicitly exempted vanilla research, so this independent selection may coexist with an AI-system assignment and must not be changed or incorporated into AI assignment exclusivity.
3. AI model contribution records already capture department and training-project IDs, but the weekly model progression aggregates by training project and consumes contribution records by project. Technology work needs equivalent manager-authoritative department and objective provenance; H6-A consumed-training receipts are not suitable.
4. Current model compute capacity is company-wide and projects are processed in stable project-ID order. This can defer some model projects when capacity is insufficient. It is an existing Phase 6 compute constraint, distinct from department assignment and employee work routing.

The recommended architecture is a **typed, manager-validated research department assignment** with one active task per department and one active department per exact task; contribution records bind work to the exact task and originating binding; and `AIModelManager` remains the weekly transaction coordinator for its model/technology state. The original H6-E balancing policy is unnecessary. Under the owner's final decisions, H6-E is re-scoped within the existing five task names to define/register typed assignment-to-destination routing, not allocate a global work budget. H6-C should stage all manager state under one commit point, and H6-D should persist assignment state through existing persistence owners without adding a SaveKey.

## 2. Existing architecture inspected

### 2.1 AI model department assignments

- `Systems/AIModels/AIModelDepartmentAssignmentManager.cs`
- `Systems/AIModels/AIModelManager.cs`
- `Systems/AIModels/AIModelTrainingWorkRouter.cs`
- `Systems/AIModels/AIModelTrainingContribution.cs`
- `Systems/AIModels/AIModelTrainingContributionProcessor.cs`
- `Systems/AIModels/AIModelTrainingProgressionProcessor.cs`
- `Systems/AIModels/AIModelManagerPersistence.cs`

Verified facts:

- `AIModelManager` constructs and owns an `AIModelDepartmentAssignmentManager`.
- The current assignment map is `Dictionary<int, string>`: department room ID to training project ID.
- `TryAssign` resolves the live department identity and verifies the owned active project. Assigning a different project to the same department replaces the previous mapping. Multiple departments can map to one project.
- `TryRemoveAssignment` deletes the active mapping. There is no assignment ID, type, status history, revision, or cancellation record.
- Project cancellation and successful training completion remove assignments for that project. This makes departments available; there is no automatic project switch.
- `TryStartProjectTraining` requires at least one department assigned to that project.
- The model work router reads the department's assigned project, validates the live department, employee assignment, project/model ownership, and model specialization.
- `AIModelTrainingContribution` records a `DepartmentId`, `TrainingProjectId`, model/source version/specialization, date, and contribution value. Acceptance revalidates that the department remains assigned to that training project.
- Weekly training progression is by project: it validates active project/model identity, applies the existing company compute capacity in stable project order, then consumes matching contribution work in deterministic contribution order. It does not allocate work among departments, since all contributions for a project share that project destination.
- A contribution accepted under one department/project assignment is immutable. Reassignment does not rewrite its project ID. The weekly transaction currently does not re-check the department's current assignment when consuming a previously accepted contribution.

### 2.2 Research-department identity and Phase 5 selection

- `Systems/AIResearch/Departments/AIResearchDepartmentManager.cs`
- `Systems/AIResearch/Departments/AIResearchDepartmentRecord.cs`
- `Systems/AIResearch/Departments/AIResearchDepartmentSaveData.cs`
- `Systems/AIResearch/Departments/AIResearchDepartmentSelectionManager.cs`
- `Systems/AIResearch/Work/AIResearchWorkService.cs`
- `Systems/AIResearch/Work/AIResearchProgressProcessor.cs`
- `Patches/AIResearch/AIResearchWorkPatches.cs`
- `Patches/AIResearch/AIResearchDepartmentDemolitionPatch.cs`

Verified facts:

- The department manager validates AI Research Department room identity and live room type; department IDs are room IDs.
- Department identity records persist under the `AIResearchDepartments` SaveKey. Invalidated/deleted department identities emit an event; AI model assignments and vanilla research selections subscribe and remove state for that department.
- Phase 5 vanilla research selection is a separate `Dictionary<int, string>` (department ID to research-node ID), persisted under `AIResearchDepartmentSelections`.
- Phase 5 employee work routing reads the selected node for the department, validates the active employee/department assignment, and applies research work to that node. This selection can coexist in memory with the AI-model project assignment map.
- The current implementation does not have one shared typed assignment record that arbitrates between vanilla research, AI-model training, and H4 technology objectives.

### 2.3 AI Studio assignments

- `Systems/AIModels/AIStudioAssignmentManager.cs`
- `Systems/AIModels/AIStudioModelAssignment.cs`
- `Systems/AIModels/AIStudioRuntimeComposition.cs`
- `Systems/AIModels/CampaignIdentityManager.cs`

AI Studio assignments are a separate workflow: they associate a vanilla game project/work category with a model version, specialization, and revision, keyed by campaign/company/game and category. They do not assign AI Research Departments or route employee work by department. The manager has its own validator, immutable assignment model, and restoration behavior. Its contracts should **not** be reused as department assignment contracts; only generic immutable/validation patterns may be reused.

### 2.4 Persistence and runtime composition

- `Systems/AIModels/CampaignIdentityManager.cs`
- `Systems/AIModels/AIModelManagerPersistence.cs`
- `Systems/AIResearch/Departments/AIResearchDepartmentManager.cs`
- `Systems/AIResearch/Departments/AIResearchDepartmentSelectionManager.cs`
- `Plugin.cs`
- `Core/ModManager.cs`
- `Core/Lifecycle/GameLifecycleCoordinator.cs`
- `Patches/Lifecycle/TimeProgressionPatch.cs`

Verified facts:

- `CampaignIdentityManager` is the sole `AIModels` SaveKey owner. The AIModels payload has its own inner state version and already persists model projects, department-to-training-project mappings, training contributions, consumption history, weekly identity, and AI Studio payload.
- AI Research department identities and vanilla department selections are separately persisted by their owning systems under their existing SaveKeys.
- The plugin creates the AI model manager and one training contribution/progression processor. The progression processor is called through the existing weekly lifecycle dispatch; no technology-specific weekly callback exists.
- `ModManager` dispatches lifecycle callbacks deterministically by system priority; the game lifecycle coordinator deduplicates calendar callbacks.

### 2.5 Previous H6 reports inspected

- `PHASE-7D-H6-A-Authoritative-Evidence-Automatic-Allocation.md`
- `PHASE-7D-H6-B-Manager-Owned-Budget-Objective-Lifecycle.md`
- `PHASE-7D-H6-C-Atomic-Joint-Weekly-Progression.md`
- `PHASE-7D-H6-C-Architecture-Resolution-Proposal.md`
- `PHASE-7D-H6-E-Production-Automatic-Work-Allocation-Policy.md`

The earlier global allocator reports correctly established manager-owned work evidence and a joint commit boundary, but assumed that training and technology compete in one global pool. That assumption no longer matches the approved department assignment workflow.

## 3. Owner-approved department workflow

The domain invariant is department-scoped, not company-scoped. Each exact active task is bound to at most one department:

```text
Department A -> Model project 1
Department B -> Technology objective 1
Department C -> Model project 2
```

Each department contributes only to its own selected active destination. Other departments remain independently assignable and may progress different tasks concurrently, subject to existing domain constraints such as company compute capacity for model training. The same exact training project or technology objective must not be actively worked by two departments simultaneously. Vanilla research selections remain independent and do not count toward this AI-task restriction.

Player assignment and switching are explicit actions. Stopping or replacing a task pauses it without erasing progress or provenance; the department becomes available, and the task can later be explicitly resumed by another eligible department. Completed or invalidated tasks are not resumed or redirected. An available department produces no assignment-bound contribution.

## 4. Conflict with the old H6 allocation model

The old H6-E design accepts work offers and eligible training/technology destinations, then asks a production policy how to divide each offer. Under the clarified workflow, that design is unnecessary and potentially wrong:

- The system does not choose a destination for an unassigned department's work.
- The player chooses the department's destination explicitly.
- Contribution provenance identifies the department and its assignment target.
- The manager routes a contribution only to that assigned target; it does not split it between training and technology.
- Multiple departments can independently contribute to different destinations, so a global training-versus-technology percentage or priority is both unnecessary and prohibited.

The distinction is:

| Concern | Revised treatment |
|---|---|
| Destination choice | Explicit player selection of one typed assignment per department |
| Work routing | Deterministic manager validation of department ID + assignment ID/type + target |
| Eligibility | Manager/domain validation of live department, owner, project/model/objective, and source lineage |
| Work amount | Existing authoritative accepted contribution amount and budget/consumption records |
| Compute capacity | Existing Phase 6 company compute constraint, not employee work and not a routing policy |
| Work among multiple assignments for one department | Prohibited by canonical one-active-assignment invariant |
| Work among separate departments | Independent; each contribution remains attributed to its own department assignment |

### 4.1 Is the H6-E policy abstraction still needed?

The production **global balancing policy is not needed** for this gameplay model. A pure direct-routing operation can select only the destination already recorded on a department assignment. It must not choose training versus technology, calculate ratios, or reorder destinations by a hidden preference.

H6-B exact policy identity remains relevant to **technology progression policies** attached to objectives. It is distinct from a work-allocation policy and should be preserved.

The `IAIModelAutomaticWorkAllocationPolicy` abstraction may remain as a general/testable contract for a future approved use, but it should not be registered or invoked to split H6 work in the revised runtime. Its current input scopes one model/source lineage, has no department assignment identity, and its result requires at least one decision; it is not a suitable direct representation of all department-routed work without changes.

Under the owner's final decision, re-scope H6-E within the existing task structure from “production work-balancing policy” to “typed department assignment routing and eligibility contract.” This is not a new H6 task. Its output should define assignment type/target validation and deterministic direct routing. It must not invent a balancing formula.

## 5. Proposed authoritative department assignment ownership

### 5.1 Typed assignment record

Use one canonical active assignment per verified department, with a typed target such as:

- `ModelTraining`: exact model training project ID, model ID, specialization, campaign/company, and source-version lineage.
- `TechnologyDevelopment`: exact technology objective ID plus its owning project/model, campaign/company, specialization, and source-version lineage.

The task and binding should have stable IDs and revisions so work accepted during a particular binding can retain immutable provenance. The registry should be keyed to enforce both uniqueness constraints: no more than one active task per department and no more than one active department per exact task. Different departments may work different tasks independently.

`AIModelManager` is the natural owner for the model/technology-specific assignment registry and is already the owner of the current training mapping. It can validate model projects, technology objectives, company context, and source lineage. The independent vanilla research selection is expressly excluded and must not be reconciled with this registry.

### 5.2 Authorized selection boundary

Player-facing assignment commands should call a manager/domain operation, not mutate a dictionary directly. That operation:

1. Resolves the current campaign/company.
2. Resolves the department against `AIResearchDepartmentManager` and the live physical room identity.
3. Resolves the target by authoritative manager ID.
4. Validates owner, eligible project/objective lifecycle, exact model/source lineage, and assignment compatibility.
5. On an explicit player switch, atomically pauses the department's prior task and activates/binds the requested task only if all validation succeeds. The prior task's progress and provenance remain intact.
6. Never changes assignments for other departments.

The assignment ID/revision must be captured on subsequently accepted contributions. Work already accepted is not retroactively retargeted by a later assignment replacement.

### 5.3 Relationship to existing AI Studio assignment contracts

Do not reuse `AIStudioAssignmentManager` as the owner. It keys work by a commercial game project and work category, controls model-version workflow eligibility, and restores against vanilla game status. It has no department room identity or employee work routing. A separate department assignment contract is required.

## 6. Proposed assignment lifecycle

The task lifecycle should be separate from the department binding; the department is Available when it has no active task:

1. **Active:** one validated player-selected task is bound to exactly one department; employee work is tagged to that task and binding.
2. **Paused:** no department is bound; preserve all progress and provenance. The task is eligible for explicit resumption by any otherwise eligible department.
3. **Completed:** the destination reached its existing domain completion state; it cannot be resumed and no other task is selected automatically.
4. **Invalidated:** department/task identity, ownership, or source-version lineage no longer validates; do not redirect to a newer identity or resume the task.

Stopping or changing the active target is an explicit player action that pauses the old task. Already accepted work retains its original task identity and must never be silently credited to a replacement task. Pause is not objective cancellation or deletion.

### Completion behavior

- One exact model training project or technology objective has at most one active department binding. When its task completes, that department becomes available; no one is assigned automatically.
- A completed project/objective cannot be newly assigned.

### Cancellation behavior

Stopping/replacing an assignment is pause, not cancellation. Previously accepted work remains attached to its original exact task and cannot transfer to another task. Already consumed or allocated work is neither refunded nor duplicated. If an underlying project/objective becomes terminal or invalid, use its existing domain lifecycle and fail closed; do not reinterpret that state as pause or invent a progress reset/refund rule.

## 7. Revised H6-E responsibilities

H6-E's old policy problem—deciding what share of company work goes to training versus technology—is removed. The replacement responsibility should be:

- Define and validate a typed department assignment contract with one active assignment per department.
- Resolve each employee contribution to the assignment selected for that employee's department.
- Preserve manager-side validation of campaign/company, live department identity, project/model/objective identity, specialization, assignment revision, and exact source lineage.
- Make accepted work immutable and bound to the assignment active at intake.
- Ensure unassigned departments produce no assignment-bound work.
- Support many departments independently while enforcing at most one active department binding per exact task.
- Provide deterministic ordering/identity for assignment-bound work records.

No player control over individual work amounts or per-employee destination is added. No automatic department reassignment is added. The exact policy registration lifecycle for H6-E's old allocation policy becomes unnecessary; exact-version technology progression policies remain relevant and must still fail closed.

## 8. Revised H6-C atomic weekly progression

H6-C still needs one manager-owned transaction, but it processes assignment-bound contributions rather than partitioning every contribution across all destinations.

### Transaction flow

1. Acquire the `AIModelManager` authoritative synchronization boundary.
2. Validate current campaign/company and canonical week; reject duplicate/stale weeks.
3. Capture verified department identities and each department's active assignment ID/revision.
4. Resolve accepted model/technology work records to their immutable department assignment and exact destination identity. Reject duplicates, foreign/mismatched IDs, stale lineage, or work associated with more than one assignment.
5. Capture manager-authoritative budgets and consumption/allocation revisions. Preserve the accounting distinction between available, training-consumed, and technology-allocated work.
6. Determine model training compute eligibility through the existing Phase 6 compute capacity service. Compute remains separate from employee work.
7. Stage existing Phase 6 model progression using only contributions bound to `ModelTraining` assignments. Preserve current contribution weighting/intake, project ordering, work arithmetic, minimum-week duration, evaluation, and immutable release rules.
8. Stage technology objective progression using only work records bound to `TechnologyDevelopment` assignments. Issue technology-allocation provenance from the manager's authoritative assignment/work record, not from H6-A consumed training receipts.
9. Stage assignment lifecycle changes for completed or invalidated targets; explicit stopping/replacement pauses the task and releases its department while retaining progress. No task selects a successor.
10. Stage contribution consumption, technology evidence/progression records, assignment map/revisions, project states, and weekly marker.
11. Revalidate campaign/company, live department identities, active assignment revisions, destination ownership/source lineage, and all ledger revisions.
12. Publish all candidate training, technology, assignment, budget, consumption, and week-marker state at one commit point.

```mermaid
sequenceDiagram
    participant W as Existing weekly callback
    participant M as AIModelManager
    participant D as Department assignment registry
    participant T as Technology project states
    participant C as Compute capacity
    W->>M: ProcessJointWeek(date)
    M->>M: Lock; validate owner/week/idempotency
    M->>D: Snapshot one active assignment per department
    M->>M: Validate assignment-bound accepted work and revisions
    M->>C: Apply existing training compute gates
    M->>M: Stage model training from training-assigned work only
    M->>T: Stage technology from objective-assigned work only
    M->>M: Stage assignment releases and all ledgers
    M->>M: Revalidate identities and revisions
    M->>M: Atomic publish + weekly marker
    M-->>W: Processed or explicit failure
```

### Independent progression and capacity

Each department is an independent assignment unit. The transaction must not impose a company-wide one-project or one-objective cap, but each exact task may have only one active department binding. Contributions to different task identities remain separate and may progress concurrently.

Phase 6 currently has company-wide compute capacity and processes model projects in stable ID order. Preserve that existing constraint for H6-C compatibility; do not reinterpret it as a work-allocation policy or compute-to-work conversion. If capacity is insufficient, the current Phase 6 compute gate may defer model training for some projects in a week. Technology progression should not consume compute unless a separate approved, existing contract says so.

### Failure, retry, and concurrency

- Stage all domain copies locally; do not publish training before technology, or vice versa.
- Any malformed assignment, failed objective, invalid receipt, stale identity/revision, policy failure, or final validation failure discards all candidates.
- A failed week does not advance the committed week marker and remains retryable.
- Duplicate calls for the same campaign/company/week return the existing deterministic already-processed outcome.
- Lock assignment changes, contribution intake, project/objective state, and weekly progression under a coherent manager revision/transaction discipline. If independent locks are retained, define and test lock order and revision validation to avoid races/deadlocks.
- Assignment changes after an employee contribution was accepted do not retarget that work. The accepted work's task ID and destination remain immutable; pending work can only be processed for that exact task while it is valid and Active/resumed.

## 9. Revised H6-D persistence requirements

### Existing persistence boundaries to preserve

- `CampaignIdentityManager` remains the sole owner of the `AIModels` SaveKey.
- AI Research department identities remain owned/persisted by `AIResearchDepartmentManager`.
- Existing Phase 5 department-node selections remain preserved in their separate system and SaveKey; they are explicitly excluded from AI-task exclusivity.
- Existing AIModels inner schema migrations and outer sidecar envelope behavior remain intact.
- Existing Phase 6 model, project, contribution, consumption, assignment, and weekly marker data remain preserved.
- No historical technology or assignment state is fabricated for legacy saves.

### Minimum state H6-D needs

If model/technology assignments remain under `AIModelManager`, H6-D must persist:

- Department ID (room identity), exact task and binding IDs, type, Active/Paused/Completed/Invalidated lifecycle, revision, and canonical campaign/company identity.
- Model training project or technology objective ID, model ID, specialization, and exact source-version number/ID.
- Assignment selection, pause, resume, completion, and invalidation provenance needed by the domain contract.
- Accepted work's originating department and assignment ID/revision and immutable destination identity.
- Training consumption and technology-allocation/progression provenance, with distinct meanings.
- Any joint weekly operation IDs, revisions, and last committed week needed for duplicate protection.
- Completed assignment history only to the extent required for audited state, idempotency, and existing domain invariants.

The assignment must restore only if the saved department ID resolves to a live valid department and the saved target exists with matching campaign/company and exact source lineage. Stale or malformed active assignments must fail closed or be quarantined according to a documented restoration result; they must never be redirected to a newer model version.

Do not merge or arbitrate vanilla research-node selections with this registry. They remain independently restored by `AIResearchDepartmentSelectionManager`; vanilla selection coexistence is intentional and does not create a duplicate AI-task binding.

## 10. Compatibility requirements

### Phase 5

- Preserve department identity records, employee identity/profession checks, current employee productivity calculation, and existing research contribution behavior.
- Preserve independent vanilla research selection per department; it may coexist with an AI-system assignment and is not constrained by AI-task exclusivity.
- Enforce one active AI-system task per department and one active department per exact task.
- Do not alter employee contribution values or global research work.

### Phase 6

- Preserve contribution intake/weighting, compute-capacity semantics, project ID ordering, contribution ordering, training progress calculations, minimum weeks, evaluation, and immutable release.
- Keep project-level training progress authoritative and independent of the current department; under the final rule, one exact project task is bound to at most one department at a time.
- Bind each accepted contribution to its source department assignment for audit; do not make compute units into work units.
- Do not introduce global single-project or single-objective limits.

### H6-A

- Training receipts remain historical proof of actually consumed Phase 6 work.
- Never use those receipts as technology work or create new available work from them.
- Technology allocation evidence must instead come from accepted work tied to an active technology assignment and be committed in the joint manager transaction.

### H6-B

- Preserve authoritative manager-owned budget, available/reserved/consumed distinctions, objective lifecycle and exact technology policy ID/version behavior.
- Preserve source-version invalidation and immutable objective state.
- The global automatic allocator is no longer the mechanism that selects destinations. Do not invoke it for this routing; preserve H6-A/B evidence and accounting semantics, changing their contracts only where the approved task-identity integration requires it.

### Technology development

- Evidence can accumulate across weeks against the exact assigned objective.
- A department cannot split its work across objectives or models.
- Separate departments may contribute concurrently to different objectives.
- Pausing preserves objective-owned evidence; it does not cancel, refund, reset, or reassign that evidence.
- No automatic assignment switching after completion or invalidation.

## 11. Likely future source files and tests

This is a forecast only; no files were changed.

### Likely source files

- `Systems/AIModels/AIModelDepartmentAssignmentManager.cs` — typed assignment targets, explicit lifecycle, unique active assignment per department, validated selection/release APIs.
- `Systems/AIModels/AIModelManager.cs` — manager-owned typed assignment state, assignment-bound contribution validation, and H6-C joint transaction coordinator.
- `Systems/AIModels/AIModelTrainingContribution.cs` and `AIModelTrainingContributionProcessor.cs` — immutable assignment ID/revision provenance at intake, if needed to distinguish a later reassignment.
- `Systems/AIModels/AIModelTrainingWorkRouter.cs` — route only to a currently valid model-training assignment; possibly a shared typed router for tech assignment work.
- Technology contracts under `Systems/AIModels/` — distinct technology-assigned work provenance; maintain H6-A training receipt meaning.
- `Systems/AIModels/AIModelTrainingProgressionProcessor.cs` — route its one existing weekly callback to the joint manager operation, without adding a second callback.
- `Systems/AIModels/AIModelManagerPersistence.cs` — H6-D serialization/restore of typed assignments and committed provenance.
- `Systems/AIModels/CampaignIdentityManager.cs` — likely no SaveKey ownership change; only integration with manager state through existing methods.
- `Systems/AIResearch/Departments/AIResearchDepartmentSelectionManager.cs` — no changes for AI-task exclusivity; vanilla research remains an independent workflow.
- `Plugin.cs` — composition of any revised assignment service and the one weekly processor.
- `Systems/AIModels/AIStudioAssignmentManager.cs` — should not require changes unless tests prove an unintended coupling; it is a separate domain.

### Required test areas

- One active AI task per department and one active department per exact task; reject duplicate bindings.
- Independent assignments for multiple departments on different tasks.
- Department identity validation, demolition/move invalidation, and campaign/company mismatch.
- Training assignment routes employee work only to its exact project/model/source version.
- Technology assignment routes work only to its exact objective/project/model/source version.
- Unassigned department produces no model/technology assignment contribution.
- Vanilla research selection coexists independently with AI-task assignments and remains unchanged.
- Completion releases the department; stopping/replacement pauses the task and releases the department; invalidation prevents resumption. No automatic reassignment occurs.
- Assignment pause/resume does not retarget previously accepted contributions.
- Model-training contribution/consumption accounting remains equivalent to Phase 6.
- Technology evidence accumulates by objective over weeks; no H6-A consumed receipt is accepted as new technology work.
- Concurrent assignment change versus contribution intake/weekly commit is serialized or rejected stale.
- Joint transaction success and atomic rollback if model training or technology staging fails.
- Duplicate week, failed-week retry, previous successful week preservation, and concurrent same-week calls.
- Save/load validation for active/terminal typed assignments, department identity loss, stale model source, and legacy save migration compatibility under H6-D.
- Regression suites for AI Studio, Phase 5 research, Phase 6 model progression, and AIModels persistence.

## 12. Remaining implementation questions and verified blockers

The gameplay questions previously listed here are resolved by the final owner decisions in Section 15. They are not open decisions:

- Vanilla AI research-node selections are explicitly excluded from the AI-system one-active-assignment invariant and remain unchanged.
- Stopping or replacing an AI assignment pauses the old task and preserves its progress; it is not cancellation, deletion, or reset.
- A paused task may be resumed by another eligible department, but the same task cannot be actively worked by two departments at once.
- Assignment switching is player-initiated; automatic selection, switching, and destination balancing are prohibited.
- Model training and technology development are independent across departments, while existing company-wide Phase 6 compute capacity remains unchanged.

The following are implementation blockers or contract details that must be addressed within the existing H6 tasks:

1. **No typed assignment/task lifecycle exists yet.** `AIModelDepartmentAssignmentManager` stores only a department-to-training-project mapping. Reassignment overwrites that mapping; there is no stable task/assignment identity, Paused state, or reverse uniqueness check preventing two departments from binding to the same exact task.
2. **Training progression currently ignores whether a task is assigned or paused.** `AIModelManager.ProcessTrainingWeek` processes all training projects in project-ID order and consumes accepted project contributions whether or not a department is currently assigned. H6-C must gate new progression/consumption on an active task binding, without changing Phase 6 calculations.
3. **Technology evidence has incompatible semantics in current source.** `AIModelTechnologyEvidence.TryCreateFromConsumedContribution` accepts Phase 6 consumed-training work as technology evidence. This contradicts the approved requirement. H6-C must use a distinct authoritative technology-work evidence/ledger sourced only from work routed to an active technology assignment; H6-A receipts must retain their historical training-only meaning.
4. **Technology state is not manager-owned or runtime-connected.** `AIModelProjectTechnologyState` contains objective, evidence-allocation, and progression-record state, but `AIModelManager` currently does not own or advance a registry of these states. The existing model progression processor invokes training-only processing.
5. **Progress and assignment must be separate records.** Model progress is already stored on the training project (`TrainingWorkCompleted`, `CompletedTrainingWeeks`) and training consumption is keyed by contribution ID. Technology progress must likewise remain attached to the exact objective and its accumulated, non-training evidence. Neither progress store may be keyed solely by the department currently bound to the task.
6. **Persistence needs a forward-compatible design.** Current AIModels inner state version 6 persists department-to-project mappings and Phase 6 history, but not typed task lifecycle, pause/resume bindings, technology objective aggregates, or dedicated technology evidence. H6-D must add these without changing SaveKey ownership or losing legacy data.
7. **Explicit terminal destination behavior remains distinct from pausing.** The owner has defined stop/replacement as pause. Any existing explicit project/objective terminal transition remains a domain operation and must not be used as a shortcut for pause. It must not refund, duplicate, or erase accumulated work/evidence. Do not invent additional cancellation or refund semantics as part of this design.

There are no remaining gameplay decisions needed to define vanilla exclusion, assignment exclusivity, cross-department resumption, or manual versus automatic selection. Implementation must retain the exact identity, specialization, source-lineage, and objective-eligibility validations already required by the relevant domains.

## 13. Recommended implementation order

Keep the established five H6 task names; do not create new H6 sub-tasks or branches.

1. **H6-E, revised responsibility:** implement the canonical typed task/assignment lifecycle, eligibility checks, and direct department-bound routing. Do not create a global balancing policy, a work split, or automatic task selection.
2. **H6-C:** integrate active model and technology tasks into one manager-owned weekly transaction. Stage model training with unchanged Phase 6 mathematics and technology with its own authoritative work evidence; retain progress when paused and consume each contribution/evidence unit at most once.
3. **H6-D:** persist typed task identities, active/paused bindings, task progress/provenance, technology evidence and records, revisions, and weekly idempotency under existing owners and migration guarantees. Complete this before exposing save/load-dependent behavior.
4. **Regression and activation:** run focused assignment/pause/resume and atomicity tests, then Phase 5, Phase 6, H6-A/B, AI Studio, and persistence regressions. Activate only after save/load and rollback behavior pass. No automatic assignment selection or switching is introduced.

H6-A remains complete and unchanged. H6-B remains complete except for any explicitly approved contract adaptation required by the typed assignment model. H6-C, H6-D, and the revised H6-E are not implemented by this reassessment.

## 14. Conclusion

The final owner-approved design eliminates company-wide work balancing and confines exclusivity to AI-system tasks: one active model-training or technology-development task per department, with each exact task bound to at most one department at a time. The vanilla research system remains unchanged and independent. Pausing releases the department while preserving task-owned progress and evidence; a different eligible department may explicitly resume the same exact task.

The design is ready for implementation planning, but implementation is not complete. The current training-only weekly processor, missing manager-owned technology registry, and training-consumption-derived technology evidence must be addressed before joint progression can be activated. This report contains design only: **no source code, tests, project files, builds, persistence schemas, or runtime behavior were changed or executed.**

## 15. Final owner-approved design: department assignments and pause/resume

This section is authoritative and supersedes earlier conflicting language in this report.

### 15.1 Assignment scope and exclusivity

- Each verified AI Research Department may have at most one active **AI-system** task: model training or AI technology development.
- The same exact task (training project or technology objective identity) may be actively bound to at most one department at a time. A project/objective must not be duplicated or cloned to bypass this limit.
- Different departments operate independently and may simultaneously work on different model-training and technology-development tasks. No company-wide training-versus-technology split, percentage, priority, or balancing rule is needed.
- The one-active-assignment rule does **not** apply to vanilla research-node selections. Do not modify, replace, restrict, merge, or gate `AIResearchDepartmentSelectionManager` or Phase 5's research behavior as part of this rule.
- The player's explicit assignment action is the only way to select or switch an AI task. There is no automatic task selection, transfer, or assignment switching.

### 15.2 Separate task progress from department binding

Use two related but distinct manager-owned concepts:

1. **Task identity and progress:** a stable, exact training-project or technology-objective task whose identity includes its campaign/company and relevant model, specialization, source-version, and target identity. Its progress and provenance belong to that task.
2. **Department binding:** the current association between one eligible department and one task. This answers who is working on the task now; it does not own or reset task progress.

Maintain both uniqueness constraints atomically: a department has no more than one active task, and a task has no more than one active department. The binding must refer to the existing task ID; resumption must not create a fresh task or copy progress. Preserve immutable task and contribution identities across department changes.

### 15.3 Lifecycle and pause/resume

The assignment/task lifecycle exposed by the new contract must distinguish:

| State | Meaning |
|---|---|
| **Active** | The task is eligible and actively bound to exactly one department. |
| **Paused** | The task retains all progress and provenance and is bound to no department. It receives no new department work and does not progress during weekly processing. |
| **Completed** | The task reached its existing domain-defined completion state and cannot be resumed. |
| **Invalidated** | Exact project/model/objective identity, ownership, source lineage, or other required eligibility no longer validates; it cannot be resumed or redirected to a newer identity. |

Stopping a task or explicitly replacing a department's task transitions the old task to **Paused**, releases the old department, and preserves all valid progress. The replacement task may become Active only through the player's explicit request and after full validation. A later eligible department may explicitly resume the same Paused task from its existing progress. A department without an active AI task produces no new AI-task work.

Paused is not Cancelled, Completed, or Deleted. Do not reset progress or refund, duplicate, or erase consumed work. A previously accepted but unconsumed contribution remains immutably tied to its original exact task and can only be processed for that task under its valid active/resumed state; it is never redirected to the replacement task. Work/evidence already consumed or allocated remains recorded once on its original task.

The existing technology-objective lifecycle (`Active`, `Blocked`, `Completed`, `Cancelled`, `Invalidated`) is a domain lifecycle, not a substitute for the new assignment Paused state. Keep those concepts separate. Pausing an assignment must not call the objective-cancellation transition.

### 15.4 Progress and provenance ownership

**Model training:** Current source already stores `TrainingWorkCompleted` and `CompletedTrainingWeeks` on `AIModelTrainingProject`, and consumption totals by immutable contribution ID in `AIModelManager`. Preserve that project-level ownership across pauses and department changes. Each accepted contribution must additionally identify the exact stable task/assignment provenance and its originating department. Consumption remains keyed/idempotent by contribution identity and exact project; resuming from another department must not replay already-consumed amounts.

**Technology:** The objective owns its exact accumulated technology evidence and progression history, independent of the current department. Preserve raw evidence amounts, allocation IDs, objective IDs, operation IDs, and progression records across pauses. Do not fabricate a percentage or reset value if the current objective contract does not define one; the owner's 30% example requires continuity of whatever authoritative progress representation the implementation uses, not a new unapproved progress formula.

**Critical current-source incompatibility:** `AIModelTechnologyEvidence` is currently created from consumed training contributions. That is not valid technology evidence. Replace it for joint progression with separate manager-issued technology-work evidence sourced only from work accepted and routed to an active technology objective. Evidence must carry immutable department/task/objective and campaign/company/project/model/source lineage and unique allocation/operation provenance. Phase 6 consumed-training receipts remain historical proof of training consumption only and must never fund technology work.

### 15.5 Revised H6-E: direct department-bound routing

Re-scope H6-E within the existing task name to provide a typed assignment/task contract and deterministic routing:

- On each accepted employee work event, validate the live department and its single Active task, exact campaign/company and target identity, specialization, source lineage, and the task's eligibility.
- Route all eligible work only to that task's destination. Model-training assignments route only to their exact training project; technology assignments route only to their exact objective.
- Include stable task identity in accepted work provenance. Reject missing, stale, duplicate, mismatched, or ineligible bindings.
- Enforce one active department per exact task as well as one active task per department.
- Do not manually distribute employee work points, split one department's contribution, select a destination for an Available department, or implement a global policy/fallback.
- Preserve unassigned-work semantics: unassigned departments generate no task-bound work; existing unconsumed work remains attached to its original task and available only for that task when eligible and active again.

The global `IAIModelAutomaticWorkAllocationPolicy` does not define this behavior and must not be used to divide work. Existing exact ID/version technology-progression policy resolution remains a separate contract and must continue to fail closed.

### 15.6 Revised H6-C: atomic multi-department weekly progression

Use the existing weekly lifecycle entry point, but replace training-only publication with one manager-owned joint transaction. Within the manager synchronization/revision boundary:

1. Resolve and freeze the campaign, company, canonical week, and current manager revisions; reject duplicate or stale weeks.
2. Snapshot all department/task bindings. Validate live department identity, eligibility, and both uniqueness constraints (one active task per department and one active department per task).
3. Validate each task's exact project/model/objective, source lineage, lifecycle, specialization, and owner identity. Paused, completed, and invalidated tasks receive no work.
4. Snapshot accepted work and authoritative budget/consumption/evidence revisions. Resolve each work unit to exactly one immutable task; reject duplicate, replayed, over-allocated, or cross-task evidence.
5. Stage each Active model task using only work assigned to its exact training project. Preserve Phase 6 contribution ordering, training-work mathematics, minimum duration, evaluation, immutable release, and compute-capacity behavior. Compute remains distinct from work; retain existing project ordering among eligible active projects.
6. Stage each Active technology task using only its separate manager-issued technology evidence. Preserve objective state and evidence accumulation across prior weeks and departments; never derive it from Phase 6 consumed-training receipts.
7. Stage project/objective updates, consumption and technology-allocation ledgers, immutable records, assignment lifecycle changes caused by actual completion/invalidation, all revisions, and the idempotency marker.
8. Revalidate identities, task bindings, and revisions. Publish all candidates at one commit point; update the weekly marker only with the successful publication.

Any validation, progression, or publication-precondition failure discards all candidates. Model training cannot commit without the technology result, and vice versa. A failed operation leaves previous progress, evidence, consumption, bindings, and week marker unchanged and may be safely retried. A successful week cannot consume a contribution or evidence allocation twice. Paused tasks retain all state but neither consume new work nor advance. Resumption uses the preserved task state.

The existing implementation does not satisfy this transaction today: `ProcessTrainingWeek` processes project records independently of current department assignments and publishes training-only state. H6-C must remove that bypass when joint processing is activated, while leaving Phase 6 mathematics and Phase 5 unchanged.

### 15.7 Revised H6-D: persistence and restoration

Persist, under the existing owners and schema-migration guarantees:

- Stable department identity and its current active task binding, if any.
- Stable task ID, type, exact target identity, campaign/company, model, specialization, source version, lifecycle state, revision, and transition history required for reliable pause/resume.
- A unique current department binding for Active tasks; Paused tasks have no current department. Persist enough provenance to detect and reject duplicate active bindings on restore.
- Model project progress and contribution/consumption provenance without changing existing Phase 6 receipts or losing exact source identities.
- Technology objective state, accumulated technology-only evidence, evidence allocations, operation/progression records, and idempotency data, distinct from training consumption.
- Weekly transaction revisions and the last committed campaign/company/week marker.

On restore, validate live department and exact task/model/project/objective/source identities. Restore Paused tasks as Paused and available for explicit reassignment; never reactivate one task under two departments. Stale or malformed active bindings fail closed or become Invalidated with preserved history; they must never redirect to a newer model version. Completed work must not be replayed. Keep `CampaignIdentityManager` the sole owner of the `AIModels` SaveKey; preserve Phase 5's separate vanilla selection persistence and existing Phase 5/6 save compatibility. Do not implement these persistence changes in this reassessment.

### 15.8 Compatibility, future files, and tests

- **Phase 5:** Vanilla research selection and contribution processing remain completely outside AI-task exclusivity. Preserve department identity, employee routing/productivity, and existing SaveKey behavior.
- **Phase 6:** Preserve all training mathematics, project ordering, contribution ordering, compute semantics, minimum weeks, evaluation, immutable release, and authoritative consumption history. Add only task-active gating and stable task provenance at the H6 integration boundary; do not reinterpret compute or receipts.
- **H6-A:** Training receipts remain consumed-training history; never use them as available technology work.
- **H6-B:** Preserve manager-owned budget accounting, lifecycle validation, exact policy versions, identity and revision protection. Adapt only as required for task IDs and a separate technology evidence source.
- **Technology:** Accumulate evidence by exact objective across weeks; pause/resume must preserve it. Do not compare/convert compute and employee work without a verified contract.

Likely future implementation surfaces are `AIModelDepartmentAssignmentManager.cs`, `AIModelManager.cs`, `AIModelTrainingContribution.cs` and its processor/router, `AIModelProjectTechnologyState.cs` and the technology evidence contracts, `AIModelTrainingProgressionProcessor.cs`, `AIModelManagerPersistence.cs`, `CampaignIdentityManager.cs` integration (not SaveKey ownership), `Plugin.cs` composition, and corresponding focused/regression tests. Do not change `AIResearchDepartmentSelectionManager.cs` or vanilla research routing for AI-task exclusivity.

Tests must cover: one active task per department; one active department per exact task; independent departments on different tasks; vanilla research coexistence; pause/reassign/resume by another eligible department; preservation of model progress, technology evidence, and consumed-work history; no work while paused/unassigned; pending work remains tied to the original task; no replay/double consumption; exact identity/source invalidation; deterministic routing; atomic failure across training and technology; duplicate week/concurrent calls; and H6-D round-trip, malformed-state, and legacy migration behavior. Run Phase 5, Phase 6, H6-A/B, AI Studio, and persistence regressions when these implementation tasks are later performed.

No source changes, tests, builds, schema changes, or runtime verification were performed for this reassessment.
