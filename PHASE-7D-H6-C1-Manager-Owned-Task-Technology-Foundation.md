# Phase 7D — H6-C1 Manager-Owned Task & Technology Foundation

## Outcome

Implemented the in-memory ownership and typed department-task foundation for H6-C1. `AIModelManager` now owns registered technology project state and technology objectives, while the existing `AIModelDepartmentAssignmentManager` is the canonical authority for model-training and technology-development task bindings.

This is **not** the H6-C joint weekly transaction. Technology work routing, technology-only employee-work evidence, joint progression, and persistence for the new task/technology state remain unimplemented.

## 1. Audit and prior work

The handoff already contained an initial task-assignment contract, a replacement task-based assignment manager, and partially added technology-registry and task APIs in `AIModelManager`. The initial source did not build because the assignment manager referenced a missing manager project-state lookup. Existing assignment tests also still encoded the previous behavior that allowed multiple departments to share one project.

The in-progress work was preserved and completed rather than recreated. The missing manager boundary, validation, compatibility behavior, lifecycle operations, and focused regression tests were finished.

Inspected the current implementation and relevant reports, including:

- H6-A authoritative evidence, H6-B manager-owned budget, H6-C architecture and atomic-progression proposals, H6-E production-policy and department-bound routing reports, and the H6 department-assignment architecture reassessment.
- `AIModelManager`, `AIModelDepartmentAssignmentManager`, `AIModelTaskAssignment`, and the technology project state, objective, evidence, and progression-policy contracts.
- The existing training router, contribution processor, weekly progression processor, persistence path, campaign identity owner, and plugin composition.
- `AIModelManagementTests`, `AIModelProjectTechnologyTests`, and the training contribution/progression regression tests.

## 2. Implemented manager ownership

### Technology registry

`AIModelManager` owns a project-keyed in-memory registry of immutable `AIModelProjectTechnologyState` instances and exposes a monotonically increasing registry revision.

- State creation checks the live project and model, campaign/company ownership, specialization, and captured source-version lineage before publication.
- Duplicate project-state registration is rejected without changing the registry revision.
- Objective creation, lookup, refresh, and cancellation go through the manager. Objective IDs are unique across registered projects.
- Objective operations validate the live target instead of redirecting stale objectives to a newer model version. Refresh invalidates stale objectives while retaining their aggregate history.
- State changes publish a new immutable aggregate through the manager’s lock. Callers cannot commit a forked candidate into the registry.

### Unified task assignment authority

The existing department assignment manager now stores typed, immutable task records for `ModelTraining` and `TechnologyDevelopment`; no second assignment authority was added.

- A verified AI Research Department can hold at most one Active AI task.
- A task can be Active in at most one department.
- Task identity contains stable task ID/type, campaign, company, project, model, specialization, exact source-version identity, and—when applicable—objective ID.
- Replacing or pausing a task preserves it as Paused; a Paused task can be explicitly resumed in another eligible department.
- Pause/resume supports expected revisions and rejects stale revisions. Reassignment and resume validate the exact current target.
- Completion and invalidation are explicit transitions. Completion requires an exact completed live target; invalidation rejects a still-valid or completed target and records a reason. Project cancellation and technology-objective cancellation invalidate associated tasks.
- Invalid lifecycle state/reason combinations are rejected when constructing task records.

The legacy training-assignment capture/restore adapter remains for existing persistence callers. It keeps only one deterministic active binding when restoring legacy duplicate project bindings. The persisted schema itself was not changed; see the persistence limitations below.

## 3. Objective lifecycle and evidence boundaries

The existing technology objective lifecycle remains authoritative for `Active`, `Blocked`, `Completed`, `Cancelled`, and `Invalidated`. H6-C1 adds a distinct department-task lifecycle of `Active`, `Paused`, `Completed`, and `Invalidated`; Paused is not represented as a technology-objective state. Objective cancellation or invalidation invalidates the corresponding task without removing its prior aggregate records.

No new technology allocation evidence or employee-work routing was introduced. In particular, H6-A/Phase 6 consumed-training receipts remain training-consumption evidence and are not repurposed as technology work. The current H4 technology evidence contract remains unchanged.

## 4. Compatibility boundaries

- **Phase 5:** Vanilla research department selection and routing were not modified and remain outside AI-task exclusivity.
- **Phase 6:** Training contribution mathematics, consumption ordering, compute semantics, minimum-week handling, evaluation, and release behavior were not modified. Phase 6’s training-assignment snapshot adapter is explicitly limited to model-training tasks and does not pause or rewrite active technology tasks.
- **Pause boundary:** Existing routing admits new training contributions only for an active training assignment. However, the existing weekly training processor may still consume contributions accepted before a task was paused; H6-C must add the approved task-bound weekly eligibility gate without changing Phase 6 mathematics.
- **Runtime composition:** No technology router, technology contribution processor, separate technology callback, or plugin registration was added.
- **Persistence:** No save schema, migration, or SaveKey ownership changed. `CampaignIdentityManager` remains the sole owner of the AIModels SaveKey. The current persistence adapter retains legacy active training assignments only; technology registry state and Paused/terminal task history are in-memory and will not survive reload until H6-D defines and implements their persistence.

## 5. Files created or modified

Created:

- `Systems/AIModels/AIModelTaskAssignment.cs` — typed task identity, lifecycle, immutable task record, and operation results.
- `PHASE-7D-H6-C1-Manager-Owned-Task-Technology-Foundation.md` — this report.

Modified:

- `Systems/AIModels/AIModelDepartmentAssignmentManager.cs` — unified task authority, uniqueness, pause/resume, lifecycle transitions, and legacy adapters.
- `Systems/AIModels/AIModelManager.cs` — manager-owned technology registry/objective operations and validated task lifecycle boundaries.
- `Tests/AIModelManagementTests.cs` — manager-owned registry, duplicate rejection, task uniqueness, pause/resume, stale revision, cancellation, and legacy compatibility coverage.
- `Tests/AIModelTrainingContributionTests.cs` — updated expectations for invalid targets that are now rejected before becoming active tasks.

No project files, plugin composition, Phase 5 code, Phase 6 training mathematics, or persistence schemas were changed.

## 6. Tests and Release builds

Focused regression runs:

- AI model management: **53 passed, 0 failed**
- H4 project technology: **36 passed, 0 failed**
- Phase 6 training intake: **33 passed, 0 failed**
- Phase 6 weekly training progression: **60 passed, 0 failed**

Complete `TestRunner` suite: **1,633 passed, 0 failed**.

Release builds:

- `Mgt2Mod.csproj`: succeeded, **0 warnings, 0 errors**
- `Tests\TestRunner.csproj`: succeeded, **0 warnings, 0 errors**

No in-game or runtime verification was performed.

## 7. Remaining work and readiness

- **H6-C:** Implement the joint manager-owned weekly transaction; stage and atomically publish both training and technology progression; add authoritative technology-only work evidence and task-bound eligibility/idempotency handling. Preserve Phase 6 calculations and receipts.
- **H6-D:** Persist the technology registry, task identity/lifecycle/revisions, and task/objective history through the existing AIModels persistence owner; validate restored active uniqueness and stale lineage without adding a SaveKey.
- **Routing/runtime integration:** Add the approved typed department-bound work intake for technology only when its manager-owned evidence and joint weekly boundaries are available. Do not reuse consumed training receipts.
- **Known limitation:** A paused task’s already-accepted training contributions are not filtered by the current Phase 6 weekly processor. This is intentionally left for H6-C rather than changing Phase 6 consumption behavior here.

**Readiness:** The manager-owned in-memory technology registry and typed task lifecycle are ready as foundations for joint weekly integration. The system is **not** ready to activate joint weekly progression or production technology work routing; those remain H6-C/H6-D integration work.
