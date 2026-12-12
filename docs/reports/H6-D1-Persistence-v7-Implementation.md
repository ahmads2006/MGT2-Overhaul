# H6-D1 — Persistence v7 Implementation Report

## Summary

Implemented AIModels inner persistence schema v7 under the existing `AIModels` SaveKey and campaign payload. The v7 serializer now captures the typed task assignments, task-bound contribution provenance, and technology-project state that were previously omitted. Deserialization stages these records, validates stable identities and references within the payload, and returns a complete manager state only after validation succeeds.

The outer campaign identity and sidecar envelope are unchanged. `CampaignIdentityManager` remains the sole AIModels save/load owner. No vanilla save format, `SaveManager` behavior, weekly processing, technology intake, or Phase 6 consumption behavior was changed.

## Files created or modified

- `Systems/AIModels/AIModelManagerPersistence.cs` — advances inner `StateVersion` to 7, includes new sections in deterministic serialization, and hands new data to the staged v7 parser.
- `Systems/AIModels/AIModelManagerPersistenceV7.cs` — added serializers and validators for task assignments, task contributions, technology states/objectives/evidence/progression records, and migration defaults.
- `Systems/AIModels/AIModelManager.cs` — captures/publishes the new persisted state and accepts an optional runtime technology-catalog provider for restore.
- `Systems/AIModels/AIModelTaskAssignment.cs` — adds validated reconstruction of stable task identities.
- `Systems/AIModels/AIModelDepartmentAssignmentManager.cs` — captures and restores typed task assignments.
- `Systems/AIModels/AIModelProjectTechnologyState.cs` — exposes persistence-only snapshots and a restoration factory for existing technology state.
- `Tests/AIModelTaskContributionTests.cs` — adds v7 round-trip, evidence, migration, optional-field, malformed-input, and determinism coverage.
- `Tests/AIModelManagementTests.cs`
- `Tests/AIModelTrainingContributionTests.cs`
- `Tests/AIModelTrainingProgressionTests.cs`
- `Tests/AIStudioPersistenceTests.cs`
- `Tests/AIStudioRuntimeCompositionTests.cs` — update emitted-schema assertions from v6 to v7.
- `docs/reports/H6-D1-Persistence-v7-Implementation.md` — this report.

## Schema v7 data structure

The existing v6 root fields are retained:

- `StateVersion`, model/project sequences, base compute capacity, processed training-week identity.
- `Models`, `Projects`, and legacy `Assignments`.
- `TrainingContributions` and the authoritative `TrainingContributionConsumption` ledger.
- Embedded `AIStudio` state.

V7 adds:

- **`Tasks`**: stable task ID/type, campaign/company, project/model/specialization, source version, optional objective, current lifecycle state/reason, department binding, and revision.
- **`TaskContributions`**: contribution/source IDs, ownership, room/employee, work date, task ID/revision, task type and destination, accepted value, skill snapshot, processor version, and `IsLegacyUnbound`.
- **`TechnologyProjects`**: project/model ownership and source-version identity; baseline/candidate state sets; objectives and policy-version references; evidence limits and allocations; and progression records with stable operation/allocation IDs and before/after state.

Collections are emitted in stable order. Runtime catalogs, locks, caches, delegates, revisions used only as process-local concurrency tokens, and temporary processing state are not serialized. Separate AI Research Department and selection records remain owned by their existing SaveKeys.

The current task domain stores each task's current lifecycle state and revision, but does not keep a transition-history collection. V7 persists the represented current state/reason/revision; it does not fabricate history.

## Migration and compatibility

- **v6 → v7:** preserves all existing model/project/assignment data, Phase 6 contribution records and cumulative consumption, compute capacity, processed-week identity, and embedded AIStudio payload. New sections default to empty when absent.
- Existing legacy Phase 6 contributions with no corresponding task-bound record are represented as `IsLegacyUnbound = true`, with null task ID and revision. Their destination is retained from the legacy contribution. No task identity is guessed.
- V7 serialization also emits an explicit legacy-unbound wrapper for a Phase 6 contribution that has no task-bound counterpart in manager state.
- **v1–v5:** existing version-specific model/project/contribution/evaluation/consumption/AIStudio migration paths remain in place. The established v1–v3 deterministic reconstruction of missing consumption remains unchanged; it is not represented as exact historical task provenance.
- Unknown/future inner versions and malformed/inconsistent typed records fail staged deserialization. Existing campaign-identity handling remains responsible for preserving rejected payloads; no partial typed state is published.

## Training settlement semantics

No separate training-consumed settlement total is serialized. V7 preserves accepted contribution provenance and the existing Phase 6 cumulative consumption ledger exactly; that ledger remains the authority for actual training consumption. A future settlement projection can be derived from those records and values without introducing a second mutable training counter.

The current technology/terminal settlement API has mutable in-memory totals but no durable operation-fact contract. Those totals are not persisted by this task. No reconciliation, replay, or idempotent settlement behavior was added.

## Validation and catalog limitation

V7 validation checks task identity against its stable task ID, campaign/company ownership, project/model/source-version references, lifecycle invariants, active department uniqueness, assignment consistency, contribution destination and task revision, source and contribution uniqueness, technology catalog references, objective/policy version fields, evidence limits against Phase 6 consumption, evidence allocation bounds, progression-record references, and candidate state against progression history. It deliberately does not validate department IDs against another SaveKey during deserialization.

**Known integration dependency:** technology state can be restored only with the runtime `AIModelTechnologyCatalog` used to interpret its IDs and state levels. `AIModelManager` now accepts an optional catalog provider for staged restore, but the current `Plugin` composition does not supply one because it does not register a runtime technology catalog. Consequently, a nonempty technology section loaded through that current composition is rejected before publication and remains subject to existing payload-preservation behavior. The catalog must be supplied by the later technology-runtime integration before saves containing technology state can be restored in-game; this task intentionally does not invent definitions or wire technology activation.

Additionally, contribution-settlement totals and work-allocation reservation state remain outside this schema task: there are no durable settlement operation facts, and allocation reservation/commit behavior is explicitly out of scope.

## Verification

Focused suites, all run after the final changes:

| Suite | Result |
|---|---:|
| V7 typed-task, contribution, technology/evidence persistence (`--ai-model-task-contribution-only`) | 43 passed, 0 failed |
| Phase 6 training contribution/persistence (`--ai-model-training-only`) | 54 passed, 0 failed |
| Phase 6 progression/persistence (`--ai-model-training-progression-only`) | 60 passed, 0 failed |
| AIStudio persistence and migrations (`--ai-studio-persistence-only`) | 24 passed, 0 failed |
| AI model management/persistence (`--ai-model-management-only`) | 53 passed, 0 failed |
| Full TestRunner suite | **1,697 passed, 0 failed** |

Release builds:

- Mod (`Mgt2Mod.csproj`): succeeded, 0 warnings, 0 errors.
- TestRunner (`Tests\TestRunner.csproj`): succeeded, 0 warnings, 0 errors.

No game launch or in-game verification was performed.

## Scope confirmation

No joint Phase 6 + technology weekly progression, technology-development work intake, `WochenUpdates()` ordering, `WORK_Forschung`/Harmony patch, settlement reconciliation, work-allocation reservation/commit behavior, Phase 6 consumption semantics, SaveManager-wide behavior, department SaveKey, AIStudio concurrency, or gameplay activation was changed.
