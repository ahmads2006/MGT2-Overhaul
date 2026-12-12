# H6-D2 — AIModels Persistence Hardening

## Initial Audit Findings and Proposed Changes

The audit traced the `AIModels` SaveKey from `CampaignIdentityManager` through capture, schema-v7 serialization, staged deserialization, AI Studio restoration, publication, and the `SaveManager` lifecycle. The findings below are tied to the current implementation; they are not theoretical risks.

### Concrete failure windows

1. **Load clears active state before validating input.** `CampaignIdentityManager.LoadData` clears its campaign identity and resets both `AIModelManager` and `AIStudioAssignmentManager` before checking the outer envelope, company identity, schema payload, or AI Studio section. A malformed payload, identity mismatch, missing company, technology-catalog exception, or validation rejection therefore removes the active AIModels state before rejection.
2. **Candidate staging can throw.** `AIModelManager.TryStageLoad` calls the technology-catalog provider and parsing/AI Studio staging without an exception boundary. Exceptions escape the SaveKey owner after its eager reset. The SaveManager catches system-load exceptions and continues, so this may appear as a successful overall sidecar load with the AIModels state absent.
3. **AI Studio failure is published as partial success.** When embedded AI Studio validation fails, `TryStageLoad` returns success with empty staged AI Studio state and the raw failed AI Studio payload retained. `CampaignIdentityManager.LoadData` then publishes model data and the empty AI Studio state, reporting the restoration error separately.
4. **Publication mutates live collections incrementally.** `AIModelManager.PublishState` clears and repopulates model, project, contribution, technology, and task collections in sequence. Task restoration allocates and validates additional state during that sequence. An exception can expose a partially replaced manager state. `AIStudioAssignmentManager.PublishState` prebuilds dictionaries, but then clears and repopulates its active dictionaries rather than swapping complete replacements.
5. **Save capture is not one joint AIModels/AI Studio snapshot.** `AIModelManager.SaveState(studio, ...)` captures AIModels under the manager lock, releases it, and then captures AI Studio under its separate lock. Both captures are detached copies, but concurrent mutation can make the embedded sections reflect different instants.
6. **SaveManager has a system-level save limitation.** `SaveManager.SaveCurrent` catches each SaveKey's capture/serialization exception, continues collecting other SaveKeys, and may write an envelope without the failed SaveKey. This task will keep AIModels failures explicit and will not produce an empty success-shaped payload; changing global SaveManager behavior is outside scope.
7. **Lock-order audit.** AIModels task operations use the manager lock. AI Studio operations validate model/project context before taking the AI Studio lock; no inspected path nests the AI Studio lock and manager lock in reverse order. A fixed manager-then-AI-Studio lock order can therefore coordinate the narrow capture/publication boundary without adding a global lock.

### Proposed narrow changes

- Capture manager and embedded AI Studio DTOs together under the existing manager-then-studio lock order, then serialize only detached state after releasing both locks.
- Clone state at serialization entry so mutable DTO dictionaries/arrays cannot affect the serializer after capture.
- Stage, validate, and prepare all replacement collections before acquiring publication locks. Publish completed AIModels and AI Studio replacements together while holding the same two locks.
- Remove eager resets from nonempty `LoadData` attempts. For the real SaveManager lifecycle, retain a detached pre-load AIModels snapshot in `BeforeSaveLoad`, since SaveManager resets registered systems before it dispatches the target payload; restore that snapshot if target-payload staging is rejected. Missing sidecars and new-game resets retain their existing reset behavior.
- Treat AI Studio validation failure as failure of the complete AIModels candidate, preserve the rejected payload for retry, and do not claim a partial restore.
- Catch and log candidate-construction exceptions at the AIModels owner boundary, retain the current/pre-load active state, and preserve the rejected input. Do not return an empty payload on capture failure.
- Preserve the v7 schema, all migration paths, Phase 6 consumption semantics, and technology-catalog validation. No SaveManager-wide, weekly progression, intake, or settlement changes are proposed.

## Implementation Results

### Files changed

- `Systems/AIModels/CampaignIdentityManager.cs`
- `Systems/AIModels/AIModelManager.cs`
- `Systems/AIModels/AIModelManagerPersistence.cs`
- `Systems/AIModels/AIStudioAssignmentManager.cs`
- `Systems/AIModels/AIModelDepartmentAssignmentManager.cs`
- `Tests/AIModelManagementTests.cs`
- `Tests/AIModelTaskContributionTests.cs`
- `Tests/AIModelTrainingContributionTests.cs`
- `Tests/AIModelTrainingProgressionTests.cs`
- `Tests/AIStudioPersistenceTests.cs`
- `Tests/PlayerCompanyContextTests.cs`
- `docs/reports/H6-D2-Persistence-Hardening.md`

### Snapshot and publication guarantees

- `AIModelManager.SaveState` now captures AIModels and embedded AI Studio while holding the existing manager lock followed by the AI Studio lock. Serialization happens after the locks are released.
- The manager state DTO copies collection contents at capture, and serialization takes another detached DTO snapshot at entry. Later mutations of live state do not change a captured payload. Existing deterministic serialization ordering remains intact.
- Restore parsing, cross-reference validation, and replacement-collection construction happen before publication. Manager dictionaries, ledgers, indexes, task maps, and AI Studio dictionaries are prepared before the locks are acquired.
- The campaign owner publishes prepared AIModels and AI Studio replacements while holding both locks in the audited manager-then-studio order. Readers using either manager lock cannot observe the intermediate assignments.
- Failed SaveManager loads restore the captured runtime evidence authority epoch, revision counters, settlement map, and work-allocation ledger in addition to the persisted collections.
- Nonempty failed candidates no longer reset active state. For SaveManager-driven loads, a prepared pre-load snapshot is captured in `BeforeSaveLoad` and restored if payload staging is rejected after SaveManager has reset systems or if the envelope load itself fails. Missing-sidecar and new-game reset semantics remain unchanged.
- Any embedded AI Studio failure rejects the complete AIModels candidate. The existing active model/AI Studio state remains intact, the restoration error remains observable, and the rejected input remains available through the existing rejected-payload save/retry path.

### Failure handling

- Exceptions during candidate construction are logged at the AIModels owner boundary, the candidate is rejected, and the captured/current runtime state is retained.
- Capture and serialization exceptions are not converted into valid empty AIModels payloads; they propagate from `SaveData`.
- Rejected payloads continue to be preserved by `CampaignIdentityManager.SaveData` and can be retried by replaying the payload after correcting the cause.
- AI Research Department state remains outside this SaveKey and is not cross-validated during deserialization.

### Verification

- Full TestRunner suite: **1,701 passed, 0 failed**.
- Focused persistence cases included in that run passed, covering detached/deterministic capture, explicit serialization failure propagation, failed SaveManager restore retaining pre-load runtime state, missing technology-catalog rejection without partial publication, v7 and older compatibility, Phase 6 consumption preservation, rejected task/training data, and all-or-nothing AI Studio restore/retry.
- Mod Release build: **succeeded**, 0 warnings, 0 errors (`dotnet build Mgt2Mod.csproj -c Release --no-restore`).
- TestRunner Release build: **succeeded**, 0 warnings, 0 errors (`dotnet build Tests\TestRunner.csproj -c Release --no-restore`).
- No game launch or in-game verification was performed.

### Remaining limitations

- `SaveManager.SaveCurrent` still catches a system's `SaveData` exception, continues collecting other SaveKeys, and may write an envelope without `AIModels`. This global behavior is unchanged by design; a failed AIModels capture is not made to look like an empty successful payload.
- If `BeforeSaveLoad` itself cannot capture/prepare the in-memory snapshot, SaveManager's existing lifecycle exception handling continues with its system reset. Fixing that system-wide reset/error policy requires a SaveManager change and remains outside this task.
- The AIModels and AI Studio snapshot is internally consistent at capture time. SaveManager does not hold their locks from `BeforeSaveLoad` through its subsequent reset; a concurrent gameplay mutation in that interval is not excluded without a broader lifecycle/concurrency change.
- The previously documented technology-catalog integration dependency remains: nonempty technology state cannot be restored unless the runtime catalog provider is available. The restore fails without partially publishing state; no fallback definitions were added.

### Scope confirmation

No weekly progression, technology intake, technology runtime activation, training settlement reconciliation, Phase 6 consumption behavior, or compute-capacity behavior was changed. The Phase 6 cumulative consumption ledger remains authoritative and was only captured/restored as existing persisted state.
