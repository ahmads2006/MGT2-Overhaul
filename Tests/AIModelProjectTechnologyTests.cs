using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIModels;
using MGT2_OverhaulMod.Systems.AIResearch;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIModelProjectTechnologyTests
    {
        private const string Graphics = "ai-model.graphics";
        private const string Programming = "ai-model.programming";
        private const string Binary = "ai-technology.project-binary";
        private const string Progressive = "ai-technology.project-progressive";
        private const string ResearchRequired = "ai-technology.project-research";
        private const string ResearchNode = "ai.foundation.computation";
        private const string PolicyId = "ai-technology-policy.test";

        public static void Run(TestRunner.TestContext context)
        {
            ObjectiveValidation(context);
            ObjectiveLifecycle(context);
            StagedStateAndEvidence(context);
            ProgressionPolicyAndAtomicity(context);
        }

        private static void ObjectiveLifecycle(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture();
            var unavailableRegistry = new AIModelTechnologyProgressionPolicyRegistry();
            AIModelProjectTechnologyResult blocked =
                fixture.State.TryCreateObjectiveForLiveProject(
                    fixture.Project,
                    fixture.Model,
                    "objective-lifecycle-blocked",
                    Binary,
                    AIModelTechnologyOperationKind.Acquire,
                    new AIModelTechnologyState(false, 0),
                    1,
                    PolicyId,
                    1,
                    fixture.Evaluator,
                    null,
                    unavailableRegistry);
            context.Assert(blocked.Succeeded &&
                    blocked.Objective.Status == AIModelTechnologyObjectiveStatus.Blocked &&
                    blocked.Objective.LifecycleReason ==
                        AIModelTechnologyObjectiveLifecycleReason.PolicyUnavailable,
                "AIModelProjectTechnologyLifecycle: missing exact policy creates an explicitly blocked objective");

            AIModelTechnologyProgressionPolicyRegistry availableRegistry =
                CreatePolicyRegistry(1m, 1);
            AIModelProjectTechnologyResult activated =
                blocked.State.TryRefreshObjectiveAvailability(
                    blocked.Objective.ObjectiveId,
                    fixture.Project,
                    fixture.Model,
                    availableRegistry);
            AIModelProjectTechnologyResult cancelled =
                activated.State.TryCancelObjective(activated.Objective.ObjectiveId);
            AIModelProjectTechnologyResult terminalRefresh =
                cancelled.State.TryRefreshObjectiveAvailability(
                    cancelled.Objective.ObjectiveId,
                    fixture.Project,
                    fixture.Model,
                    availableRegistry);
            context.Assert(activated.Objective.Status == AIModelTechnologyObjectiveStatus.Active &&
                    activated.Objective.LifecycleReason == AIModelTechnologyObjectiveLifecycleReason.None &&
                    cancelled.Objective.Status == AIModelTechnologyObjectiveStatus.Cancelled &&
                    cancelled.Objective.LifecycleReason ==
                        AIModelTechnologyObjectiveLifecycleReason.ExplicitlyCancelled &&
                    terminalRefresh.Objective.Status == AIModelTechnologyObjectiveStatus.Cancelled,
                "AIModelProjectTechnologyLifecycle: exact policy reactivates blocked objective and cancellation is terminal");

            AIModelProjectTechnologyResult wrongLiveProject =
                blocked.State.TryRefreshObjectiveAvailability(
                    blocked.Objective.ObjectiveId,
                    AIModelTrainingProject.CreateInitialDevelopment(
                        "project-other",
                        fixture.Model),
                    fixture.Model,
                    availableRegistry);
            context.Assert(wrongLiveProject.Succeeded &&
                    wrongLiveProject.Objective.Status == AIModelTechnologyObjectiveStatus.Invalidated &&
                    wrongLiveProject.LifecycleReason ==
                        AIModelTechnologyObjectiveLifecycleReason.ProjectIdentityChanged &&
                    wrongLiveProject.State.ProgressionRecords.Count == 0,
                "AIModelProjectTechnologyLifecycle: project identity mismatch invalidates without discarding history");

            AIModelImprovementFixture improvement = CreateImprovementFixture();
            AIModelProjectTechnologyResult createdImprovementState =
                AIModelProjectTechnologyState.Create(
                    improvement.Project,
                    improvement.Model,
                    improvement.Baseline,
                    CreateModelCatalog(),
                    improvement.TechnologyCatalog);
            AIModelProjectTechnologyResult improvementObjective =
                createdImprovementState.State.TryCreateObjectiveForLiveProject(
                    improvement.Project,
                    improvement.Model,
                    "objective-stale-source",
                    Binary,
                    AIModelTechnologyOperationKind.Acquire,
                    new AIModelTechnologyState(false, 0),
                    1,
                    PolicyId,
                    1,
                    new AIModelTechnologyRequirementEvaluator(
                        improvement.TechnologyCatalog),
                    null,
                    availableRegistry);
            AIModelTrainingProject staleSourceProject =
                AIModelTrainingProject.Restore(
                    improvement.Project.ProjectId,
                    improvement.Model.ModelId,
                    improvement.Model.CampaignId,
                    improvement.Model.OwnerCompanyId,
                    AIModelTrainingProjectKind.Improvement,
                    2,
                    AIModelTrainingProjectState.Training,
                    null);
            AIModelProjectTechnologyResult invalidated =
                improvementObjective.State.TryRefreshObjectiveAvailability(
                    improvementObjective.Objective.ObjectiveId,
                    staleSourceProject,
                    improvement.Model,
                    availableRegistry);
            context.Assert(improvementObjective.Succeeded &&
                    invalidated.Objective.Status == AIModelTechnologyObjectiveStatus.Invalidated &&
                    invalidated.LifecycleReason ==
                        AIModelTechnologyObjectiveLifecycleReason.SourceVersionStale &&
                    invalidated.State.ProgressionRecords.Count == 0,
                "AIModelProjectTechnologyLifecycle: stale improvement source invalidates rather than redirecting to a newer version");

            var mutableRegistry = new AIModelTechnologyProgressionPolicyRegistry();
            var mutablePolicy = new MutableIdentityPolicy(PolicyId, 1);
            mutableRegistry.TryRegister(mutablePolicy, out _);
            mutablePolicy.Id = "ai-technology-policy.changed";
            context.Assert(!mutableRegistry.TryResolve(
                    PolicyId,
                    1,
                    out _,
                    out bool registered) &&
                    registered,
                "AIModelProjectTechnologyPolicy: changed policy identity fails exact-version resolution closed");
        }

        private static void ObjectiveValidation(TestRunner.TestContext context)
        {
            Fixture empty = CreateFixture();
            AIModelProjectTechnologyResult binary = CreateObjective(
                empty,
                "objective-binary",
                Binary,
                AIModelTechnologyOperationKind.Acquire,
                new AIModelTechnologyState(false, 0),
                1);
            AIModelProjectTechnologyResult progressiveAcquire = CreateObjective(
                empty,
                "objective-progressive-acquire",
                Progressive,
                AIModelTechnologyOperationKind.Acquire,
                new AIModelTechnologyState(false, 0),
                1);
            context.Assert(binary.Succeeded && progressiveAcquire.Succeeded,
                "AIModelProjectTechnology: create binary and progressive acquisition objectives");

            Fixture developed = CreateFixture(new[]
            {
                Pair(Progressive, new AIModelTechnologyState(true, 2))
            });
            AIModelProjectTechnologyResult advance = CreateObjective(
                developed,
                "objective-progressive-advance",
                Progressive,
                AIModelTechnologyOperationKind.Advance,
                new AIModelTechnologyState(true, 2),
                3);
            context.Assert(advance.Succeeded &&
                    advance.Objective.TargetDevelopmentLevel == 3 &&
                    advance.Objective.SourceVersionNumber == developed.Project.SourceVersionNumber,
                "AIModelProjectTechnology: create progressive next-level objective with captured project identity");

            AIModelProjectTechnologyResult unknown = CreateObjective(
                empty,
                "objective-unknown",
                "ai-technology.unknown",
                AIModelTechnologyOperationKind.Acquire,
                new AIModelTechnologyState(false, 0),
                1);
            AIModelProjectTechnologyResult invalidStep = CreateObjective(
                developed,
                "objective-invalid-step",
                Progressive,
                AIModelTechnologyOperationKind.Advance,
                new AIModelTechnologyState(true, 2),
                4);
            AIModelProjectTechnologyResult atMaximum = CreateObjective(
                CreateFixture(new[]
                {
                    Pair(Progressive, new AIModelTechnologyState(true, 4))
                }),
                "objective-at-maximum",
                Progressive,
                AIModelTechnologyOperationKind.Advance,
                new AIModelTechnologyState(true, 4),
                5);
            AIModelProjectTechnologyResult stale = CreateObjective(
                developed,
                "objective-stale",
                Progressive,
                AIModelTechnologyOperationKind.Advance,
                new AIModelTechnologyState(true, 1),
                2);
            AIModelProjectTechnologyResult duplicateAcquire = CreateObjective(
                CreateFixture(new[]
                {
                    Pair(Binary, new AIModelTechnologyState(true, 1))
                }),
                "objective-duplicate-acquire",
                Binary,
                AIModelTechnologyOperationKind.Acquire,
                new AIModelTechnologyState(true, 1),
                1);
            AIModelProjectTechnologyResult unmetResearch = CreateObjective(
                empty,
                "objective-unmet-research",
                ResearchRequired,
                AIModelTechnologyOperationKind.Acquire,
                new AIModelTechnologyState(false, 0),
                1,
                researchStates: States(ResearchNode, AIResearchPrerequisiteStatus.NotCompleted));
            context.Assert(unknown.Status == AIModelProjectTechnologyStatus.UnknownTechnology &&
                    invalidStep.Status == AIModelProjectTechnologyStatus.InvalidObjective &&
                    atMaximum.Status == AIModelProjectTechnologyStatus.MaximumLevelReached &&
                    stale.Status == AIModelProjectTechnologyStatus.StaleExpectedState &&
                    duplicateAcquire.Status == AIModelProjectTechnologyStatus.TechnologyAlreadyAcquired &&
                    unmetResearch.Status == AIModelProjectTechnologyStatus.RequirementsNotSatisfied,
                "AIModelProjectTechnology: reject unknown, illegal, stale, duplicate, and prerequisite-blocked objectives");

            Fixture mismatchFixture = CreateFixture();
            AIModelProjectTechnologyResult wrongSpecialization = mismatchFixture.State
                .TryCreateObjective(
                    "objective-wrong-specialization",
                    "ai-technology.programming-only",
                    AIModelTechnologyOperationKind.Acquire,
                    new AIModelTechnologyState(false, 0),
                    1,
                    PolicyId,
                    1,
                    mismatchFixture.Evaluator,
                    null);
            context.Assert(wrongSpecialization.Status ==
                    AIModelProjectTechnologyStatus.UnknownTechnology,
                "AIModelProjectTechnology: unregistered specialization-specific technology is rejected");
            AIModelProjectTechnologyResult mismatchedEvaluator =
                mismatchFixture.State.TryCreateObjective(
                    "objective-mismatched-evaluator",
                    Binary,
                    AIModelTechnologyOperationKind.Acquire,
                    new AIModelTechnologyState(false, 0),
                    1,
                    PolicyId,
                    1,
                    new AIModelTechnologyRequirementEvaluator(
                        CreateTechnologyCatalog()),
                    null);
            context.Assert(mismatchedEvaluator.Status ==
                    AIModelProjectTechnologyStatus.InvalidObjective,
                "AIModelProjectTechnology: reject requirement evaluator bound to a different catalog");

            AIModelTechnologyCatalog programmingCatalog = CreateTechnologyCatalog(
                new[]
                {
                    Definition(
                        "ai-technology.programming-only",
                        AIModelTechnologyProgressionType.Binary,
                        1,
                        new[] { Programming }),
                    Definition(
                        "ai-technology.graphics-only",
                        AIModelTechnologyProgressionType.Binary,
                        1,
                        new[] { Graphics })
                });
            AIModelTechnologyStateSet emptyProgramming = AIModelTechnologyStateSet.Create(
                Array.Empty<KeyValuePair<string, AIModelTechnologyState>>(),
                programmingCatalog,
                true);
            AIModel model = new AIModel(
                "model-programming",
                CampaignId,
                CompanyId,
                Programming);
            AIModelTrainingProject project =
                AIModelTrainingProject.CreateInitialDevelopment("project-programming", model);
            AIModelProjectTechnologyState candidate = AIModelProjectTechnologyState.Create(
                project,
                model,
                emptyProgramming,
                CreateModelCatalog(),
                programmingCatalog).State;
            AIModelProjectTechnologyResult actualSpecializationMismatch = candidate
                .TryCreateObjective(
                    "objective-specialization-mismatch",
                    "ai-technology.graphics-only",
                    AIModelTechnologyOperationKind.Acquire,
                    new AIModelTechnologyState(false, 0),
                    1,
                    PolicyId,
                    1,
                    new AIModelTechnologyRequirementEvaluator(programmingCatalog),
                    null);
            context.Assert(actualSpecializationMismatch.Status ==
                    AIModelProjectTechnologyStatus.IncompatibleSpecialization,
                "AIModelProjectTechnology: reject technology incompatible with the model specialization");

            AIModelTechnologyCatalog nonTrainableCatalog = CreateTechnologyCatalog(
                new[]
                {
                    Definition(
                        "ai-technology.no-training-advancement",
                        AIModelTechnologyProgressionType.Progressive,
                        4,
                        canBeDevelopedThroughTraining: false)
                });
            Fixture nonTrainable = CreateFixture(
                AIModelTechnologyStateSet.Create(
                    new[]
                    {
                        Pair(
                            "ai-technology.no-training-advancement",
                            new AIModelTechnologyState(true, 1))
                    },
                    nonTrainableCatalog,
                    true),
                nonTrainableCatalog);
            AIModelProjectTechnologyResult trainingDisabled = nonTrainable.State
                .TryCreateObjective(
                    "objective-training-disabled",
                    "ai-technology.no-training-advancement",
                    AIModelTechnologyOperationKind.Advance,
                    new AIModelTechnologyState(true, 1),
                    2,
                    PolicyId,
                    1,
                    nonTrainable.Evaluator,
                    null);
            context.Assert(trainingDisabled.Status ==
                    AIModelProjectTechnologyStatus.TrainingDevelopmentNotAllowed,
                "AIModelProjectTechnology: respect definitions that disallow training development");

            AIModelImprovementFixture improvement = CreateImprovementFixture();
            AIModelProjectTechnologyResult improvementCandidate =
                AIModelProjectTechnologyState.Create(
                    improvement.Project,
                    improvement.Model,
                    improvement.Baseline,
                    CreateModelCatalog(),
                    improvement.TechnologyCatalog);
            AIModelProjectTechnologyResult improvementObjective =
                improvementCandidate.State.TryCreateObjective(
                    "objective-improvement-source",
                    Binary,
                    AIModelTechnologyOperationKind.Acquire,
                    new AIModelTechnologyState(false, 0),
                    1,
                    PolicyId,
                    1,
                    new AIModelTechnologyRequirementEvaluator(
                        improvement.TechnologyCatalog),
                    null);
            context.Assert(improvementCandidate.Succeeded &&
                    improvementCandidate.State.SourceVersionNumber == 1 &&
                    improvementCandidate.State.SourceVersionId ==
                        AIModelVersion.CreateVersionId(improvement.Model.ModelId, 1) &&
                    improvementObjective.Succeeded &&
                    improvementObjective.Objective.SourceVersionNumber == 1 &&
                    improvementObjective.Objective.SourceVersionId ==
                        improvementCandidate.State.SourceVersionId,
                "AIModelProjectTechnology: retain exact improvement source-version identity");
            AIModelVersion releasedSource = improvement.Model.Versions[0];
            AIModelTechnologyEvidence improvementEvidence = CreateEvidence(
                improvement.Project,
                improvement.Model,
                Guid.Parse("00000000-0000-0000-0000-000000000501"),
                1m);
            AIModelProjectTechnologyResult improvementAllocation =
                improvementObjective.State.TryAllocateEvidence(
                    Guid.Parse("00000000-0000-0000-0000-000000000502"),
                    improvementObjective.Objective.ObjectiveId,
                    improvementEvidence,
                    1m);
            AIModelProjectTechnologyResult improvementCompleted =
                improvementAllocation.State.TryCompleteObjective(
                    improvementObjective.Objective.ObjectiveId,
                    Guid.Parse("00000000-0000-0000-0000-000000000503"),
                    new AIModelGameDate(1, 2, 1),
                    CreatePolicyRegistry(1m, 1));
            context.Assert(improvementCompleted.Succeeded &&
                    improvement.Model.Versions.Count == 1 &&
                    ReferenceEquals(improvement.Model.Versions[0], releasedSource) &&
                    improvementCompleted.ProgressionRecord.SourceVersionId ==
                        releasedSource.VersionId,
                "AIModelProjectTechnology: improvement candidate progress leaves its released source version immutable");
        }

        private static void StagedStateAndEvidence(TestRunner.TestContext context)
        {
            Fixture empty = CreateFixture();
            context.Assert(empty.State.BaselineStates.IsComplete &&
                    empty.State.CandidateStates.States.Count == 0,
                "AIModelProjectTechnology: known empty baseline creates an empty project candidate");

            AIModelTechnologyStateSet incomplete = AIModelTechnologyStateSet.Create(
                Array.Empty<KeyValuePair<string, AIModelTechnologyState>>(),
                empty.TechnologyCatalog,
                false);
            Fixture incompleteFixture = CreateFixture(incomplete);
            AIModelProjectTechnologyResult incompleteObjective = CreateObjective(
                incompleteFixture,
                "objective-incomplete-baseline",
                Binary,
                AIModelTechnologyOperationKind.Acquire,
                new AIModelTechnologyState(false, 0),
                1);
            AIModelProjectTechnologyState unavailableState =
                AIModelTechnologyProjectStateFor(
                    empty,
                    AIModelTechnologyStateSet.Unavailable());
            AIModelProjectTechnologyResult unavailableObjective = CreateObjective(
                new Fixture(empty.Project, empty.Model, unavailableState, empty.TechnologyCatalog, empty.Evaluator),
                "objective-unavailable-baseline",
                Binary,
                AIModelTechnologyOperationKind.Acquire,
                new AIModelTechnologyState(false, 0),
                1);
            context.Assert(incompleteObjective.Status ==
                    AIModelProjectTechnologyStatus.BaselineUnavailable &&
                    unavailableObjective.Status ==
                    AIModelProjectTechnologyStatus.BaselineUnavailable,
                "AIModelProjectTechnology: incomplete and unavailable baselines cannot be treated as empty");

            AIResearchCatalog narrowerResearch = AIResearchCatalog.CreateDefault();
            AIModelTechnologyCatalog narrowerCatalog = new AIModelTechnologyCatalog(
                new[]
                {
                    Definition(
                        Progressive,
                        AIModelTechnologyProgressionType.Progressive,
                        2)
                },
                AIModelCatalog.CreateDefault(narrowerResearch),
                narrowerResearch);
            AIModelTechnologyCatalog baselineCatalog = CreateTechnologyCatalog();
            AIModelTechnologyStateSet incompatibleBaseline = AIModelTechnologyStateSet.Create(
                new[]
                {
                    Pair(Progressive, new AIModelTechnologyState(true, 3))
                },
                baselineCatalog,
                true);
            AIModelProjectTechnologyResult invalidBaseline =
                AIModelProjectTechnologyState.Create(
                    empty.Project,
                    empty.Model,
                    incompatibleBaseline,
                    CreateModelCatalog(),
                    narrowerCatalog);
            context.Assert(invalidBaseline.Status ==
                    AIModelProjectTechnologyStatus.InvalidBaseline,
                "AIModelProjectTechnology: revalidate baseline states against the candidate catalog");

            AIModelProjectTechnologyResult mismatch = AIModelProjectTechnologyState.Create(
                empty.Project,
                new AIModel("other-model", CampaignId, CompanyId, Graphics),
                empty.State.BaselineStates,
                CreateModelCatalog(),
                empty.TechnologyCatalog);
            context.Assert(mismatch.Status == AIModelProjectTechnologyStatus.InvalidProject,
                "AIModelProjectTechnology: reject project/model identity mismatch");

            AIModelProjectTechnologyResult objective = CreateObjective(
                empty,
                "objective-evidence",
                Binary,
                AIModelTechnologyOperationKind.Acquire,
                new AIModelTechnologyState(false, 0),
                1);
            AIModelTechnologyEvidence evidence = CreateEvidence(
                empty.Project,
                empty.Model,
                Guid.Parse("00000000-0000-0000-0000-000000000101"),
                10m);
            AIModelProjectTechnologyResult partial = objective.State.TryAllocateEvidence(
                Guid.Parse("00000000-0000-0000-0000-000000000201"),
                objective.Objective.ObjectiveId,
                evidence,
                4m);
            AIModelProjectTechnologyResult secondPartial = partial.State.TryAllocateEvidence(
                Guid.Parse("00000000-0000-0000-0000-000000000202"),
                objective.Objective.ObjectiveId,
                evidence,
                6m);
            AIModelProjectTechnologyResult overAllocated = secondPartial.State.TryAllocateEvidence(
                Guid.Parse("00000000-0000-0000-0000-000000000203"),
                objective.Objective.ObjectiveId,
                evidence,
                1m);
            AIModelProjectTechnologyResult duplicateAllocation = partial.State.TryAllocateEvidence(
                Guid.Parse("00000000-0000-0000-0000-000000000201"),
                objective.Objective.ObjectiveId,
                evidence,
                1m);
            context.Assert(partial.Succeeded && secondPartial.Succeeded &&
                    secondPartial.State.Allocations.Sum(item => item.AllocatedAmount) == 10m &&
                    overAllocated.Status == AIModelProjectTechnologyStatus.EvidenceOverallocated &&
                    duplicateAllocation.Status == AIModelProjectTechnologyStatus.DuplicateAllocation,
                "AIModelProjectTechnology: allow partial allocation but reject duplicate IDs and over-allocation");
            context.Assert(evidence.Contribution.ContributionValue == 10m &&
                    evidence.Contribution.SkillSnapshot[AIModelSkillIds.Graphics] == 1m &&
                    ReferenceEquals(overAllocated.State, secondPartial.State),
                "AIModelProjectTechnology: failed allocation is atomic and contribution evidence remains immutable");

            AIModelTrainingContribution wrongProject = CreateContribution(
                "different-project",
                empty.Model,
                Guid.Parse("00000000-0000-0000-0000-000000000102"),
                10m);
            AIModelTechnologyEvidence wrongProjectEvidence =
                CreateEvidence(wrongProject, 10m);
            AIModelProjectTechnologyResult wrongProjectResult =
                objective.State.TryAllocateEvidence(
                    Guid.Parse("00000000-0000-0000-0000-000000000204"),
                    objective.Objective.ObjectiveId,
                    wrongProjectEvidence,
                    1m);
            context.Assert(wrongProjectResult.Status ==
                    AIModelProjectTechnologyStatus.EvidenceIdentityMismatch,
                "AIModelProjectTechnology: reject contribution evidence for another project");

            AIModelTrainingContribution wrongModel = CreateContribution(
                empty.Project.ProjectId,
                new AIModel("different-model", CampaignId, CompanyId, Graphics),
                Guid.Parse("00000000-0000-0000-0000-000000000103"),
                10m);
            AIModelProjectTechnologyResult wrongModelResult = objective.State.TryAllocateEvidence(
                Guid.Parse("00000000-0000-0000-0000-000000000205"),
                objective.Objective.ObjectiveId,
                CreateEvidence(wrongModel, 10m),
                1m);
            context.Assert(wrongModelResult.Status ==
                    AIModelProjectTechnologyStatus.EvidenceIdentityMismatch,
                "AIModelProjectTechnology: reject contribution evidence for another model");

            AIModelTrainingContribution wrongCampaign = CreateContribution(
                empty.Project.ProjectId,
                empty.Model,
                Guid.Parse("00000000-0000-0000-0000-000000000104"),
                10m,
                campaignId: "foreign-campaign");
            AIModelTrainingContribution wrongCompany = CreateContribution(
                empty.Project.ProjectId,
                empty.Model,
                Guid.Parse("00000000-0000-0000-0000-000000000105"),
                10m,
                companyId: "99");
            AIModelTrainingContribution wrongSpecialization = CreateContribution(
                empty.Project.ProjectId,
                empty.Model,
                Guid.Parse("00000000-0000-0000-0000-000000000106"),
                10m,
                specializationId: Programming);
            AIModelTrainingContribution wrongSourceVersion = CreateContribution(
                empty.Project.ProjectId,
                empty.Model,
                Guid.Parse("00000000-0000-0000-0000-000000000107"),
                10m,
                sourceVersionNumber: 1);
            AIModelProjectTechnologyResult wrongCampaignResult =
                AllocateEvidence(objective, wrongCampaign, "000000000206");
            AIModelProjectTechnologyResult wrongCompanyResult =
                AllocateEvidence(objective, wrongCompany, "000000000207");
            AIModelProjectTechnologyResult wrongSpecializationResult =
                AllocateEvidence(objective, wrongSpecialization, "000000000208");
            AIModelProjectTechnologyResult wrongSourceResult =
                AllocateEvidence(objective, wrongSourceVersion, "000000000209");
            context.Assert(wrongCampaignResult.Status ==
                    AIModelProjectTechnologyStatus.EvidenceIdentityMismatch &&
                    wrongCompanyResult.Status ==
                    AIModelProjectTechnologyStatus.EvidenceIdentityMismatch &&
                    wrongSpecializationResult.Status ==
                    AIModelProjectTechnologyStatus.EvidenceIdentityMismatch &&
                    wrongSourceResult.Status ==
                    AIModelProjectTechnologyStatus.EvidenceIdentityMismatch,
                "AIModelProjectTechnology: reject campaign, company, specialization, and source-version evidence mismatches");

            bool missingConsumptionRejected = !AIModelTechnologyEvidence
                .TryCreateFromConsumedContribution(
                    evidence.Contribution,
                    0m,
                    out _,
                    out _);
            context.Assert(missingConsumptionRejected,
                "AIModelProjectTechnology: reject contribution evidence without consumed work");

            AIModelTechnologyStateSet sourceBaseline = empty.State.BaselineStates;
            AIModelProjectTechnologyResult completed = CompleteWithPolicy(
                objective.State,
                objective.Objective.ObjectiveId,
                evidence,
                threshold: 1m,
                operationId: Guid.Parse("00000000-0000-0000-0000-000000000301"));
            context.Assert(completed.Succeeded &&
                    sourceBaseline.States.Count == 0 &&
                    objective.State.CandidateStates.States.Count == 0 &&
                    completed.State.CandidateStates.TryGetState(Binary, out AIModelTechnologyState acquired) &&
                    acquired.IsAcquired,
                "AIModelProjectTechnology: successful change is isolated from baseline and prior candidate snapshots");

            Fixture independent = CreateFixture();
            AIModelProjectTechnologyResult independentObjective = CreateObjective(
                independent,
                "objective-independent",
                Binary,
                AIModelTechnologyOperationKind.Acquire,
                new AIModelTechnologyState(false, 0),
                1);
            context.Assert(independent.State.CandidateStates.States.Count == 0 &&
                    independentObjective.State.CandidateStates.States.Count == 0 &&
                    !ReferenceEquals(independent.State, completed.State),
                "AIModelProjectTechnology: independent project candidates have no shared mutable state");
        }

        private static void ProgressionPolicyAndAtomicity(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture();
            AIModelProjectTechnologyResult objective = CreateObjective(
                fixture,
                "objective-policy",
                Binary,
                AIModelTechnologyOperationKind.Acquire,
                new AIModelTechnologyState(false, 0),
                1);
            AIModelTechnologyEvidence evidence = CreateEvidence(
                fixture.Project,
                fixture.Model,
                Guid.Parse("00000000-0000-0000-0000-000000000401"),
                5m);
            AIModelProjectTechnologyResult allocated = objective.State.TryAllocateEvidence(
                Guid.Parse("00000000-0000-0000-0000-000000000402"),
                objective.Objective.ObjectiveId,
                evidence,
                5m);

            AIModelTechnologyProgressionPolicyRegistry missingRegistry =
                new AIModelTechnologyProgressionPolicyRegistry();
            AIModelProjectTechnologyResult missing = allocated.State.TryCompleteObjective(
                objective.Objective.ObjectiveId,
                Guid.Parse("00000000-0000-0000-0000-000000000403"),
                new AIModelGameDate(1, 2, 0),
                missingRegistry);
            AIModelTechnologyProgressionPolicyRegistry wrongVersionRegistry =
                CreatePolicyRegistry(1m, version: 2);
            AIModelProjectTechnologyResult wrongVersion = allocated.State.TryCompleteObjective(
                objective.Objective.ObjectiveId,
                Guid.Parse("00000000-0000-0000-0000-000000000404"),
                new AIModelGameDate(1, 2, 0),
                wrongVersionRegistry);
            context.Assert(missing.Status ==
                    AIModelProjectTechnologyStatus.ProgressionPolicyNotRegistered &&
                    wrongVersion.Status ==
                    AIModelProjectTechnologyStatus.UnsupportedPolicyVersion,
                "AIModelProjectTechnology: missing policy and unsupported policy version fail closed");

            AIModelTechnologyProgressionPolicyRegistry demanding =
                CreatePolicyRegistry(6m, version: 1);
            AIModelProjectTechnologyResult insufficient = allocated.State.TryCompleteObjective(
                objective.Objective.ObjectiveId,
                Guid.Parse("00000000-0000-0000-0000-000000000405"),
                new AIModelGameDate(1, 2, 0),
                demanding);
            context.Assert(insufficient.Status ==
                    AIModelProjectTechnologyStatus.InsufficientEvidence &&
                    ReferenceEquals(insufficient.State, allocated.State),
                "AIModelProjectTechnology: policy may reject insufficient explicit evidence without mutation");

            AIModelTechnologyProgressionPolicyRegistry eligible =
                CreatePolicyRegistry(5m, version: 1);
            Guid successfulOperationId =
                Guid.Parse("00000000-0000-0000-0000-000000000406");
            AIModelGameDate gameDate = new AIModelGameDate(1, 2, 3);
            AIModelProjectTechnologyResult first = allocated.State.TryCompleteObjective(
                objective.Objective.ObjectiveId,
                successfulOperationId,
                gameDate,
                eligible);
            AIModelProjectTechnologyResult repeated = allocated.State.TryCompleteObjective(
                objective.Objective.ObjectiveId,
                successfulOperationId,
                gameDate,
                eligible);
            AIModelProjectTechnologyResult duplicateOperation = first.State.TryCompleteObjective(
                objective.Objective.ObjectiveId,
                successfulOperationId,
                gameDate,
                eligible);
            AIModelProjectTechnologyResult secondCompletion = first.State.TryCompleteObjective(
                objective.Objective.ObjectiveId,
                Guid.Parse("00000000-0000-0000-0000-000000000407"),
                gameDate,
                eligible);

            context.Assert(first.Succeeded &&
                    first.ProgressionRecord.OperationDate == gameDate &&
                    first.ProgressionRecord.ContributionIds.SequenceEqual(
                        new[] { evidence.Contribution.ContributionId }) &&
                    first.ProgressionRecord.AllocationIds.Count == 1,
                "AIModelProjectTechnology: successful policy proposal creates deterministic dated provenance");
            context.Assert(repeated.Succeeded &&
                    first.State.CandidateStates.TryGetState(Binary, out AIModelTechnologyState firstState) &&
                    repeated.State.CandidateStates.TryGetState(Binary, out AIModelTechnologyState repeatedState) &&
                    firstState.IsAcquired == repeatedState.IsAcquired &&
                    first.State.ProgressionRecords.Single().OperationId ==
                        repeated.State.ProgressionRecords.Single().OperationId,
                "AIModelProjectTechnology: repeated evaluation from the same immutable input is deterministic");
            context.Assert(duplicateOperation.Status ==
                    AIModelProjectTechnologyStatus.DuplicateOperation &&
                    ReferenceEquals(duplicateOperation.State, first.State) &&
                    secondCompletion.Status ==
                    AIModelProjectTechnologyStatus.ObjectiveCompleted &&
                    first.State.ProgressionRecords.Count == 1,
                "AIModelProjectTechnology: operation IDs and completed objectives prevent duplicate advancement");

            AIModelTechnologyProgressionPolicyRegistry invalidProposal =
                CreatePolicyRegistry(1m, version: 1, proposeWrongLevel: true);
            AIModelProjectTechnologyResult invalidPolicy = allocated.State.TryCompleteObjective(
                objective.Objective.ObjectiveId,
                Guid.Parse("00000000-0000-0000-0000-000000000408"),
                gameDate,
                invalidProposal);
            context.Assert(invalidPolicy.Status ==
                    AIModelProjectTechnologyStatus.InvalidPolicyResult &&
                    ReferenceEquals(invalidPolicy.State, allocated.State) &&
                    allocated.State.ProgressionRecords.Count == 0 &&
                    allocated.State.Objectives[objective.Objective.ObjectiveId].Status ==
                        AIModelTechnologyObjectiveStatus.Active,
                "AIModelProjectTechnology: invalid policy proposal leaves all original staged structures unchanged");

            Fixture conflicting = CreateFixture();
            AIModelProjectTechnologyResult objectiveA = CreateObjective(
                conflicting,
                "objective-a",
                Binary,
                AIModelTechnologyOperationKind.Acquire,
                new AIModelTechnologyState(false, 0),
                1);
            AIModelProjectTechnologyResult objectiveB = objectiveA.State.TryCreateObjective(
                "objective-b",
                Binary,
                AIModelTechnologyOperationKind.Acquire,
                new AIModelTechnologyState(false, 0),
                1,
                PolicyId,
                1,
                conflicting.Evaluator,
                null);
            AIModelTechnologyEvidence evidenceA = CreateEvidence(
                conflicting.Project,
                conflicting.Model,
                Guid.Parse("00000000-0000-0000-0000-000000000409"),
                2m);
            AIModelProjectTechnologyResult allocationA = objectiveB.State.TryAllocateEvidence(
                Guid.Parse("00000000-0000-0000-0000-000000000410"),
                "objective-a",
                evidenceA,
                1m);
            AIModelProjectTechnologyResult allocationB = allocationA.State.TryAllocateEvidence(
                Guid.Parse("00000000-0000-0000-0000-000000000411"),
                "objective-b",
                evidenceA,
                1m);
            AIModelTechnologyProgressionPolicyRegistry permissive =
                CreatePolicyRegistry(1m, 1);
            AIModelProjectTechnologyResult completeA = allocationB.State.TryCompleteObjective(
                "objective-a",
                Guid.Parse("00000000-0000-0000-0000-000000000412"),
                gameDate,
                permissive);
            AIModelProjectTechnologyResult staleB = completeA.State.TryCompleteObjective(
                "objective-b",
                Guid.Parse("00000000-0000-0000-0000-000000000413"),
                gameDate,
                permissive);
            context.Assert(completeA.Succeeded &&
                    staleB.Status == AIModelProjectTechnologyStatus.StaleExpectedState &&
                    ReferenceEquals(staleB.State, completeA.State) &&
                    completeA.State.ProgressionRecords.Count == 1,
                "AIModelProjectTechnology: stale competing objective is rejected without partial commit");
            AIModelProjectTechnologyResult duplicateEvidenceAcrossObjectives =
                allocationB.State.TryAllocateEvidence(
                    Guid.Parse("00000000-0000-0000-0000-000000000414"),
                    "objective-a",
                    CreateEvidence(evidenceA.Contribution, 2m),
                    1m);
            context.Assert(duplicateEvidenceAcrossObjectives.Status ==
                    AIModelProjectTechnologyStatus.EvidenceOverallocated &&
                    ReferenceEquals(duplicateEvidenceAcrossObjectives.State, allocationB.State),
                "AIModelProjectTechnology: consumed contribution amount cannot be reused across objectives");

            Fixture progressive = CreateFixture(new[]
            {
                Pair(Progressive, new AIModelTechnologyState(true, 2))
            });
            AIModelProjectTechnologyResult progressiveObjective = CreateObjective(
                progressive,
                "objective-progressive-completion",
                Progressive,
                AIModelTechnologyOperationKind.Advance,
                new AIModelTechnologyState(true, 2),
                3);
            AIModelTechnologyEvidence progressiveEvidence = CreateEvidence(
                progressive.Project,
                progressive.Model,
                Guid.Parse("00000000-0000-0000-0000-000000000415"),
                3m);
            AIModelProjectTechnologyResult progressiveCompleted = CompleteWithPolicy(
                progressiveObjective.State,
                progressiveObjective.Objective.ObjectiveId,
                progressiveEvidence,
                threshold: 2m,
                operationId: Guid.Parse("00000000-0000-0000-0000-000000000416"));
            context.Assert(progressiveCompleted.Succeeded &&
                    progressiveCompleted.State.CandidateStates.TryGetState(
                        Progressive,
                        out AIModelTechnologyState progressiveState) &&
                    progressiveState.DevelopmentLevel == 3 &&
                    progressiveCompleted.ProgressionRecord.PreviousState.DevelopmentLevel == 2,
                "AIModelProjectTechnology: successful policy can propose one legal progressive level advancement");

            var throwingRegistry = new AIModelTechnologyProgressionPolicyRegistry();
            throwingRegistry.TryRegister(new ThrowingPolicy(), out _);
            AIModelProjectTechnologyResult policyFailure = allocated.State.TryCompleteObjective(
                objective.Objective.ObjectiveId,
                Guid.Parse("00000000-0000-0000-0000-000000000417"),
                gameDate,
                throwingRegistry);
            context.Assert(policyFailure.Status ==
                    AIModelProjectTechnologyStatus.PolicyEvaluationFailed &&
                    ReferenceEquals(policyFailure.State, allocated.State),
                "AIModelProjectTechnology: policy exceptions become explicit atomic failures");
        }

        private static AIModelProjectTechnologyResult CompleteWithPolicy(
            AIModelProjectTechnologyState state,
            string objectiveId,
            AIModelTechnologyEvidence evidence,
            decimal threshold,
            Guid operationId)
        {
            AIModelTechnologyEvidenceAllocation existing = state.GetAllocationsForObjective(
                objectiveId).FirstOrDefault();
            AIModelProjectTechnologyState allocatedState = state;
            if (existing == null)
            {
                AIModelProjectTechnologyResult allocation = state.TryAllocateEvidence(
                    Guid.Parse("00000000-0000-0000-0000-000000000302"),
                    objectiveId,
                    evidence,
                    Math.Min(threshold, evidence.ConsumedWorkAvailable));
                allocatedState = allocation.State;
            }
            return allocatedState.TryCompleteObjective(
                objectiveId,
                operationId,
                new AIModelGameDate(1, 1, 1),
                CreatePolicyRegistry(threshold, 1));
        }

        private static AIModelProjectTechnologyResult CreateObjective(
            Fixture fixture,
            string objectiveId,
            string technologyId,
            AIModelTechnologyOperationKind kind,
            AIModelTechnologyState expected,
            int target,
            IEnumerable<KeyValuePair<string, AIResearchPrerequisiteStatus>> researchStates = null)
        {
            return fixture.State.TryCreateObjective(
                objectiveId,
                technologyId,
                kind,
                expected,
                target,
                PolicyId,
                1,
                fixture.Evaluator,
                researchStates);
        }

        private static Fixture CreateFixture(
            IEnumerable<KeyValuePair<string, AIModelTechnologyState>> initialStates = null)
        {
            AIModelTechnologyCatalog technologyCatalog = CreateTechnologyCatalog();
            AIModelTechnologyStateSet baseline = AIModelTechnologyStateSet.Create(
                initialStates ?? Array.Empty<KeyValuePair<string, AIModelTechnologyState>>(),
                technologyCatalog,
                true);
            return CreateFixture(baseline, technologyCatalog);
        }

        private static Fixture CreateFixture(AIModelTechnologyStateSet baseline)
        {
            return CreateFixture(baseline, CreateTechnologyCatalog());
        }

        private static Fixture CreateFixture(
            AIModelTechnologyStateSet baseline,
            AIModelTechnologyCatalog technologyCatalog)
        {
            AIModel model = new AIModel("model-h4", CampaignId, CompanyId, Graphics);
            AIModelTrainingProject project =
                AIModelTrainingProject.CreateInitialDevelopment("project-h4", model);
            AIModelProjectTechnologyResult created = AIModelProjectTechnologyState.Create(
                project,
                model,
                baseline,
                CreateModelCatalog(),
                technologyCatalog);
            if (!created.Succeeded)
                throw new InvalidOperationException(created.Error);
            return new Fixture(
                project,
                model,
                created.State,
                technologyCatalog,
                new AIModelTechnologyRequirementEvaluator(technologyCatalog));
        }

        private static AIModelProjectTechnologyState AIModelTechnologyProjectStateFor(
            Fixture fixture,
            AIModelTechnologyStateSet baseline)
        {
            AIModelProjectTechnologyResult created = AIModelProjectTechnologyState.Create(
                fixture.Project,
                fixture.Model,
                baseline,
                CreateModelCatalog(),
                fixture.TechnologyCatalog);
            if (!created.Succeeded)
                throw new InvalidOperationException(created.Error);
            return created.State;
        }

        private static AIModelCatalog CreateModelCatalog()
        {
            return AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault());
        }

        private static AIModelImprovementFixture CreateImprovementFixture()
        {
            AIModel initialModel = new AIModel(
                "model-improvement",
                CampaignId,
                CompanyId,
                Graphics);
            AIModelTrainingProject completedProject = AIModelTrainingProject.Restore(
                "project-initial-release",
                initialModel.ModelId,
                CampaignId,
                CompanyId,
                AIModelTrainingProjectKind.InitialDevelopment,
                null,
                AIModelTrainingProjectState.TrainingCompleted,
                null);
            var evaluation = new ModelEvaluationResult(
                "evaluation-initial-release",
                CampaignId,
                CompanyId,
                initialModel.ModelId,
                Graphics,
                completedProject.ProjectId,
                null,
                "test-evaluator-v1",
                new AIModelGameDate(1, 1, 1),
                new[]
                {
                    new AIModelEvaluationCriterionResult(
                        "quality.score",
                        1m,
                        1m,
                        1m)
                },
                1m,
                true,
                "H4 test fixture");
            AIModelTrainingProject passedProject =
                completedProject.TryTransitionTo(
                    AIModelTrainingProjectState.EvaluatedPassed,
                    evaluation).Project;
            AIModelTrainingProject releasedProject =
                passedProject.TryTransitionTo(AIModelTrainingProjectState.Released).Project;
            AIModelVersion version = new AIModelVersion(
                initialModel.ModelId,
                1,
                releasedProject,
                evaluation,
                new AIModelGameDate(1, 1, 1));
            AIModel model = initialModel.WithReleasedVersion(version);
            AIModelTrainingProject improvementProject =
                AIModelTrainingProject.CreateImprovement(
                    "project-improvement",
                    model,
                    1);
            AIModelTechnologyCatalog technologyCatalog = CreateTechnologyCatalog();
            AIModelTechnologyStateSet baseline = AIModelTechnologyStateSet.Create(
                Array.Empty<KeyValuePair<string, AIModelTechnologyState>>(),
                technologyCatalog,
                true);
            return new AIModelImprovementFixture(
                model,
                improvementProject,
                baseline,
                technologyCatalog);
        }

        private static AIModelTechnologyCatalog CreateTechnologyCatalog(
            IEnumerable<AIModelTechnologyDefinition> extraDefinitions = null)
        {
            AIResearchCatalog research = AIResearchCatalog.CreateDefault();
            AIModelCatalog models = AIModelCatalog.CreateDefault(research);
            AIModelTechnologyDefinition[] definitions = new[]
            {
                Definition(Binary, AIModelTechnologyProgressionType.Binary, 1),
                Definition(Progressive, AIModelTechnologyProgressionType.Progressive, 4),
                Definition(
                    ResearchRequired,
                    AIModelTechnologyProgressionType.Binary,
                    1,
                    requiredResearch: new[] { ResearchNode })
            }.Concat(extraDefinitions ?? Enumerable.Empty<AIModelTechnologyDefinition>())
                .ToArray();
            return new AIModelTechnologyCatalog(definitions, models, research);
        }

        private static AIModelTechnologyDefinition Definition(
            string id,
            AIModelTechnologyProgressionType progression,
            int maximum,
            IEnumerable<string> specializations = null,
            IEnumerable<string> requiredResearch = null,
            bool? canBeDevelopedThroughTraining = null)
        {
            return new AIModelTechnologyDefinition(
                id,
                "ai_technology.h4.name",
                "ai_technology.h4.description",
                "ai-capability.h4-test",
                specializations ?? new[] { Graphics },
                progression,
                maximum,
                requiredResearch,
                canBeDevelopedThroughTraining:
                    canBeDevelopedThroughTraining ?? progression ==
                        AIModelTechnologyProgressionType.Progressive);
        }

        private static AIModelTechnologyEvidence CreateEvidence(
            AIModelTrainingProject project,
            AIModel model,
            Guid contributionId,
            decimal consumedWork)
        {
            return CreateEvidence(
                CreateContribution(
                    project.ProjectId,
                    model,
                    contributionId,
                    10m,
                    sourceVersionNumber: project.SourceVersionNumber),
                consumedWork);
        }

        private static AIModelTechnologyEvidence CreateEvidence(
            AIModelTrainingContribution contribution,
            decimal consumedWork)
        {
            if (!AIModelTechnologyEvidence.TryCreateFromConsumedContribution(
                    contribution,
                    consumedWork,
                    out AIModelTechnologyEvidence evidence,
                    out string error))
            {
                throw new InvalidOperationException(error);
            }
            return evidence;
        }

        private static AIModelTrainingContribution CreateContribution(
            string projectId,
            AIModel model,
            Guid contributionId,
            decimal value,
            string campaignId = null,
            string companyId = null,
            string specializationId = null,
            int? sourceVersionNumber = null)
        {
            return AIModelTrainingContribution.Restore(
                contributionId,
                campaignId ?? model.CampaignId,
                companyId ?? model.OwnerCompanyId,
                1,
                1,
                projectId,
                sourceVersionNumber,
                model.ModelId,
                specializationId ?? model.TypeId,
                new AIModelGameDate(1, 1, 1),
                new[]
                {
                    new KeyValuePair<string, decimal>(AIModelSkillIds.Graphics, 1m)
                },
                value,
                "source-" + contributionId.ToString("N"),
                "test-v1");
        }

        private static AIModelProjectTechnologyResult AllocateEvidence(
            AIModelProjectTechnologyResult objective,
            AIModelTrainingContribution contribution,
            string allocationSuffix)
        {
            return objective.State.TryAllocateEvidence(
                Guid.Parse("00000000-0000-0000-0000-" + allocationSuffix.PadLeft(12, '0')),
                objective.Objective.ObjectiveId,
                CreateEvidence(contribution, 10m),
                1m);
        }

        private static AIModelTechnologyProgressionPolicyRegistry CreatePolicyRegistry(
            decimal threshold,
            int version,
            bool proposeWrongLevel = false)
        {
            var registry = new AIModelTechnologyProgressionPolicyRegistry();
            if (!registry.TryRegister(
                    new ThresholdPolicy(PolicyId, version, threshold, proposeWrongLevel),
                    out string error))
                throw new InvalidOperationException(error);
            return registry;
        }

        private static KeyValuePair<string, AIModelTechnologyState> Pair(
            string id,
            AIModelTechnologyState state)
        {
            return new KeyValuePair<string, AIModelTechnologyState>(id, state);
        }

        private static KeyValuePair<string, AIResearchPrerequisiteStatus>[] States(
            string id,
            AIResearchPrerequisiteStatus status)
        {
            return new[]
            {
                new KeyValuePair<string, AIResearchPrerequisiteStatus>(id, status)
            };
        }

        private static string CampaignId =>
            "5c996595-5e1e-4e3b-a7c3-811453a764e1";

        private static string CompanyId => "17";

        private sealed class Fixture
        {
            public AIModelTrainingProject Project { get; }
            public AIModel Model { get; }
            public AIModelProjectTechnologyState State { get; }
            public AIModelTechnologyCatalog TechnologyCatalog { get; }
            public AIModelTechnologyRequirementEvaluator Evaluator { get; }

            public Fixture(
                AIModelTrainingProject project,
                AIModel model,
                AIModelProjectTechnologyState state,
                AIModelTechnologyCatalog technologyCatalog,
                AIModelTechnologyRequirementEvaluator evaluator)
            {
                Project = project;
                Model = model;
                State = state;
                TechnologyCatalog = technologyCatalog;
                Evaluator = evaluator;
            }

        }

        private sealed class AIModelImprovementFixture
        {
            public AIModel Model { get; }
            public AIModelTrainingProject Project { get; }
            public AIModelTechnologyStateSet Baseline { get; }
            public AIModelTechnologyCatalog TechnologyCatalog { get; }

            public AIModelImprovementFixture(
                AIModel model,
                AIModelTrainingProject project,
                AIModelTechnologyStateSet baseline,
                AIModelTechnologyCatalog technologyCatalog)
            {
                Model = model;
                Project = project;
                Baseline = baseline;
                TechnologyCatalog = technologyCatalog;
            }
        }

        private sealed class ThresholdPolicy : IAIModelTechnologyProgressionPolicy
        {
            private readonly decimal _threshold;
            private readonly bool _proposeWrongLevel;

            public string Id { get; }
            public int Version { get; }

            public ThresholdPolicy(
                string id,
                int version,
                decimal threshold,
                bool proposeWrongLevel)
            {
                Id = id;
                Version = version;
                _threshold = threshold;
                _proposeWrongLevel = proposeWrongLevel;
            }

            public AIModelTechnologyProgressionPolicyResult Evaluate(
                AIModelTechnologyDevelopmentObjective objective,
                AIModelTechnologyDefinition definition,
                AIModelTechnologyState currentState,
                IReadOnlyList<AIModelTechnologyEvidenceAllocation> evidence)
            {
                decimal total = evidence.Sum(item => item.AllocatedAmount);
                if (total < _threshold)
                    return AIModelTechnologyProgressionPolicyResult.InsufficientEvidence(
                        "Test policy threshold was not met.");
                int level = objective.TargetDevelopmentLevel +
                    (_proposeWrongLevel ? 1 : 0);
                return AIModelTechnologyProgressionPolicyResult.Eligible(
                    new AIModelTechnologyState(true, level));
            }
        }

        private sealed class ThrowingPolicy : IAIModelTechnologyProgressionPolicy
        {
            public string Id => PolicyId;
            public int Version => 1;

            public AIModelTechnologyProgressionPolicyResult Evaluate(
                AIModelTechnologyDevelopmentObjective objective,
                AIModelTechnologyDefinition definition,
                AIModelTechnologyState currentState,
                IReadOnlyList<AIModelTechnologyEvidenceAllocation> evidence)
            {
                throw new InvalidOperationException("test failure");
            }
        }

        private sealed class MutableIdentityPolicy :
            IAIModelTechnologyProgressionPolicy
        {
            public string Id { get; set; }
            public int Version { get; set; }

            public MutableIdentityPolicy(string id, int version)
            {
                Id = id;
                Version = version;
            }

            public AIModelTechnologyProgressionPolicyResult Evaluate(
                AIModelTechnologyDevelopmentObjective objective,
                AIModelTechnologyDefinition definition,
                AIModelTechnologyState currentState,
                IReadOnlyList<AIModelTechnologyEvidenceAllocation> evidence)
            {
                return AIModelTechnologyProgressionPolicyResult.Invalid(
                    "Mutable test policy is not intended for progression.");
            }
        }
    }
}
