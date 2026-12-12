using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MGT2_OverhaulMod.Core.Persistence;
using MGT2_OverhaulMod.Systems.AIModels;
using MGT2_OverhaulMod.Systems.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIModelManagementTests
    {
        private static readonly Guid CampaignId =
            Guid.Parse("3599fc49-d83b-4774-8399-e8dfe32d4bbc");
        private const string SnapshotTechnologyId =
            "ai-technology.version-snapshot-test";

        public static void Run(TestRunner.TestContext context, string testDirectory)
        {
            RunModelAndProjectManagement(context);
            RunVersionTechnologySnapshots(context);
            RunDepartmentAssignments(context);
            RunTechnologyTaskOwnership(context);
            RunPersistence(context, testDirectory);
        }

        private static void RunModelAndProjectManagement(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture(CampaignId, 421, completeResearch: true);
            context.Assert(fixture.Identity.CampaignId == CampaignId,
                "AIModelManager: attached identity manager preserves the established campaign GUID");

            context.Assert(fixture.Models.TryCreateModel(
                    "model-one",
                    "ai-model.graphics",
                    out AIModel model,
                    out _),
                "AIModelManager: create a model for the verified player identity");
            context.Assert(model.CampaignId == CampaignId.ToString("D") &&
                    model.OwnerCompanyId == "421" &&
                    model.TypeId == "ai-model.graphics" &&
                    model.CreatedDate == new AIModelGameDate(3, 5, 2) &&
                    model.LifecycleState == AIModelLifecycleState.Development,
                "AIModelManager: model retains campaign, company, specialization, creation date and state");

            context.Assert(!fixture.Models.TryCreateModel(
                    "model-one",
                    "ai-model.graphics",
                    out _,
                    out _),
                "AIModelManager: reject duplicate model IDs");
            context.Assert(!fixture.Models.TryCreateModel(
                    "model-invalid-type",
                    "ai-model.not-registered",
                    out _,
                    out _),
                "AIModelManager: reject unregistered specializations");

            context.Assert(fixture.Models.TryGetOwnedModel("model-one", out AIModel fetched, out _) &&
                    ReferenceEquals(model, fetched) &&
                    fixture.Models.TryGetOwnedModels(out IReadOnlyList<AIModel> models, out _) &&
                    models.Count == 1 && models[0].ModelId == "model-one",
                "AIModelManager: retrieve and list only current-owner models");

            fixture.Context.Current = PlayerCompanyContextResult.AvailableFor(Guid.NewGuid(), 421);
            context.Assert(!fixture.Models.TryGetOwnedModel("model-one", out _, out _) &&
                    fixture.Models.TryGetOwnedModels(out IReadOnlyList<AIModel> mismatchedCampaign, out _) &&
                    mismatchedCampaign.Count == 0,
                "AIModelManager: reject cross-campaign retrieval and list no foreign models");
            fixture.Context.Current = PlayerCompanyContextResult.AvailableFor(CampaignId, 422);
            context.Assert(!fixture.Models.TryGetOwnedModel("model-one", out _, out _),
                "AIModelManager: reject cross-company access independently of CampaignId");
            fixture.Context.Current = PlayerCompanyContextResult.AvailableFor(CampaignId, 421);

            context.Assert(fixture.Models.TryCreateInitialProject(
                    "project-one",
                    "model-one",
                    out AIModelTrainingProject project,
                    out _) &&
                    project.Kind == AIModelTrainingProjectKind.InitialDevelopment &&
                    project.SourceVersionNumber == null,
                "AIModelManager: create initial project after prerequisite validation");
            context.Assert(!fixture.Models.TryCreateInitialProject(
                    "project-conflict",
                    "model-one",
                    out _,
                    out _),
                "AIModelManager: enforce one active initial project per model");
            context.Assert(fixture.Models.TryGetOwnedProject("project-one", out _, out _) &&
                    fixture.Models.TryGetOwnedProjects(
                        out IReadOnlyList<AIModelTrainingProject> projects,
                        out _) &&
                    projects.Count == 1,
                "AIModelManager: retrieve owned training projects");
            context.Assert(fixture.Models.TryPrepareProject("project-one", out _) &&
                    fixture.Models.TryGetOwnedModel("model-one", out AIModel preparing, out _) &&
                    preparing.LifecycleState == AIModelLifecycleState.Training,
                "AIModelManager: prepare a project through the domain transition contract");
            context.Assert(fixture.Models.TryCancelProject("project-one", out _) &&
                    fixture.Models.TryGetOwnedModel("model-one", out AIModel cancelled, out _) &&
                    cancelled.LifecycleState == AIModelLifecycleState.Development,
                "AIModelManager: cancel project through the domain transition contract");

            AIModel releasedModel = CreateReleasedModel(
                "model-released",
                CampaignId,
                421,
                out AIModelTrainingProject releasedProject);
            fixture.Models.PublishState(new AIModelManager.AIModelManagerState(
                new[] { releasedModel },
                new[] { releasedProject },
                new Dictionary<int, string>(),
                0,
                1));
            context.Assert(fixture.Models.TryCreateImprovementProject(
                    "project-improvement",
                    releasedModel.ModelId,
                    out AIModelTrainingProject improvement,
                    out _) &&
                    improvement.SourceVersionNumber == 1,
                "AIModelManager: create improvement project and capture exact current released version");
            context.Assert(!fixture.Models.TryCreateImprovementProject(
                    "project-improvement-conflict",
                    releasedModel.ModelId,
                    out _,
                    out _),
                "AIModelManager: enforce one active improvement project per model");
            context.Assert(fixture.Models.TryGetOwnedModel(
                    releasedModel.ModelId,
                    out AIModel improving,
                    out _) &&
                    improving.LifecycleState == AIModelLifecycleState.Training,
                "AIModelManager: preserve released version history while marking model improvement in progress");

            Fixture unmet = CreateFixture(Guid.NewGuid(), 421, completeResearch: false);
            unmet.Models.TryCreateModel(
                "model-locked",
                "ai-model.graphics",
                out _,
                out _);
            context.Assert(!unmet.Models.TryCreateInitialProject(
                    "project-locked",
                    "model-locked",
                    out _,
                    out _),
                "AIModelManager: reject initial project while research prerequisites are unmet");
            unmet.Context.Current = PlayerCompanyContextResult.Unavailable(
                PlayerCompanyContextStatus.CompanyUnavailable);
            context.Assert(!unmet.Models.TryCreateModel(
                    "model-no-context",
                    "ai-model.graphics",
                    out _,
                    out _),
                "AIModelManager: fail closed when current company context is unavailable");
        }

        private static void RunVersionTechnologySnapshots(
            TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture(CampaignId, 421, completeResearch: true);
            fixture.Models.TryCreateModel(
                "model-release-snapshot",
                "ai-model.graphics",
                out _,
                out _);
            fixture.Models.TryCreateInitialProject(
                "project-release-snapshot",
                "model-release-snapshot",
                out _,
                out _);

            AIModelTechnologyCatalog technologyCatalog =
                CreateSnapshotTechnologyCatalog();
            AIModelTechnologyStateSet initialTechnologyState =
                CreateSnapshotTechnologyState(technologyCatalog, level: 1);
            bool technologyStateCreated =
                fixture.Models.TryCreateTechnologyProjectState(
                    "project-release-snapshot",
                    initialTechnologyState,
                    technologyCatalog,
                    out _,
                    out _);
            AIModel initialModel = GetModel(
                fixture.Models,
                "model-release-snapshot");
            AIModelTrainingProject evaluatedInitial =
                CreateEvaluatedProject(
                    initialModel,
                    "project-release-snapshot",
                    sourceVersionNumber: null);
            PublishEvaluatedProject(fixture.Models, evaluatedInitial);

            bool initialReleased = fixture.Models.TryReleaseVersion(
                evaluatedInitial.ProjectId,
                evaluatedInitial.Evaluation,
                out AIModelVersion versionOne,
                out AIModelEvaluationStatus initialStatus,
                out string initialError);

            bool improvementCreated = fixture.Models.TryCreateImprovementProject(
                "project-release-snapshot-improvement",
                "model-release-snapshot",
                out _,
                out _);
            AIModelTechnologyStateSet improvedTechnologyState =
                CreateSnapshotTechnologyState(technologyCatalog, level: 2);
            bool improvementTechnologyStateCreated =
                improvementCreated &&
                fixture.Models.TryCreateTechnologyProjectState(
                    "project-release-snapshot-improvement",
                    improvedTechnologyState,
                    technologyCatalog,
                    out _,
                    out _);
            AIModel improvedModel = GetModel(
                fixture.Models,
                "model-release-snapshot");
            AIModelTrainingProject evaluatedImprovement =
                CreateEvaluatedProject(
                    improvedModel,
                    "project-release-snapshot-improvement",
                    sourceVersionNumber: 1);
            PublishEvaluatedProject(fixture.Models, evaluatedImprovement);

            bool improvementReleased = fixture.Models.TryReleaseVersion(
                evaluatedImprovement.ProjectId,
                evaluatedImprovement.Evaluation,
                out AIModelVersion versionTwo,
                out AIModelEvaluationStatus improvementStatus,
                out string improvementError);

            context.Assert(
                technologyStateCreated &&
                initialReleased &&
                initialStatus == AIModelEvaluationStatus.Released &&
                versionOne.TechnologySnapshot.Availability ==
                    AIModelTechnologySnapshotAvailability.Captured &&
                versionOne.TechnologySnapshot.States[SnapshotTechnologyId]
                    .DevelopmentLevel == 1 &&
                improvementTechnologyStateCreated &&
                improvementReleased &&
                improvementStatus == AIModelEvaluationStatus.Released &&
                versionTwo.TechnologySnapshot.States[SnapshotTechnologyId]
                    .DevelopmentLevel == 2 &&
                versionOne.TechnologySnapshot.States[SnapshotTechnologyId]
                    .DevelopmentLevel == 1,
                "AIModelManager: each release captures its project's technology state without changing earlier versions",
                initialError ?? improvementError ?? "No release error");
        }

        private static void RunDepartmentAssignments(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture(CampaignId, 421, completeResearch: true);
            fixture.Models.TryCreateModel("model-assign-a", "ai-model.graphics", out _, out _);
            fixture.Models.TryCreateModel("model-assign-b", "ai-model.audio", out _, out _);
            fixture.Models.TryCreateInitialProject("project-assign-a", "model-assign-a", out _, out _);
            fixture.Models.TryCreateInitialProject("project-assign-b", "model-assign-b", out _, out _);

            context.Assert(fixture.Models.Assignments.TryAssign(
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    "project-assign-a",
                    out _),
                "AIModelAssignments: assign a verified AI Research Department");
            context.Assert(fixture.Models.Assignments.TryAssign(
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    "project-assign-a",
                    out _) &&
                    fixture.Models.Assignments.CaptureAssignments().Count == 1,
                "AIModelAssignments: repeated assignment does not create duplicate records");
            bool hasTaskA = fixture.Models.Assignments.TryGetTask(
                "model-training:project-assign-a",
                out AIModelTaskAssignment taskA);
            context.Assert(!fixture.Models.Assignments.TryAssign(
                    102,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    "project-assign-a",
                    out _) &&
                    hasTaskA &&
                    taskA.State == AIModelTaskLifecycleState.Active &&
                    taskA.DepartmentId == 101,
                "AIModelAssignments: one task cannot be active in multiple departments");
            context.Assert(fixture.Models.Assignments.TryPauseTask(
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    taskA.Identity.TaskId,
                    taskA.Revision).Succeeded &&
                    fixture.Models.Assignments.TryResumeTask(
                        102,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        taskA.Identity.TaskId).Succeeded &&
                    fixture.Models.Assignments.TryGetTask(
                        taskA.Identity.TaskId,
                        out AIModelTaskAssignment resumedTask) &&
                    resumedTask.State == AIModelTaskLifecycleState.Active &&
                    resumedTask.DepartmentId == 102,
                "AIModelAssignments: paused task resumes under a different department without duplication");
            context.Assert(fixture.Models.Assignments.TryPauseTask(
                    102,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    taskA.Identity.TaskId,
                    taskA.Revision).Status == AIModelTaskOperationStatus.StaleRevision,
                "AIModelAssignments: reject a stale lifecycle revision");
            context.Assert(fixture.Models.Assignments.TryGetAssignment(
                    102,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    out string assigned,
                    out _) && assigned == "project-assign-a",
                "AIModelAssignments: retrieve the resumed assignment after owner and department validation");

            context.Assert(!fixture.Models.Assignments.TryAssign(
                    101,
                    1,
                    "project-assign-a",
                    out _) &&
                    !fixture.Models.Assignments.TryAssign(
                        999,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        "project-assign-a",
                        out _),
                "AIModelAssignments: reject ordinary rooms and missing departments");

            context.Assert(fixture.Models.Assignments.TryAssign(
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    "project-assign-b",
                    out _) &&
                    fixture.Models.Assignments.TryGetAssignment(
                        101,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        out assigned,
                        out _) &&
                    assigned == "project-assign-b",
                "AIModelAssignments: reassignment replaces rather than duplicates the department's project");
            Fixture legacy = CreateFixture(CampaignId, 421, completeResearch: true);
            legacy.Models.TryCreateModel("model-legacy-task", "ai-model.graphics", out _, out _);
            legacy.Models.TryCreateInitialProject(
                "project-legacy-task",
                "model-legacy-task",
                out _,
                out _);
            legacy.Models.TryPrepareProject("project-legacy-task", out _);
            legacy.Models.PublishState(new AIModelManager.AIModelManagerState(
                new[] { GetModel(legacy.Models, "model-legacy-task") },
                new[] { GetProject(legacy.Models, "project-legacy-task") },
                new Dictionary<int, string>
                {
                    [101] = "project-legacy-task",
                    [102] = "project-legacy-task"
                },
                0,
                0));
            context.Assert(legacy.Models.Assignments.CaptureAssignments().Count == 1 &&
                    legacy.Models.Assignments.CaptureAssignments().ContainsKey(101),
                "AIModelAssignments: legacy duplicate task bindings restore as one deterministic active binding");

            fixture.Context.Current = PlayerCompanyContextResult.AvailableFor(Guid.NewGuid(), 421);
            context.Assert(!fixture.Models.Assignments.TryGetAssignment(
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    out _,
                    out _),
                "AIModelAssignments: reject access under a mismatched campaign");
            fixture.Context.Current = PlayerCompanyContextResult.AvailableFor(CampaignId, 422);
            context.Assert(!fixture.Models.Assignments.TryAssign(
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    "project-assign-a",
                    out _),
                "AIModelAssignments: reject assignment under a mismatched company");
            fixture.Context.Current = PlayerCompanyContextResult.AvailableFor(CampaignId, 421);

            context.Assert(fixture.Models.Assignments.TryRemoveAssignment(
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    out _) &&
                    !fixture.Models.Assignments.TryGetAssignment(
                        101,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        out _,
                        out _),
                "AIModelAssignments: remove assignment safely");

            context.Assert(fixture.Models.Assignments.TryAssign(
                    102,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    "project-assign-a",
                    out _) &&
                    fixture.Models.TryCancelProject("project-assign-a", out _) &&
                    !fixture.Models.Assignments.TryGetAssignment(
                        102,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        out _,
                        out _),
                "AIModelAssignments: cancellation clears project assignments and prevents reassignment");
            context.Assert(fixture.Models.Assignments.TryGetTask(
                    "model-training:project-assign-a",
                    out AIModelTaskAssignment cancelledTask) &&
                    cancelledTask.State == AIModelTaskLifecycleState.Invalidated &&
                    cancelledTask.Reason == AIModelTaskLifecycleReason.ProjectCancelled,
                "AIModelAssignments: cancellation preserves an invalidated task history record");

            Fixture completed = CreateFixture(CampaignId, 421, completeResearch: true);
            var completedModel = new AIModel(
                "model-completed",
                CampaignId.ToString("D"),
                "421",
                "ai-model.graphics",
                new AIModelGameDate(1, 1, 0));
            AIModelTrainingProject completedProject =
                AIModelTrainingProject.CreateInitialDevelopment("project-completed", completedModel);
            completedProject = completedProject.TryTransitionTo(AIModelTrainingProjectState.Prepared).Project;
            completedProject = completedProject.TryTransitionTo(AIModelTrainingProjectState.Training).Project;
            completedProject = completedProject.TryTransitionTo(AIModelTrainingProjectState.TrainingCompleted).Project;
            completed.Models.PublishState(new AIModelManager.AIModelManagerState(
                new[] { completedModel.WithLifecycleState(AIModelLifecycleState.Training) },
                new[] { completedProject },
                new Dictionary<int, string>(),
                0,
                0));
            context.Assert(!completed.Models.Assignments.TryAssign(
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    "project-completed",
                    out _),
                "AIModelAssignments: completed projects cannot receive new department assignments");
        }

        private static void RunTechnologyTaskOwnership(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture(CampaignId, 421, completeResearch: true);
            fixture.Models.TryCreateModel("model-technology-task", "ai-model.graphics", out _, out _);
            fixture.Models.TryCreateInitialProject(
                "project-technology-task",
                "model-technology-task",
                out _,
                out _);

            AIResearchCatalog research = AIResearchCatalog.CreateDefault();
            AIModelCatalog modelCatalog = AIModelCatalog.CreateDefault(research);
            var technologyCatalog = new AIModelTechnologyCatalog(modelCatalog, research);
            var definition = new AIModelTechnologyDefinition(
                "ai-technology.task-test",
                "ai_technology.task_test.name",
                "ai_technology.task_test.description",
                "ai-capability.task-test",
                new[] { "ai-model.graphics" },
                AIModelTechnologyProgressionType.Binary,
                1);
            context.Assert(technologyCatalog.TryRegister(definition, out _),
                "AIModelTasks: create a technology definition for manager-owned objective tests");
            AIModelTechnologyStateSet baseline = AIModelTechnologyStateSet.Create(
                new[]
                {
                    new KeyValuePair<string, AIModelTechnologyState>(
                        definition.Id,
                        new AIModelTechnologyState(false, 0))
                },
                technologyCatalog,
                true);
            context.Assert(fixture.Models.TryCreateTechnologyProjectState(
                    "project-technology-task",
                    baseline,
                    technologyCatalog,
                    out AIModelProjectTechnologyState technologyState,
                    out _) &&
                    fixture.Models.TechnologyRegistryRevision == 1 &&
                    fixture.Models.TryGetTechnologyProjectState(
                        "project-technology-task",
                        out AIModelProjectTechnologyState registeredState,
                        out _) &&
                    ReferenceEquals(technologyState, registeredState),
                "AIModelTasks: register and retrieve immutable technology state through AIModelManager");
            context.Assert(!fixture.Models.TryCreateTechnologyProjectState(
                    "project-technology-task",
                    baseline,
                    technologyCatalog,
                    out _,
                    out _) &&
                    fixture.Models.TechnologyRegistryRevision == 1,
                "AIModelTasks: reject duplicate technology project-state registration without revision change");

            var policyRegistry = new AIModelTechnologyProgressionPolicyRegistry();
            policyRegistry.TryRegister(new NoopTechnologyPolicy(), out _);
            var evaluator = new AIModelTechnologyRequirementEvaluator(technologyCatalog);
            AIModelProjectTechnologyResult objective =
                fixture.Models.TryCreateTechnologyObjective(
                    "project-technology-task",
                    "objective-manager-owned",
                    definition.Id,
                    AIModelTechnologyOperationKind.Acquire,
                    new AIModelTechnologyState(false, 0),
                    1,
                    "ai-technology-policy.test",
                    1,
                    evaluator,
                    null,
                    policyRegistry);
            context.Assert(objective.Succeeded &&
                    objective.Objective.Status == AIModelTechnologyObjectiveStatus.Active &&
                    fixture.Models.TechnologyRegistryRevision == 2,
                "AIModelTasks: register an active objective only through the manager boundary");
            AIModelProjectTechnologyResult duplicate =
                fixture.Models.TryCreateTechnologyObjective(
                    "project-technology-task",
                    "objective-manager-owned",
                    definition.Id,
                    AIModelTechnologyOperationKind.Acquire,
                    new AIModelTechnologyState(false, 0),
                    1,
                    "ai-technology-policy.test",
                    1,
                    evaluator,
                    null,
                    policyRegistry);
            context.Assert(duplicate.Status == AIModelProjectTechnologyStatus.DuplicateObjective &&
                    fixture.Models.TechnologyRegistryRevision == 2,
                "AIModelTasks: reject duplicate objective registration without publishing a revision");

            AIModelTaskOperationResult assigned =
                fixture.Models.Assignments.TryAssignTechnologyObjective(
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    "objective-manager-owned");
            context.Assert(assigned.Succeeded &&
                    assigned.Task.Identity.Type == AIModelTaskType.TechnologyDevelopment &&
                    assigned.Task.Identity.ProjectId == "project-technology-task" &&
                    assigned.Task.Identity.ModelId == "model-technology-task" &&
                    assigned.Task.Identity.ObjectiveId == "objective-manager-owned" &&
                    !fixture.Models.Assignments.TryAssignTechnologyObjective(
                        102,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        "objective-manager-owned").Succeeded,
                "AIModelTasks: technology assignment preserves exact identity and enforces task uniqueness");
            context.Assert(fixture.Models.Assignments.TryInvalidateTask(
                    assigned.Task.Identity.TaskId,
                    assigned.Task.Revision).Status == AIModelTaskOperationStatus.InvalidTransition &&
                    fixture.Models.Assignments.TryCompleteTask(
                        assigned.Task.Identity.TaskId,
                        assigned.Task.Revision).Status == AIModelTaskOperationStatus.InvalidTransition &&
                    fixture.Models.Assignments.TryGetTask(
                        assigned.Task.Identity.TaskId,
                        out AIModelTaskAssignment unchangedTask) &&
                    unchangedTask.State == AIModelTaskLifecycleState.Active,
                "AIModelTasks: reject invalid lifecycle transitions without mutating manager state");
            fixture.Models.Assignments.PublishAssignments(
                fixture.Models.Assignments.CaptureAssignments());
            context.Assert(fixture.Models.Assignments.TryGetTask(
                    assigned.Task.Identity.TaskId,
                    out AIModelTaskAssignment stillActiveTechnologyTask) &&
                    stillActiveTechnologyTask.State == AIModelTaskLifecycleState.Active,
                "AIModelTasks: Phase 6 training-assignment snapshots leave technology tasks untouched");

            AIModelProjectTechnologyResult cancelled =
                fixture.Models.TryCancelTechnologyObjective("objective-manager-owned");
            context.Assert(cancelled.Succeeded &&
                    fixture.Models.Assignments.TryGetTask(
                        assigned.Task.Identity.TaskId,
                        out AIModelTaskAssignment cancelledTask) &&
                    cancelledTask.State == AIModelTaskLifecycleState.Invalidated &&
                    cancelledTask.Reason == AIModelTaskLifecycleReason.ObjectiveUnavailable &&
                    !fixture.Models.Assignments.TryResumeTask(
                        102,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        assigned.Task.Identity.TaskId).Succeeded,
                "AIModelTasks: objective cancellation invalidates its task and prevents resumption");
        }

        private static void RunPersistence(TestRunner.TestContext context, string testDirectory)
        {
            Fixture source = CreateFixture(CampaignId, 421, completeResearch: true);
            source.Models.TryCreateModel("model-persist", "ai-model.graphics", out _, out _);
            source.Models.TryCreateInitialProject("project-persist", "model-persist", out _, out _);
            source.Models.TryPrepareProject("project-persist", out _);
            source.Models.Assignments.TryAssign(
                101,
                AIResearchDepartmentManager.ResearchRoomPhysicalType,
                "project-persist",
                out _);
            JObject payload = (JObject)source.Identity.SaveData();
            context.Assert((int)payload["PayloadVersion"] == CampaignIdentityManager.CurrentPayloadVersion &&
                    payload["ModelData"] != null,
                "AIModels persistence: campaign and model management share one versioned SaveKey payload");

            Fixture captured = CreateFixture(CampaignId, 421, completeResearch: true);
            captured.Models.TryCreateModel("model-captured", "ai-model.graphics", out _, out _);
            AIModelManager.AIModelManagerState capturedState =
                captured.Models.CaptureState(
                    captured.Identity.AttachedAIStudioAssignmentManager);
            captured.Models.TryCreateModel("model-after-capture", "ai-model.graphics", out _, out _);
            JObject capturedFirst = AIModelManagerPersistence.Serialize(capturedState);
            JObject capturedSecond = AIModelManagerPersistence.Serialize(capturedState);
            context.Assert(
                ((JArray)capturedFirst["Models"]).Count == 1 &&
                ((string)capturedFirst["Models"][0]["ModelId"]) == "model-captured" &&
                JToken.DeepEquals(capturedFirst, capturedSecond),
                "AIModels persistence: detached manager/studio capture remains stable and serializes deterministically");
            capturedState.Models[0] = null;
            bool serializationFailed = false;
            try
            {
                AIModelManagerPersistence.Serialize(capturedState);
            }
            catch (NullReferenceException)
            {
                serializationFailed = true;
            }
            context.Assert(
                serializationFailed,
                "AIModels persistence: serialization failure propagates instead of producing an empty payload");

            Fixture restored = CreateFixture(CampaignId, 421, completeResearch: true);
            restored.Identity.LoadData(payload);
            restored.Models.OnSaveLoaded();
            context.Assert(restored.Identity.CampaignId == CampaignId &&
                    restored.Models.TryGetOwnedModel("model-persist", out _, out _) &&
                    restored.Models.TryGetOwnedProject("project-persist", out AIModelTrainingProject project, out _) &&
                    project.State == AIModelTrainingProjectState.Prepared &&
                    restored.Models.Assignments.TryGetAssignment(
                        101,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        out string projectId,
                        out _) &&
                    projectId == "project-persist",
                "AIModels persistence: round-trip model, project, assignment and campaign identity");

            string saveDirectory = Path.Combine(testDirectory, "ai-model-lifecycle");
            SaveIdentity saveIdentity = new SaveIdentity(1, "savegame", saveDirectory);
            var saveManager = new SaveManager();
            saveManager.RegisterSystem(source.Identity);
            saveManager.RegisterSystem(source.Departments);
            PersistenceResult saveResult = saveManager.SaveCurrent(saveIdentity);

            Fixture lifecycleRestored = CreateFixture(CampaignId, 421, completeResearch: true);
            var loadManager = new SaveManager();
            loadManager.RegisterSystem(lifecycleRestored.Identity);
            loadManager.RegisterSystem(lifecycleRestored.Departments);
            PersistenceResult loadResult = loadManager.LoadSave(saveIdentity);
            lifecycleRestored.Identity.OnSaveLoaded();
            lifecycleRestored.Departments.OnSaveLoaded();
            lifecycleRestored.Models.OnSaveLoaded();
            context.Assert(saveResult.IsSuccess && loadResult.IsSuccess &&
                    lifecycleRestored.Identity.CampaignId == CampaignId &&
                    lifecycleRestored.Models.Assignments.TryGetAssignment(
                        101,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        out string lifecycleProjectId,
                        out _) &&
                    lifecycleProjectId == "project-persist",
                "AIModels persistence: SaveManager restores identity before departments and assignments");

            Fixture versioned = CreateFixture(CampaignId, 421, completeResearch: true);
            AIModel releasedModel = CreateReleasedModel(
                "model-version-history",
                CampaignId,
                421,
                out AIModelTrainingProject releasedProject);
            AIModelTrainingContribution releasedContribution =
                CreateReleasedContribution(releasedModel, releasedProject, 421);
            versioned.Models.PublishState(new AIModelManager.AIModelManagerState(
                new[] { releasedModel },
                new[] { releasedProject },
                new Dictionary<int, string>(),
                0,
                0,
                new[] { releasedContribution },
                1m,
                null,
                new Dictionary<Guid, decimal>
                {
                    [releasedContribution.ContributionId] = 1m
                }));
            Fixture versionedRestored = CreateFixture(CampaignId, 421, completeResearch: true);
            versionedRestored.Identity.LoadData(versioned.Identity.SaveData());
            context.Assert(versionedRestored.Models.TryGetOwnedModel(
                    "model-version-history",
                    out AIModel restoredVersionedModel,
                    out _) &&
                    restoredVersionedModel.Versions.Count == 1 &&
                    restoredVersionedModel.Versions[0].SourceTrainingProjectId == releasedProject.ProjectId &&
                    restoredVersionedModel.Versions[0].TechnologySnapshot.Availability ==
                        AIModelTechnologySnapshotAvailability.Captured &&
                    restoredVersionedModel.Versions[0].TechnologySnapshot.States.Count == 0,
                "AIModels persistence: released version history and evaluation provenance survive round trip");

            AIModelTechnologyCatalog technologyCatalog =
                CreateSnapshotTechnologyCatalog();
            AIModelTechnologySnapshot capturedTechnologySnapshot =
                AIModelTechnologySnapshot.Capture(
                    CreateSnapshotTechnologyState(technologyCatalog, level: 2),
                    technologyCatalog,
                    "ai-model.graphics");
            AIModel capturedSnapshotModel = CreateReleasedModel(
                "model-snapshot-persist",
                CampaignId,
                421,
                out AIModelTrainingProject snapshotProject,
                capturedTechnologySnapshot);
            AIModelTrainingContribution snapshotContribution =
                CreateReleasedContribution(capturedSnapshotModel, snapshotProject, 421);
            var snapshotState = new AIModelManager.AIModelManagerState(
                new[] { capturedSnapshotModel },
                new[] { snapshotProject },
                new Dictionary<int, string>(),
                0,
                0,
                new[] { snapshotContribution },
                1m,
                null,
                new Dictionary<Guid, decimal>
                {
                    [snapshotContribution.ContributionId] = 1m
                });
            JObject snapshotPayload = AIModelManagerPersistence.Serialize(snapshotState);
            bool snapshotRoundTrip = AIModelManagerPersistence.TryDeserialize(
                    snapshotPayload,
                    CampaignId,
                    421,
                    AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault()),
                    1m,
                    out AIModelManager.AIModelManagerState restoredSnapshotState,
                    out _) &&
                restoredSnapshotState.Models.Single()
                    .Versions.Single()
                    .TechnologySnapshot.States[SnapshotTechnologyId]
                    .DevelopmentLevel == 2 &&
                JToken.DeepEquals(
                    snapshotPayload,
                    AIModelManagerPersistence.Serialize(restoredSnapshotState));
            context.Assert(
                (int)snapshotPayload["StateVersion"] == 8 &&
                snapshotRoundTrip,
                "AIModels persistence v8: preserve the complete snapshot without a live technology catalog");

            JObject legacyV7 = (JObject)snapshotPayload.DeepClone();
            legacyV7["StateVersion"] = 7;
            foreach (JToken legacyVersion in legacyV7["Models"]
                .SelectMany(modelData => (JArray)modelData["Versions"]))
            {
                ((JObject)legacyVersion).Property("TechnologySnapshot").Remove();
            }
            bool migratedV7 = AIModelManagerPersistence.TryDeserialize(
                    legacyV7,
                    CampaignId,
                    421,
                    AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault()),
                    1m,
                    out AIModelManager.AIModelManagerState migratedV7State,
                    out _,
                    technologyCatalog) &&
                migratedV7State.Models.Single()
                    .Versions.Single()
                    .TechnologySnapshot.Availability ==
                    AIModelTechnologySnapshotAvailability.LegacyUnavailable &&
                migratedV7State.Models.Single()
                    .Versions.Single()
                    .TechnologySnapshot.States.Count == 0;
            JObject migratedV8 = migratedV7
                ? AIModelManagerPersistence.Serialize(migratedV7State)
                : null;
            context.Assert(
                migratedV7 &&
                (int)migratedV8["StateVersion"] == 8 &&
                (string)migratedV8["Models"][0]["Versions"][0]["TechnologySnapshot"]["Availability"] ==
                    AIModelTechnologySnapshotAvailability.LegacyUnavailable.ToString() &&
                ((JArray)migratedV8["Models"][0]["Versions"][0]["TechnologySnapshot"]["States"]).Count == 0,
                "AIModels persistence v8: v7 versions migrate with explicit LegacyUnavailable snapshots and no fabricated states");

            JObject malformedSnapshot = (JObject)snapshotPayload.DeepClone();
            malformedSnapshot["Models"][0]["Versions"][0]["TechnologySnapshot"]["States"][0]
                ["DevelopmentLevel"] = 0;
            context.Assert(
                !AIModelManagerPersistence.TryDeserialize(
                    malformedSnapshot,
                    CampaignId,
                    421,
                    AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault()),
                    1m,
                    out _,
                    out _,
                    technologyCatalog),
                "AIModels persistence v8: reject a snapshot whose level is invalid for its state");

            Fixture sameSave = CreateFixture(CampaignId, 421, completeResearch: true);
            sameSave.Models.TryCreateModel("model-same-save", "ai-model.graphics", out _, out _);
            sameSave.Models.TryCreateInitialProject("project-same-save", "model-same-save", out _, out _);
            sameSave.Models.Assignments.TryAssign(
                101,
                AIResearchDepartmentManager.ResearchRoomPhysicalType,
                "project-same-save",
                out _);
            JObject sameSavePayload = (JObject)sameSave.Identity.SaveData();
            sameSave.Identity.SaveCompleted(saveIdentity, true);
            sameSave.Identity.BeforeSaveLoad(saveIdentity, saveIdentity);
            sameSave.Identity.ResetState();
            sameSave.Identity.OnSaveLoaded();
            context.Assert(sameSave.Identity.CampaignId == CampaignId &&
                    sameSave.Models.TryGetOwnedModel("model-same-save", out _, out _) &&
                    sameSave.Models.TryGetOwnedProject("project-same-save", out _, out _) &&
                    sameSave.Models.Assignments.TryGetAssignment(
                        101,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        out string sameSaveProjectId,
                        out _) &&
                    sameSaveProjectId == "project-same-save" &&
                    JToken.DeepEquals(sameSave.Identity.SaveData(), sameSavePayload),
                "AIModels persistence: same-slot missing identity restores the complete in-memory model payload");

            Fixture migration = CreateFixture(CampaignId, 421, completeResearch: true);
            migration.Identity.LoadData(new JObject
            {
                ["PayloadVersion"] = CampaignIdentityManager.LegacyPayloadVersion,
                ["CampaignId"] = CampaignId.ToString("D")
            });
            JObject migrated = (JObject)migration.Identity.SaveData();
            context.Assert(migration.Identity.CampaignId == CampaignId &&
                    (int)migrated["PayloadVersion"] == CampaignIdentityManager.CurrentPayloadVersion &&
                    (string)migrated["CampaignId"] == CampaignId.ToString("D") &&
                    (int)migrated["ModelData"]["StateVersion"] == 8,
                "AIModels persistence: migrate v1 identity without generating or changing CampaignId");

            string recoveryDirectory = Path.Combine(testDirectory, "ai-model-load-recovery");
            SaveIdentity recoveryIdentity = new SaveIdentity(2, "savegame", recoveryDirectory);
            Fixture recovery = CreateFixture(CampaignId, 421, completeResearch: true);
            recovery.Identity.LoadData(payload);
            var recoverySaveManager = new SaveManager();
            recoverySaveManager.RegisterSystem(recovery.Identity);
            PersistenceResult recoverySave = recoverySaveManager.SaveCurrent(recoveryIdentity);
            JObject recoveryEnvelope = JObject.Parse(
                File.ReadAllText(recoveryIdentity.FullSidecarPath));
            JObject rejectedOnDisk = (JObject)recoveryEnvelope["systems"]["AIModels"].DeepClone();
            rejectedOnDisk["ModelData"]["Models"][0]["OwnerCompanyId"] = "999";
            recoveryEnvelope["systems"]["AIModels"] = rejectedOnDisk;
            File.WriteAllText(
                recoveryIdentity.FullSidecarPath,
                recoveryEnvelope.ToString());
            PersistenceResult recoveryLoad =
                recoverySaveManager.LoadSave(recoveryIdentity);
            recovery.Identity.OnSaveLoaded();
            context.Assert(recoverySave.IsSuccess &&
                    recoveryLoad.IsSuccess &&
                    recovery.Identity.CampaignId == CampaignId &&
                    recovery.Models.TryGetOwnedModel("model-persist", out _, out _) &&
                    recovery.Models.CaptureState().Models.Length == 1 &&
                    JToken.DeepEquals(recovery.Identity.SaveData(), rejectedOnDisk),
                "AIModels persistence: failed SaveManager restore retains pre-load runtime state and rejected payload");

            JObject malformed = (JObject)payload.DeepClone();
            malformed["ModelData"]["Models"][0]["OwnerCompanyId"] = "999";
            Fixture rejected = CreateFixture(CampaignId, 421, completeResearch: true);
            rejected.Identity.LoadData(payload);
            rejected.Identity.LoadData(malformed);
            context.Assert(rejected.Identity.CampaignId == CampaignId &&
                    rejected.Models.TryGetOwnedModel("model-persist", out _, out _) &&
                    JToken.DeepEquals(rejected.Identity.SaveData(), malformed),
                "AIModels persistence: reject cross-company candidate and preserve active model payload");

            JObject malformedCollection = (JObject)payload.DeepClone();
            ((JArray)malformedCollection["ModelData"]["Models"]).Add(new JObject
            {
                ["ModelId"] = "invalid model"
            });
            Fixture atomic = CreateFixture(CampaignId, 421, completeResearch: true);
            atomic.Identity.LoadData(payload);
            atomic.Identity.LoadData(malformedCollection);
            context.Assert(atomic.Identity.CampaignId == CampaignId &&
                    atomic.Models.CaptureState().Models.Length == 1 &&
                    atomic.Models.TryGetOwnedModel("model-persist", out _, out _) &&
                    JToken.DeepEquals(atomic.Identity.SaveData(), malformedCollection),
                "AIModels persistence: malformed later records leave active state unchanged");

            JObject conflicting = (JObject)payload.DeepClone();
            conflicting["CampaignId"] = Guid.NewGuid().ToString("D");
            Fixture campaignConflict = CreateFixture(CampaignId, 421, completeResearch: true);
            campaignConflict.Identity.LoadData(payload);
            campaignConflict.Identity.LoadData(conflicting);
            context.Assert(campaignConflict.Identity.CampaignId == CampaignId &&
                    campaignConflict.Models.TryGetOwnedModel("model-persist", out _, out _) &&
                    JToken.DeepEquals(campaignConflict.Identity.SaveData(), conflicting),
                "AIModels persistence: reject conflicting campaign without changing active state");

            Fixture missingCompany = CreateFixture(CampaignId, 0, completeResearch: true);
            missingCompany.Identity.LoadData(payload);
            context.Assert(missingCompany.Identity.CampaignId == CampaignId &&
                    missingCompany.Models.CaptureState().Models.Length == 0,
                "AIModels persistence: unavailable company leaves active state unchanged");

            JObject oversizedVersion = new JObject
            {
                ["PayloadVersion"] = JToken.Parse("999999999999999999999999999999999999"),
                ["CampaignId"] = CampaignId.ToString("D")
            };
            Fixture invalidVersion = CreateFixture(CampaignId, 421, completeResearch: true);
            invalidVersion.Identity.LoadData(payload);
            invalidVersion.Identity.LoadData(oversizedVersion);
            context.Assert(invalidVersion.Identity.CampaignId == CampaignId &&
                    JToken.DeepEquals(invalidVersion.Identity.SaveData(), oversizedVersion),
                "AIModels persistence: reject out-of-range schema version without replacing active data");
        }

        private static Fixture CreateFixture(Guid campaignId, int companyId, bool completeResearch)
        {
            var identity = new CampaignIdentityManager(
                () => companyId > 0
                    ? PlayerCompanyIdentityValidationResult.AvailableFor(companyId)
                    : PlayerCompanyIdentityValidationResult.Unavailable(
                        PlayerCompanyContextStatus.CompanyUnavailable),
                () => campaignId);
            var context = new MutableContext();
            context.Current = companyId > 0
                ? PlayerCompanyContextResult.AvailableFor(campaignId, companyId)
                : PlayerCompanyContextResult.Unavailable(PlayerCompanyContextStatus.CompanyUnavailable);
            var departments = new AIResearchDepartmentManager();
            departments.LoadData(new JObject
            {
                ["Version"] = 1,
                ["Departments"] = new JArray(
                    DepartmentRecord(101),
                    DepartmentRecord(102)),
                ["InvalidDepartmentIds"] = new JObject()
            });
            AIModelCatalog catalog = AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault());
            var prerequisites = new AIModelPrerequisiteChecker(
                new StaticPrerequisites(completeResearch));
            var models = new AIModelManager(
                () => context.Current,
                catalog,
                prerequisites,
                departments,
                () => new AIModelGameDate(3, 5, 2));
            identity.AttachModelManager(models);
            identity.ResetState();
            identity.OnNewGame();
            context.Current = PlayerCompanyContextResult.AvailableFor(
                identity.CampaignId.Value,
                companyId > 0 ? companyId : 421);
            return new Fixture(identity, models, departments, context);
        }

        private static JObject DepartmentRecord(int id)
        {
            return new JObject
            {
                ["RoomId"] = id,
                ["PhysicalRoomType"] = AIResearchDepartmentManager.ResearchRoomPhysicalType,
                ["Kind"] = AIResearchDepartmentManager.DepartmentKind,
                ["SchemaVersion"] = 1
            };
        }

        private static AIModel GetModel(AIModelManager manager, string modelId)
        {
            if (!manager.TryGetOwnedModel(modelId, out AIModel model, out string error))
                throw new InvalidOperationException(error);
            return model;
        }

        private static AIModelTrainingProject GetProject(
            AIModelManager manager,
            string projectId)
        {
            if (!manager.TryGetOwnedProject(projectId, out AIModelTrainingProject project, out string error))
                throw new InvalidOperationException(error);
            return project;
        }

        private static AIModel CreateReleasedModel(
            string modelId,
            Guid campaignId,
            int companyId,
            out AIModelTrainingProject project,
            AIModelTechnologySnapshot technologySnapshot = null)
        {
            AIModel model = new AIModel(
                modelId,
                campaignId.ToString("D"),
                companyId.ToString(),
                "ai-model.graphics",
                new AIModelGameDate(1, 1, 0));
            project = CreateReleasedProject(model);
            var version = new AIModelVersion(
                modelId,
                1,
                project,
                project.Evaluation,
                new AIModelGameDate(1, 2, 1),
                technologySnapshot ?? AIModelTechnologySnapshot.Empty);
            return model.WithReleasedVersion(version);
        }

        private static AIModelTrainingProject CreateReleasedProject(AIModel model)
        {
            return CreateEvaluatedProject(
                    model,
                    "release-source-" + model.ModelId,
                    sourceVersionNumber: null)
                .TryTransitionTo(AIModelTrainingProjectState.Released)
                .Project;
        }

        private static AIModelTrainingProject CreateEvaluatedProject(
            AIModel model,
            string projectId,
            int? sourceVersionNumber)
        {
            AIModelTrainingProject project = sourceVersionNumber.HasValue
                ? AIModelTrainingProject.CreateImprovement(
                    projectId,
                    model,
                    sourceVersionNumber.Value)
                : AIModelTrainingProject.CreateInitialDevelopment(projectId, model);
            project = project.TryTransitionTo(AIModelTrainingProjectState.Prepared).Project;
            project = project.TryTransitionTo(AIModelTrainingProjectState.Training).Project;
            project = project.WithTrainingProgress(1m, 1, 1m, 1);
            var evaluation = new ModelEvaluationResult(
                "evaluation-" + model.ModelId + "-" + project.ProjectId,
                model.CampaignId,
                model.OwnerCompanyId,
                model.ModelId,
                model.TypeId,
                project.ProjectId,
                sourceVersionNumber,
                "ai-model.evaluation.v1",
                new AIModelGameDate(1, 2, 1),
                new[]
                {
                    new AIModelEvaluationCriterionResult(
                        "quality.score",
                        100m,
                        1m,
                        50m)
                },
                100m,
                true,
                "management-test.v1");
            project = project.TryTransitionTo(
                AIModelTrainingProjectState.EvaluatedPassed,
                evaluation).Project;
            return project;
        }

        private static AIModelTechnologyCatalog CreateSnapshotTechnologyCatalog()
        {
            AIResearchCatalog research = AIResearchCatalog.CreateDefault();
            AIModelCatalog modelCatalog = AIModelCatalog.CreateDefault(research);
            var technologyCatalog = new AIModelTechnologyCatalog(
                modelCatalog,
                research);
            if (!technologyCatalog.TryRegister(
                    new AIModelTechnologyDefinition(
                        SnapshotTechnologyId,
                        "ai_technology.snapshot_test.name",
                        "ai_technology.snapshot_test.description",
                        "ai-capability.snapshot-test",
                        new[] { "ai-model.graphics" },
                        AIModelTechnologyProgressionType.Progressive,
                        3),
                    out string error))
            {
                throw new InvalidOperationException(error);
            }

            return technologyCatalog;
        }

        private static AIModelTechnologyStateSet CreateSnapshotTechnologyState(
            AIModelTechnologyCatalog technologyCatalog,
            int level)
        {
            return AIModelTechnologyStateSet.Create(
                new[]
                {
                    new KeyValuePair<string, AIModelTechnologyState>(
                        SnapshotTechnologyId,
                        new AIModelTechnologyState(true, level))
                },
                technologyCatalog,
                isComplete: true);
        }

        private static void PublishEvaluatedProject(
            AIModelManager manager,
            AIModelTrainingProject evaluatedProject)
        {
            AIModelManager.AIModelManagerState state = manager.CaptureState();
            AIModelTrainingProject[] projects = state.Projects
                .Where(project => !string.Equals(
                    project.ProjectId,
                    evaluatedProject.ProjectId,
                    StringComparison.Ordinal))
                .Concat(new[] { evaluatedProject })
                .ToArray();
            manager.PublishState(new AIModelManager.AIModelManagerState(
                state.Models,
                projects,
                state.Assignments,
                state.ModelSequence,
                state.ProjectSequence,
                state.TrainingContributions,
                state.BaseComputeCapacity,
                state.LastProcessedTrainingWeek,
                state.TrainingContributionConsumption,
                state.AIStudioPayload,
                state.AIStudioState,
                state.AIStudioPayloadRequired,
                state.TaskAssignments,
                state.TaskContributions,
                state.TechnologyProjects));
        }

        private static AIModelTrainingContribution CreateReleasedContribution(
            AIModel model,
            AIModelTrainingProject project,
            int companyId)
        {
            var date = new AIModelGameDate(1, 2, 1);
            var context = PlayerCompanyContextResult.AvailableFor(
                Guid.Parse(model.CampaignId),
                companyId);
            return AIModelTrainingContribution.Restore(
                Guid.NewGuid(),
                model.CampaignId,
                model.OwnerCompanyId,
                1,
                101,
                project.ProjectId,
                project.SourceVersionNumber,
                model.ModelId,
                model.TypeId,
                date,
                new[]
                {
                    new KeyValuePair<string, decimal>(AIModelSkillIds.Graphics, 1m)
                },
                1m,
                AIModelTrainingContributionProcessor.CreateSourceEventId(
                    context,
                    date,
                    101,
                    1),
                AIModelTrainingContributionProcessor.CurrentProcessorVersion);
        }

        private sealed class Fixture
        {
            public CampaignIdentityManager Identity { get; }
            public AIModelManager Models { get; }
            public AIResearchDepartmentManager Departments { get; }
            public MutableContext Context { get; }

            public Fixture(
                CampaignIdentityManager identity,
                AIModelManager models,
                AIResearchDepartmentManager departments,
                MutableContext context)
            {
                Identity = identity;
                Models = models;
                Departments = departments;
                Context = context;
            }
        }

        private sealed class MutableContext
        {
            public PlayerCompanyContextResult Current { get; set; }
        }

        private sealed class StaticPrerequisites : IAIResearchPrerequisiteProvider
        {
            private readonly bool _completed;

            public StaticPrerequisites(bool completed)
            {
                _completed = completed;
            }

            public bool IsAvailable => true;

            public AIResearchPrerequisiteStatus GetNodeStatus(string researchNodeId)
            {
                return _completed
                    ? AIResearchPrerequisiteStatus.Completed
                    : AIResearchPrerequisiteStatus.NotCompleted;
            }
        }

        private sealed class NoopTechnologyPolicy : IAIModelTechnologyProgressionPolicy
        {
            public string Id => "ai-technology-policy.test";
            public int Version => 1;

            public AIModelTechnologyProgressionPolicyResult Evaluate(
                AIModelTechnologyDevelopmentObjective objective,
                AIModelTechnologyDefinition definition,
                AIModelTechnologyState currentState,
                IReadOnlyList<AIModelTechnologyEvidenceAllocation> evidence)
            {
                return AIModelTechnologyProgressionPolicyResult.InsufficientEvidence(
                    "Test policy does not progress objectives.");
            }
        }
    }
}
