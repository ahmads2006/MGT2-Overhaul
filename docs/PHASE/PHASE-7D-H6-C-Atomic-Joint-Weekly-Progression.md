# Phase 7D-H6-C2 — Atomic Joint Weekly Progression

**Status:** Blocked before implementation; the transaction was not activated.  
**Source/test changes:** None for H6-C2. This report updates the prior H6-C blocker report to reflect the completed H6-C1 and H6-E source.  
**Runtime/in-game verification:** Not performed.

## 1. Initial source audit

The audit used the current source, including:

- `AIModelManager`, `AIModelDepartmentAssignmentManager`, typed task assignments, manager-owned technology registry, and H6-E routing.
- `AIModelWorkBudget`, automatic allocation contracts/ledger, technology objective/evidence/progression contracts, and `AIModelProjectTechnologyState`.
- Training contribution intake, `ProcessTrainingWeek`, its processor, technology state persistence boundary, `CampaignIdentityManager`, and `Plugin` composition.
- H6-A, H6-B, H6-C architecture reports, H6-C1, H6-E production allocation policy, and H6-E department-bound routing reports.
- Existing training progression, contribution, technology, assignment, and routing tests.

### Verified current architecture

- `AIModelManager` serializes existing training-week processing with its manager lock and stages training projects, consumption, assignments, and week marker before publishing them. `AIModelTrainingProgressionProcessor` remains the single weekly callback.
- H6-C1 has since added an in-memory manager-owned technology project registry and canonical typed task authority. The old H6-C blocker report's claim that technology state was not manager-owned is no longer accurate.
- H6-E has added a typed department/task router and exact live task/revision revalidation at training-contribution append time.
- The automatic allocation registry enforces exact `(PolicyId, PolicyVersion)` registration/resolution. No production policy or registry is composed in `Plugin`.
- The existing H4 evidence constructor accepts already-consumed training contributions; it is not valid evidence for technology-destined work.
- `AIModelManagerPersistence` remains state version 6 and persists neither the manager-owned technology registry, typed task lifecycle/bindings, nor the allocation ledger and its operation fingerprints.
- The accepted `AIModelTrainingContribution` identifies employee, department, project, model, and contribution value, but stores neither the routed task ID nor task revision. H6-E checks the task at intake, but does not bind that task identity into the durable contribution record.

## 2. Blocking findings and stop decision

The requirements cannot currently be met by a safe H6-C2 implementation without first resolving the following dependencies. No balancing rule, fallback, partial transaction, or persistence workaround was introduced.

### A. No approved/resolvable production allocation policy

The H6-E production allocation report explicitly leaves production policy selection blocked because no owner-approved rule chooses among simultaneous eligible training and technology destinations. `Plugin` does not register a policy. The manager's candidate staging API requires an exact policy, and standalone ledger publication deliberately returns `WeeklyIntegrationRequired`.

The current result/ledger contract also rejects empty decision sets (`Success` requires decisions and ledger validation rejects zero decisions), so it cannot represent the required valid no-op. Selecting a sorted-first destination, always preferring one class, or splitting work would invent the forbidden balancing rule.

**Required resolution:** approve a policy identity/version and allocation rule for multiple eligible training/technology destinations, including within-class destination choice, and authorize a valid no-op policy result. Until then, the weekly transaction must fail closed rather than use an implicit policy.

### B. Existing contributions lack the task identity required for the paused-task gate

The contribution record does not persist the task ID/revision that H6-E validated at acceptance. Existing `ProcessTrainingWeek` selects contributions by project and date and can consume them without revalidating their originating typed task. The manager therefore cannot safely distinguish work accepted for an Active task from work whose task was paused, reassigned, resumed at a new revision, or invalidated after intake.

Adding these fields to accepted contribution persistence requires changing the AIModels payload/serialization contract, which is H6-D scope. An in-memory side map would be lost at save/load and would not cover existing accepted contributions. Treating missing task identity as eligible would violate the requirement; silently dropping or redirecting those contributions would violate conservation/provenance.

**Required resolution:** H6-D must define and persist contribution task ID/revision provenance (including an explicit migration behavior for legacy contributions), or provide another durable authoritative binding before H6-C2 can gate consumption.

### C. Persistence is required before safely activating committed technology work

The manager-owned technology registry and task assignments are currently in-memory. H6-C2 would add technology allocations/evidence, objective progression, work ledger operations, and a joint week marker. None of that state is included in persistence. Activating technology progression without durable records would lose committed work and could allow replay after reload.

**Required resolution:** H6-D must persist the manager-owned technology registry, typed task state/bindings, technology work evidence and allocation provenance, ledger and idempotency fingerprints/revisions, and transaction marker under the existing AIModels SaveKey owner. No SaveKey or schema change was made here.

### D. The current weekly callback cannot safely remain a fallback after activation

The existing callback invokes training-only `ProcessTrainingWeek`, which consumes remaining contribution work directly. A joint path must replace that invocation with the transaction, not call training first and technology second. Since blockers A-C prevent a complete joint path, changing the callback now would either retain an unsafe bypass or stop established Phase 6 progression. The callback was not changed.

## 3. Transaction feasibility and accounting audit

The existing single `AIModelManager` lock is an appropriate future serialization boundary. The training path already demonstrates local candidate staging and one manager-owned publish section. The H6-B ledger has deterministic entries, revision checks, operation fingerprints, and staging. These pieces are not yet a joint transaction:

- The H6-B budget currently reports available, reserved, and training-consumed work. It has no separate committed-technology category; reserved currently reflects ledger allocations rather than a jointly published settlement.
- The current training weekly processor consumes remaining contribution value without applying automatic allocation decisions.
- The standalone allocation candidate cannot be committed independently.
- H4 technology allocations are based on consumed-training evidence, so they cannot prove exclusive technology allocations.
- The allocation input/result lacks a valid no-op outcome.

Consequently, the required invariant

`ContributionValue = AvailableWork + TrainingConsumedWork + TechnologyCommittedWork + InFlightReservedWork`

cannot yet be established end-to-end. No source was changed to claim otherwise.

## 4. Planned transaction ownership and sequencing

No H6-C2 transaction implementation was made. Once blockers are resolved, the single manager operation must run under `AIModelManager`'s synchronization boundary and stage, validate, and publish all affected model, technology, ledger, contribution accounting, task eligibility, and week-marker candidates together. Policy evaluation must use immutable input and exact registered identity. Revalidation and all failure-prone work must occur before the commit section. The old training-only callback must not be a fallback for a joint transaction failure.

Technology evidence must originate only from the joint policy's technology-destination decisions and carry exact contribution, department, task ID/revision, objective, project, campaign/company, week, and policy identity. It must not be derived from H6-A training-consumption receipts. Prior committed evidence must remain historical if an objective is cancelled.

## 5. H6-D persistence boundary

State introduced by H6-C2 that H6-D must persist includes:

- Manager-owned technology project aggregates and objective lifecycle/progression history.
- Typed task IDs, revisions, lifecycle, active department bindings, and task-owned accumulated progress/provenance.
- Task ID/revision provenance on accepted contributions, with explicit handling of legacy records.
- Technology-work evidence and immutable allocation records linked to exact task/objective/week/policy identities.
- Work-allocation ledger entries, operation IDs/fingerprints, revision and settlement state.
- The joint weekly processing marker and any replay-protection state.

`CampaignIdentityManager` must remain the sole owner of the AIModels SaveKey. This task made no persistence or schema changes and makes no save/load compatibility claim for this unimplemented state.

## 6. Runtime and compatibility status

- No second weekly callback, technology processor, manager, persistence owner, or allocation ledger was added.
- `Plugin` composition and the existing Phase 6 weekly callback were left unchanged.
- Phase 5 vanilla research behavior was not changed.
- Phase 6 contribution mathematics, compute capacity semantics, project progression, and consumption behavior were not changed.
- H6-A receipts retain their consumed-training meaning.
- H6-C1 task/technology ownership and H6-E routing remain in place.

## 7. Files changed

Modified:

- `PHASE-7D-H6-C-Atomic-Joint-Weekly-Progression.md` — updated this report to account for the current H6-C1/H6-E implementation and verified blockers.

No H6-C2 production source, tests, project files, runtime composition, or persistence schemas were changed.

## 8. Validation

Current repository baseline (not H6-C2 transaction validation):

- `dotnet run --project Tests\TestRunner.csproj --configuration Release` — **1,649 passed, 0 failed**.
- `dotnet build Mgt2Mod.csproj --configuration Release` — succeeded, **0 warnings, 0 errors**.
- `dotnet build Tests\TestRunner.csproj --configuration Release` — succeeded, **0 warnings, 0 errors**.

No H6-C2 focused tests were added because no transaction was implemented. Automated baseline results do not verify atomic joint progression.

## 9. Remaining blockers and completion status

H6-C2 remains **not implemented**. Proceed only after:

1. Owner approval of the exact production allocation policy identity/version, balancing rule, and valid no-op behavior.
2. H6-D durable task-bound contribution provenance, with defined legacy migration behavior.
3. H6-D persistence and replay protection for technology progress, allocations/evidence, ledger, and weekly marker.

After those dependencies are resolved, implement and test the single manager-owned joint transaction and replace the old training-only weekly route atomically. Do not begin H6-D as part of this task.

No in-game testing was performed.
