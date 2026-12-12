# AIS-BE-05 — First Capability Reselection

## Executive decision

**Outcome B — NO APPROVED CAPABILITY.**

No candidate currently satisfies all five acceptance conditions: verified project-specific input, distinct player value, a legitimate supported AI Model role, safe integration, and locally testable core behavior.

The prior **AIS-BE-04 rejection of Design-Configuration Fit Review remains in force**. This task found no new target-verified evidence that changes its limitations. The repository does expose release and sales observations, and its model catalog includes a GameTesting-related model type; neither currently supplies an end-to-end AI Studio capability. Do not select or implement a candidate by expanding specializations, assuming unverified game APIs, or treating model assignment as intelligence.

## Evidence basis

Reviewed the requested documents:

- [AI-STUDIO-FIRST-CAPABILITY-DESIGN.md](AI-STUDIO-FIRST-CAPABILITY-DESIGN.md)
- [AI-STUDIO-PROJECT-CONTENT-INPUT-AUDIT.md](AI-STUDIO-PROJECT-CONTENT-INPUT-AUDIT.md)
- [AI-STUDIO-FIRST-CAPABILITY-DECISION.md](AI-STUDIO-FIRST-CAPABILITY-DECISION.md)
- [AI-STUDIO-BACKEND-STATUS.md](AI-STUDIO-BACKEND-STATUS.md)

The configured game assembly reference remains unavailable, and the prior decision records that the local assembly copies are not proven to match the configured/supported target. This reselection therefore uses repository-backed integration and model contracts; it does not promote local-copy-only vanilla observations to target facts.

Relevant current boundaries:

- [VanillaAIStudioProjectResolver.cs](../Systems/AIModels/VanillaAIStudioProjectResolver.cs) resolves project identity, owner, and lifecycle; it does not expose a project-content contract.
- [AIStudioAssignmentManager.cs](../Systems/AIModels/AIStudioAssignmentManager.cs) requires an in-development project for active assignment operations. Its historical assignment path is read-only and is not execution authorization.
- [AIStudioRuntimeComposition.cs](../Systems/AIModels/AIStudioRuntimeComposition.cs) composes assignments and validation only; it creates no capability executor.
- [AIStudioWorkCategory.cs](../Systems/AIModels/AIStudioWorkCategory.cs) maps only Graphics, Programming-to-Technical, and Audio in `CreateInitial`.
- [AIModelVersion.cs](../Systems/AIModels/AIModelVersion.cs) provides exact version provenance and an immutable technology snapshot, not inference behavior. Production does not register technology definitions/progression policies, as documented in the backend status.

## Candidate comparison

| Candidate | Verified input and source boundary | Vanilla/player-value comparison | Model role and safety | Local testability | Result |
|---|---|---|---|---|---|
| Static Analysis / Code Synthesis | No source tree, code snapshot, or supported source provider is exposed by the production project resolver. `gameScript.beschreibung` is not source code ([project-content audit](AI-STUDIO-PROJECT-CONTENT-INPUT-AUDIT.md)). | No verified input or new in-game action exists. | Programming is an eligible workflow specialization, but there is no inference runtime; a deterministic rule engine would be identical across model versions. No source-import or vanilla mutation boundary is supported. | A parser/rule engine could have pure local tests, but tests over fabricated source would not verify a real project input. | **Not viable now** |
| Texture/Material or Audio analysis/generation | No project-owned texture/material set, audio sample, or PCM input is exposed through a verified production boundary ([project-content audit](AI-STUDIO-PROJECT-CONTENT-INPUT-AUDIT.md)). | No project artifact exists for a player-facing result; an asset report or placeholder output would not be a capability. | Graphics/Audio assignments do not provide generation or analysis behavior. No production technology gate is registered. | Pure processing could be tested if actual bounded inputs existed; the missing input and consumer are decisive. | **Not viable now** |
| Design-Configuration Fit Review | Structured design fields were observed in a local assembly copy, but that copy is not confirmed as the configured target; no production content adapter exists. | AIS-BE-04 rejected it. The identical local copies showed genre feedback and bulk matching-feature selection, but those observations remain target-unverified. Do not reverse the rejection without new target evidence and a distinct action. | `Gameplay` is not mapped by the initial AI Studio workflow catalog. Neither version nor snapshot currently affects analysis. | A pure fit calculation could be unit-tested, but that would not resolve target provenance, duplication, or model semantics. | **Rejected; remains rejected** |
| Game-testing / QA advisor | The model catalog defines `ai-model.game-intelligence` using `AIModelSkillIds.GameTesting` ([AIModelCatalog.cs](../Systems/AIModels/AIModelCatalog.cs), [AIModelType.cs](../Systems/AIModels/AIModelType.cs), [AIModelSkillIds.cs](../Systems/AIModels/AIModelSkillIds.cs)). No verified production project QA-result input is exposed by the resolver or release/sales observers. | No repository-backed comparison establishes an unmet player action that an AI Studio QA advisor could provide. | This is the closest existing specialization concept, but `CreateInitial` does not map it to an AI Studio workflow; there is no execution behavior or result contract. Do not add a mapping merely to force viability. | A deterministic QA rules service could be tested locally only after a genuine input and exact rule semantics were defined. | **Not viable now** |
| Release/sales trend or price advisor | The repository has real project-keyed observations: [GameReleasePatch.cs](../Patches/Sales/GameReleasePatch.cs) publishes release metadata; [GameSalesPatch.cs](../Patches/Sales/GameSalesPatch.cs) observes sales deltas; [ModEvents.cs](../Core/Events/ModEvents.cs) defines immutable event payloads. | A distinct advice outcome is possible in principle, but no target-verified vanilla comparison establishes a gap. Existing game sales data alone does not establish a new capability. | Sales occur after release, when the AI Studio binding is inactive; historical assignments cannot authorize execution. The event payloads have no campaign/owner identity, and the sales patch does not filter to player-owned games. No market specialization or technology rule is registered. | A pure calculation over supplied event records is testable, but that cannot verify a safe, correctly attributed, durable live input path. | **Fails lifecycle, model, and integration conditions** |
| Project scheduling / production planner | No verified production API supplies project-specific schedule, staffing, or production state to AI Studio. The known release/sales events are too late or too narrow for a development planner. | No distinct action is established from repository evidence. | No supported scheduling/production specialization or technology behavior exists; applying advice to vanilla state would require an unverified mutation path. | A planner could be tested over a designed data contract, but that would test fabricated inputs. | **Not viable now** |

### Release/sales event details

`GameSalesPatch.SellGame_Prefix` snapshots cumulative vanilla counters and its postfix publishes positive deltas for a `gameId`; `GameReleasedEvent` includes a player-game flag, but `GameSalesRecordedEvent` does not include campaign or owner identity. Repository usage shows `StorefrontManager` consumes release events for deduplicated tracking and digital-sales events for deterministic storefront allocation; no production AI Studio or sales-analysis consumer was found. The aggregate sales event has no production subscriber in the current repository.

This is useful telemetry for existing mod features, not an execution-ready AI Studio input. A market analyzer would need campaign/owner attribution, history capture and retention, a new capability consumer, and an allowed lifecycle policy. Those changes cannot be inferred from the current event DTOs, and an inactive historical binding cannot be reused as authorization.

## Model-role conclusion

The catalog's `ai-model.game-intelligence` model is associated with the `GameTesting` skill and `ai-application.game-intelligence`. That is evidence of a model identity in the AI Model simulation, **not** evidence that AI Studio can assign it to a workflow or execute a QA capability.

For the alternatives:

- **Eligibility/provenance only:** available for supported assignments, but does not make an otherwise generic calculation meaningfully model-driven.
- **Specialization-specific capability:** Graphics, Programming/Technical, and Audio are mapped. GameTesting/GameIntelligence is not mapped to an AI Studio workflow, and no candidate has a verified supported input plus behavior.
- **Technology snapshot behavior:** snapshots are immutable provenance, but production progression is not wired and no stable, named technology behavior exists for these candidates.
- **Current result:** no legitimate model role is established for any candidate that also meets input and player-value requirements.

No inference, multiplier, or artificial specialization is proposed.

## Integration and safety constraints

1. Keep AIS-BE-04's Design-Configuration Fit Review rejection unchanged.
2. Do not execute against released/shelved projects through historical assignments. Active project and ownership validation remains mandatory.
3. Do not infer project ownership from a sales event's numeric `GameId`; the current sales event lacks campaign/owner identity, and its producer does not attach an ownership flag.
4. Do not add vanilla save writes or call unverified mutation APIs. The sales/release Harmony patches are observers; their event publication does not provide an AI Studio effect boundary.
5. Do not treat test DTOs or synthetic source/media as proof that a live project input exists.
6. Reverify any external game API against the configured supported assembly before relying on it; the current configured assembly path has not been verified.

## Local testability

Local testability by itself is insufficient:

- DTO validation and pure calculations over immutable records can be tested without launching MGT2.
- Existing event tests cover event payloads and some storefront handling, not AI Studio capability authorization, persistent sales history, or model-dependent behavior.
- A test using hand-built sales records could validate arithmetic but would not prove ownership attribution, active lifecycle, or a supported player outcome.
- No local tests or builds were run for this read-only decision task.

## Remaining blockers

- No candidate currently combines a supported project-specific input with a distinct vanilla-external player action.
- No current candidate has a meaningful supported model behavior. The closest GameTesting specialization is not connected to an AI Studio workflow.
- Sales observations become useful after release, while AI Studio's active project operations require `InDevelopment`; the event stream is not a campaign-scoped durable history.
- The configured `Assembly-CSharp.dll` target remains unverified, limiting claims about external vanilla APIs.

## Recommended next step

**Stop first-capability implementation planning.** Do not start a vertical slice or a technology-gate task. Reopen candidate selection only when new evidence supplies all three missing foundations together: a target-verified project input, an unmet player action distinct from vanilla, and an existing/approved model behavior that does more than identify or gate the request. If no such evidence appears, record that AI Studio has no approved first capability and defer execution work.

## Scope confirmation

This was a read-only investigation. No source files, persistence schemas, or vanilla data were changed. No game was launched; no tests, builds, Unity/Harmony integration tests, dependency installation, or TestRunner repair were performed.
