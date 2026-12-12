# H6-CLOSE-02 — Phase 6 Scope Resolution & Closure Decisions

## Executive decision

Phase 6 is the AI Model Development & Training backend. Its required scope includes safe publication of weekly training results. The only required source correction identified for Phase 6 closure is the weekly task-publication exception-safety gap described below.

| Decision | Outcome |
|---|---|
| H6-C2 joint training/technology weekly settlement | **DEFERRED OUT OF PHASE 6** |
| H6-E automatic selection among training and technology destinations | **DEFERRED OUT OF PHASE 6** |
| Weekly training publication exception-safety bug | **REQUIRED PHASE 6 CLOSURE WORK** |
| Phase 6 closure now | **Not yet; close after the weekly publication correction and focused verification** |

This resolves the scope ambiguity recorded in the [H6-CLOSE-01 audit](./AI-MODEL-DEVELOPMENT-TRAINING-CLOSURE-AUDIT.md). No source or test files were changed, and no tests, builds, game launch, or Unity/Harmony tests were performed.

## 1. Phase 6 scope

Phase 6 includes:

- AI model specializations and development projects.
- Initial development and improvement projects.
- Employee skill-based work contributions.
- Weekly training progression and compute allocation.
- Model evaluation and version release.
- Exact source-version lineage for improvements.
- Immutable technology snapshots and persistence.
- Safe, consistent publication of weekly training results.

Separate concerns/phases are:

- Phase 7: AI Studio capability execution.
- Phase 8: AI commercialization and licensing.
- Phase 9: UI development.
- Phase 10: final integration and release build.
- Phase 11: full in-game testing and balancing.

The current implementation provides training contribution routing and specialization-based skill weighting. Neither requires automatic selection between training and technology destinations.

## 2. Decision 1 — H6-C2: DEFERRED OUT OF PHASE 6

**Decision: DEFERRED OUT OF PHASE 6.**

No repository evidence demonstrates an already-approved Phase 6 requirement that depends on technology-task progression or a joint training-plus-technology settlement. The intended Phase 6 scope above explicitly requires weekly **training** progression, compute allocation, and released-version technology snapshots; it does not require active technology-task work intake or technology progression.

Evidence:

- The [closure audit](./AI-MODEL-DEVELOPMENT-TRAINING-CLOSURE-AUDIT.md) finds that [`AIModelTrainingProgressionProcessor.OnDayPassed`](../Systems/AIModels/AIModelTrainingProgressionProcessor.cs#L41) dispatches the training-only [`AIModelManager.ProcessTrainingWeek`](../Systems/AIModels/AIModelManager.cs#L3804).
- [`AIModelTrainingWorkRouter.Route`](../Systems/AIModels/AIModelTrainingWorkRouter.cs#L61) explicitly rejects technology tasks as not consumable by the training processor. The separate H6-E department router provides destination routing only; it does not create technology contributions or advance objectives.
- The [H6-C2 report](../PHASE-7D-H6-C-Atomic-Joint-Weekly-Progression.md) states that the joint transaction was blocked before implementation and that its technology work, policy, and persistence dependencies remained unresolved.
- Current AIModels schema v8 snapshots provide the explicitly required immutable version provenance. Their presence does not imply a requirement for technology-task progression.

**Boundary:** Do not implement H6-C2, add a second weekly processor, or change the current training-only weekly callback as part of Phase 6 closure. H6-C2 may be reconsidered as separately scoped technology progression work after its dependencies are approved.

## 3. Decision 2 — H6-E: DEFERRED OUT OF PHASE 6

**Decision: DEFERRED OUT OF PHASE 6.**

Existing contribution routing and skill weighting are in Phase 6 and are implemented. Automatic destination selection among training and technology destinations is a separate behavior and is not an explicit Phase 6 requirement.

Evidence:

- [`AIModelTrainingContributionProcessor.ProcessWorkContribution`](../Systems/AIModels/AIModelTrainingContributionProcessor.cs#L61) routes work to an eligible model-training task, snapshots its specialization-relevant employee skills, and computes the contribution value.
- The [H6-E department-routing report](../PHASE-7D-H6-E-Department-Bound-Work-Routing.md) records implemented typed task routing and exact task/revision checks, while explicitly leaving technology work consumption and H6-C2 weekly integration unimplemented.
- The [H6-E production-policy report](../PHASE-7D-H6-E-Production-Automatic-Work-Allocation-Policy.md) identifies the missing owner-approved balancing objective for choosing between eligible training and technology destinations. It also notes that the current allocation result/ledger does not support a committed valid no-op.
- Existing allocation tests exercise a fixed test policy and staged ledger contracts, not a production policy.

**Boundary:** Do not invent a priority, ratio, fairness rule, no-op fallback, or production policy registration. H6-E remains separate work if a technology-inclusive allocator is later approved.

## 4. Decision 3 — weekly publication exception-safety

**Classification: REQUIRED PHASE 6 CLOSURE WORK.**

The [closure audit](./AI-MODEL-DEVELOPMENT-TRAINING-CLOSURE-AUDIT.md) identifies a concrete partial-publication path:

1. `ProcessTrainingWeek` calculates staged projects, contribution consumption, and training assignments.
2. It assigns the staged project and consumption dictionaries to live manager state.
3. It then calls [`AIModelDepartmentAssignmentManager.PublishAssignments`](../Systems/AIModels/AIModelDepartmentAssignmentManager.cs#L465), which can perform checked task lifecycle revision transitions.
4. [`AIModelTaskAssignment.Transition`](../Systems/AIModels/AIModelTaskAssignment.cs#L302) uses `checked(Revision + 1)`.
5. If task publication overflows, the method reports failure after progress/consumption have changed but before the processed-week identity is published.

The task parser accepts positive `long` revisions, so `long.MaxValue` is a valid parsed value even though ordinary gameplay is not expected to reach it. This violates the required safe publication boundary.

### Smallest acceptable correction

Within the existing manager-owned weekly operation:

1. Stage all project updates.
2. Stage all contribution-consumption updates.
3. Stage all task lifecycle transitions derived from the staged project state.
4. Detect task revision overflow and any other staging failure before modifying live manager state.
5. Publish all staged state and the processed-week marker only after every staging operation succeeds.
6. Preserve existing deterministic ordering, compute semantics, and duplicate/stale-week replay protection.

Do not redesign training formulas, introduce a joint technology transaction, add a second weekly callback, or change persistence schema for this correction.

### Focused regression test specification

Add a test in the existing AI model training progression suite:

1. Create a valid active training project and active department task with `Revision == long.MaxValue`.
2. Add an accepted contribution and arrange sufficient compute and remaining work so this week's processing would complete the project and trigger task lifecycle transitions.
3. Capture pre-call project progress/state, contribution-consumption amount, task state/revision/department binding, and `LastProcessedTrainingWeek`.
4. Process the week and assert a failure result.
5. Assert every captured live value is unchanged, including the absent or prior week marker. No staged progress, consumption, task transition, or assignment removal may leak.
6. Correct the test fixture's task revision to a valid value with sufficient transition headroom (for example revision 1), retry the same week, and assert successful progress/consumption and one processed-week marker.
7. Assert deterministic ordering and that retry does not process the same week twice.

The existing [`AIModelTrainingProgressionTests.RunAtomicFailureAndContext`](../Tests/AIModelTrainingProgressionTests.cs#L158) covers failures before publication; it does not currently cover a task-transition exception during publication. The new regression must fail against the current partial-publication behavior and pass only when all affected state is staged before the commit.

## 5. Decision 4 — local verification plan

Do not repair TestRunner, install dependencies, build, or run tests during H6-CLOSE-02.

After the source correction, and once the test references are available in a separate verification step, attempt these focused runner selectors:

1. `--ai-model-training-progression-only` — primary regression plus weekly progress, rollback, replay, and persistence assertions in `AIModelTrainingProgressionTests`.
2. `--ai-model-training-only` — training routing, intake, skill snapshot, and contribution persistence regressions in `AIModelTrainingContributionTests`.
3. `--ai-model-management-only` — project/task, version lineage, snapshot, and persistence regression coverage in `AIModelManagementTests`.
4. Run the full TestRunner only after the focused suites pass and the runner builds from current source.

The selector mappings are defined in [`Tests/TestRunner.cs`](../Tests/TestRunner.cs#L94). The [closure audit](./AI-MODEL-DEVELOPMENT-TRAINING-CLOSURE-AUDIT.md) records the current limitation: `Tests/TestRunner.csproj` uses a fixed Steam `GameDir` and references game-side BepInEx, Unity, Harmony, and `Assembly-CSharp` assemblies that prior documented attempts could not resolve.

Report outcomes accurately:

- If compilation stops on missing game references, report **BLOCKED BEFORE TEST EXECUTION** with the unresolved references; do not describe this as a test assertion failure or pass.
- If a focused selector executes, report its exact selector, pass/fail counts, and failing assertion names.
- Do not claim a full-suite pass unless the full current-source suite completes.
- Do not treat historical or partial TestRunner output as current verification.
- No game launch or Unity/Harmony integration tests should be performed as part of this closure correction. Live integration and balancing remain Phase 11.

## 6. Explicitly deferred work

- H6-C2 joint training/technology progression, technology-task contribution intake, cross-destination settlement, and joint weekly replay/persistence.
- H6-E automatic selection among training and technology destinations and any production allocation policy.
- AI Studio capability execution or artifact/result workflows.
- Commercialization and licensing.
- UI development.
- Final integration and release packaging.
- Full in-game testing and balancing.

These are not Phase 6 closure criteria under the resolved scope above.

## 7. Exact next implementation task

**Task ID:** `H6-CLOSE-03`  
**Title:** Make Phase 6 weekly training publication exception-safe

**Scope:** Refactor the candidate/publication boundary used by `AIModelManager.ProcessTrainingWeek` so project progress, contribution consumption, task lifecycle transitions, assignments, and the processed-week identity are all staged and validated before live manager state changes. Add the focused max-revision regression specified in §4.

**Acceptance criteria:**

- Transition overflow leaves every live weekly state component unchanged.
- The same week can be retried after the invalid task revision is corrected.
- Successful retry advances progress/consumption exactly once and persists the week marker.
- Existing deterministic project/contribution ordering, compute allocation, partial consumption, and duplicate/stale-week behavior remain unchanged.
- No H6-C2/H6-E policy or technology progression is added.
- Focused current-source tests execute after references are available; test results are reported with the limitations above.

## 8. Files and evidence reviewed

- [H6-CLOSE-01 audit](./AI-MODEL-DEVELOPMENT-TRAINING-CLOSURE-AUDIT.md)
- [`AIModelManager.cs`](../Systems/AIModels/AIModelManager.cs)
- [`AIModelDepartmentAssignmentManager.cs`](../Systems/AIModels/AIModelDepartmentAssignmentManager.cs)
- [`AIModelTaskAssignment.cs`](../Systems/AIModels/AIModelTaskAssignment.cs)
- [`AIModelTrainingProgressionProcessor.cs`](../Systems/AIModels/AIModelTrainingProgressionProcessor.cs)
- [`AIModelTrainingWorkRouter.cs`](../Systems/AIModels/AIModelTrainingWorkRouter.cs)
- [`AIModelTrainingContributionProcessor.cs`](../Systems/AIModels/AIModelTrainingContributionProcessor.cs)
- [`AIModelTrainingProgressionTests.cs`](../Tests/AIModelTrainingProgressionTests.cs)
- [`AIModelTrainingContributionTests.cs`](../Tests/AIModelTrainingContributionTests.cs)
- [`AIModelManagementTests.cs`](../Tests/AIModelManagementTests.cs)
- [`TestRunner.cs`](../Tests/TestRunner.cs), [`TestRunner.csproj`](../Tests/TestRunner.csproj)
- [H6-C2 joint progression report](../PHASE-7D-H6-C-Atomic-Joint-Weekly-Progression.md)
- [H6-E department routing report](../PHASE-7D-H6-E-Department-Bound-Work-Routing.md)
- [H6-E production allocation policy report](../PHASE-7D-H6-E-Production-Automatic-Work-Allocation-Policy.md)

## Final status

H6-C2 and H6-E are **DEFERRED OUT OF PHASE 6**. The weekly publication exception-safety correction is **REQUIRED PHASE 6 CLOSURE WORK**. The next task is **H6-CLOSE-03 — Make Phase 6 weekly training publication exception-safe**.

This is a documentation-only decision record. No implementation or test execution occurred.
