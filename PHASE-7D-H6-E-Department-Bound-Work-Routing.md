# Phase 7D-H6-E — Department-Bound Work Routing

**Status:** Implemented; H6-E scope complete.  
**Runtime/in-game verification:** Not performed.

## 1. Initial architecture audit

The implementation was audited against the current source, not earlier reports. In particular, the audit covered the manager-owned typed task registry and lifecycle from H6-C1, `AIModelManager`, `AIModelDepartmentAssignmentManager`, existing model-training work routing and contribution processing, technology objective ownership, Phase 5 department research routing, Phase 6 training progression/consumption, `Plugin.cs` composition, and the H6-A/H6-B/H6-C/H6-E reports.

The current architecture provides:

- `AIModelManager` as owner of AI models, training projects, technology project/objective state, typed task state, and employee training contributions.
- `AIModelDepartmentAssignmentManager` as the canonical typed task-assignment authority. Its manager-backed operations enforce task lifecycle, a single active task per department, and a single active department binding per task.
- A training-only `AIModelTrainingWorkRouter` and `AIModelTrainingContributionProcessor`; Phase 6 remains the sole processor for training work consumption.
- An independent Phase 5 vanilla research selection and progression path.

The H6-C2 atomic weekly transaction and production technology-work consumption path are not present and were not implemented here.

## 2. Routing implementation

Added `AIModelDepartmentTaskWorkRouter` and the immutable-result contract `AIModelDepartmentTaskRoutingResult` with explicit `AIModelDepartmentTaskRoutingStatus` outcomes. The router checks the supplied employee/profession/department/room identities, verifies the live room is an AI Research Department, then delegates resolution to `AIModelManager`. The manager validates the campaign/company context and resolves the task and destination under manager ownership.

The manager validates the task's exact identity, revision and lifecycle; active department/task uniqueness; destination type and active state; ownership and specialization; and technology improvement source-version lineage. Callers may provide an expected task ID and revision to reject a stale route. Results distinguish missing assignments, paused/completed/invalidated tasks, stale revisions, duplicate active bindings, invalid targets, ownership/specialization mismatches, and stale source versions.

The existing training router now delegates to the typed router and accepts only `ModelTraining` destinations. A technology destination produces an explicit `TechnologyTaskNotConsumable` training-route result; it is not converted into a training contribution. For training contribution acceptance, `AIModelManager` rechecks the exact task ID and revision under its lock immediately before appending, so a pause/reassignment between route resolution and acceptance rejects the contribution without recording it.

## 3. Technology safety boundary

`TechnologyDevelopment` routes expose the exact manager-owned task, objective, and technology state for future integration. Routing itself does not consume employee work, create technology-work evidence, publish allocation-ledger entries, or advance an objective. The training contribution processor rejects technology routes before creating a contribution. No separate technology processor or weekly callback was introduced.

## 4. Runtime composition and compatibility

`Plugin.cs` constructs and exposes one `AIModelDepartmentTaskWorkRouter`, then supplies that same router to the existing training router. It is not registered as a separate system or callback. This adds the routing boundary without creating a duplicate work pipeline or activating technology consumption.

- **H6-A:** consumed-training receipts and their evidence semantics are unchanged and are not reused for technology work.
- **H6-B:** manager-owned budget and allocation-ledger ownership are unchanged; routing does not publish allocations.
- **H6-C1:** the canonical typed assignment manager and lifecycle are reused; no second assignment manager or lifecycle is introduced.
- **Phase 5:** vanilla research selection/routing is untouched.
- **Phase 6:** training work calculation, consumption ordering, compute semantics, minimum-week handling, evaluation, and release behavior are unchanged. Training acceptance retains the existing flow, with an additional exact task identity/revision check at append time.

## 5. Files changed

Created:

- `Systems/AIModels/AIModelDepartmentTaskRouting.cs`
- `Systems/AIModels/AIModelDepartmentTaskWorkRouter.cs`

Modified:

- `Systems/AIModels/AIModelManager.cs`
- `Systems/AIModels/AIModelDepartmentAssignmentManager.cs`
- `Systems/AIModels/AIModelTrainingWorkRouter.cs`
- `Systems/AIModels/AIModelTrainingContribution.cs`
- `Systems/AIModels/AIModelTrainingContributionProcessor.cs`
- `Plugin.cs`
- `Tests/AIModelTrainingContributionTests.cs`
- `PHASE-7D-H6-E-Department-Bound-Work-Routing.md`

No save schema, SaveKey ownership, or persistence changes were made.

## 6. Tests and builds

Focused command:

- `dotnet run --no-build --project Tests\TestRunner.csproj --configuration Release -- --ai-model-training-only` — **49 passed, 0 failed**. This includes typed route determinism and identity checks, active/missing/paused/completed/invalidated tasks, stale revisions and source lineage, ownership/specialization, task/department uniqueness, reassignment/resume, technology non-consumption, and the contribution-acceptance revision race.

Full suite:

- `dotnet run --project Tests\TestRunner.csproj --configuration Release` — **1,649 passed, 0 failed**.

Release builds:

- `dotnet build Mgt2Mod.csproj --configuration Release` — succeeded, **0 warnings, 0 errors**.
- `dotnet build Tests\TestRunner.csproj --configuration Release` — succeeded, **0 warnings, 0 errors**.

## 7. Remaining dependencies and scope confirmation

H6-C2 still needs to provide the atomic joint weekly eligibility/consumption transaction and the authorized technology-work evidence/consumption integration before technology routes can produce work or advance objectives. This implementation deliberately does not activate that path.

H6-D persistence for typed task assignments, task lifecycle/bindings, and any required accumulated task-owned progress remains outstanding; no persistence schema or migration was added here.

H6-C2 and H6-D were not performed. No in-game testing was performed.
