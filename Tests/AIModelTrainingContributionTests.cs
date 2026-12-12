using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIModels;
using MGT2_OverhaulMod.Systems.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIModelTrainingContributionTests
    {
        private static readonly Guid CampaignId =
            Guid.Parse("a980f1df-8809-4c64-a621-88f45f43fa99");

        public static void Run(TestRunner.TestContext context)
        {
            RunRoutingAndEligibility(context);
            RunTypedDepartmentTaskRouting(context);
            RunContributionProcessing(context);
            RunCompatibilityBridgeAtomicity(context);
            RunPersistence(context);
        }

        private static void RunRoutingAndEligibility(TestRunner.TestContext context)
        {
            Fixture valid = CreateFixture();
            context.Assert(Route(valid, employeeId: 31, profession: 7).IsReady,
                "AIModelTrainingRouting: accept a verified department and active assigned project");
            context.Assert(Route(valid, employeeId: 32, profession: 2).IsReady,
                "AIModelTrainingRouting: permit an eligible non-researcher profession");
            context.Assert(Route(valid, employeeId: 32, profession: 8).Status ==
                    AIModelTrainingRoutingStatus.EmployeeNotEligible,
                "AIModelTrainingRouting: reject professions outside the established 0-7 range");
            context.Assert(valid.Router.Route(
                    33,
                    2,
                    102,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    102).Status == AIModelTrainingRoutingStatus.NoAssignedProject,
                "AIModelTrainingRouting: reject a department without an assigned project");
            context.Assert(valid.Router.Route(
                    33,
                    2,
                    999,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    999).Status == AIModelTrainingRoutingStatus.DepartmentNotFound,
                "AIModelTrainingRouting: reject a missing department");
            context.Assert(valid.Router.Route(
                    33,
                    2,
                    101,
                    1,
                    101).Status == AIModelTrainingRoutingStatus.DepartmentNotFound,
                "AIModelTrainingRouting: reject a non-research room identity");

            valid.Context.Current = PlayerCompanyContextResult.Unavailable(
                PlayerCompanyContextStatus.CompanyUnavailable);
            context.Assert(Route(valid, 34, 2).Status ==
                    AIModelTrainingRoutingStatus.CampaignUnavailable,
                "AIModelTrainingRouting: fail closed when player-company context is unavailable");
            valid.Context.Current = PlayerCompanyContextResult.AvailableFor(Guid.NewGuid(), 421);
            context.Assert(Route(valid, 35, 2).Status ==
                    AIModelTrainingRoutingStatus.OwnershipMismatch,
                "AIModelTrainingRouting: reject cross-campaign access");
            valid.Context.Current = PlayerCompanyContextResult.AvailableFor(CampaignId, 422);
            context.Assert(Route(valid, 36, 2).Status ==
                    AIModelTrainingRoutingStatus.OwnershipMismatch,
                "AIModelTrainingRouting: reject cross-company access");

            Fixture completed = CreateFixture();
            completed.SetProjectState(AIModelTrainingProjectState.TrainingCompleted);
            context.Assert(Route(completed, 37, 2).Status ==
                    AIModelTrainingRoutingStatus.NoAssignedProject,
                "AIModelTrainingRouting: completed projects are no longer active department tasks");
            Fixture cancelled = CreateFixture();
            cancelled.SetProjectState(AIModelTrainingProjectState.Cancelled);
            context.Assert(Route(cancelled, 38, 2).Status ==
                    AIModelTrainingRoutingStatus.NoAssignedProject,
                "AIModelTrainingRouting: cancelled projects are invalidated department tasks");

            Fixture missingProject = CreateFixture();
            missingProject.Models.Assignments.PublishAssignments(
                new Dictionary<int, string> { [101] = "project-missing" });
            context.Assert(Route(missingProject, 39, 2).Status ==
                    AIModelTrainingRoutingStatus.NoAssignedProject,
                "AIModelTrainingRouting: reject restoration of a task with a missing project");

            Fixture missingModel = CreateFixture();
            AIModelManager.AIModelManagerState state = missingModel.Models.CaptureState();
            missingModel.Models.PublishState(new AIModelManager.AIModelManagerState(
                Array.Empty<AIModel>(),
                state.Projects,
                state.Assignments,
                state.ModelSequence,
                state.ProjectSequence));
            context.Assert(Route(missingModel, 40, 2).Status ==
                    AIModelTrainingRoutingStatus.NoAssignedProject,
                "AIModelTrainingRouting: reject restoration of a task with a missing model");

            Fixture mismatchedSpecialization = CreateFixture(
                "ai-model.experimental",
                AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault()));
            context.Assert(Route(mismatchedSpecialization, 41, 2).Status ==
                    AIModelTrainingRoutingStatus.NoAssignedProject,
                "AIModelTrainingRouting: reject restoration of a task with an unregistered specialization");
        }

        private static void RunTypedDepartmentTaskRouting(TestRunner.TestContext context)
        {
            Fixture training = CreateFixture();
            AIModelDepartmentTaskRoutingResult trainingRoute =
                training.Router.RouteTask(
                    51,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101);
            context.Assert(trainingRoute.IsReady &&
                    trainingRoute.Task.Identity.Type == AIModelTaskType.ModelTraining &&
                    trainingRoute.Task.Revision > 0 &&
                    trainingRoute.Project.ProjectId == "project-training",
                "AIModelTaskRouting: resolve an active model-training assignment with its exact task revision");
            AIModelDepartmentTaskRoutingResult repeatedTrainingRoute =
                training.Router.RouteTask(
                    51,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101);
            context.Assert(repeatedTrainingRoute.IsReady &&
                    repeatedTrainingRoute.Task.Identity.TaskId ==
                        trainingRoute.Task.Identity.TaskId &&
                    repeatedTrainingRoute.Task.Revision == trainingRoute.Task.Revision,
                "AIModelTaskRouting: identical manager state produces a deterministic task and revision");
            context.Assert(training.Router.RouteTask(
                    52,
                    2,
                    102,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    102).Status == AIModelDepartmentTaskRoutingStatus.MissingAssignment,
                "AIModelTaskRouting: report a department with no active assignment");
            context.Assert(training.Router.RouteTask(
                    52,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101,
                    trainingRoute.Task.Identity.TaskId,
                    trainingRoute.Task.Revision + 1).Status ==
                    AIModelDepartmentTaskRoutingStatus.StaleRevision,
                "AIModelTaskRouting: reject a stale task revision");

            Fixture technology = CreateFixture();
            AIModelTechnologyDevelopmentObjective objective =
                CreateActiveTechnologyObjective(technology);
            AIModelTaskOperationResult assigned =
                technology.Models.Assignments.TryAssignTechnologyObjective(
                    102,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    objective.ObjectiveId);
            AIModelDepartmentTaskRoutingResult technologyRoute =
                technology.Router.RouteTask(
                    53,
                    2,
                    102,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    102);
            technology.Models.TryGetTechnologyProjectState(
                "project-training",
                out AIModelProjectTechnologyState stateBeforeRoute,
                out _);
            int contributionsBefore = technology.Models.GetTrainingContributions().Count;
            AIModelTrainingContributionResult rejectedByTrainingProcessor = Process(
                technology,
                53,
                2,
                new Dictionary<string, decimal>
                {
                    [AIModelSkillIds.Graphics] = 50m
                },
                departmentId: 102);
            technology.Models.TryGetTechnologyProjectState(
                "project-training",
                out AIModelProjectTechnologyState stateAfterRoute,
                out _);
            context.Assert(assigned.Succeeded &&
                    technologyRoute.IsReady &&
                    technologyRoute.Task.Identity.Type == AIModelTaskType.TechnologyDevelopment &&
                    technologyRoute.TechnologyObjective.ObjectiveId == objective.ObjectiveId &&
                    technologyRoute.TechnologyState.Allocations.Count == 0 &&
                    technologyRoute.TechnologyState.ProgressionRecords.Count == 0,
                "AIModelTaskRouting: route an active technology assignment to its exact manager-owned objective");
            context.Assert(rejectedByTrainingProcessor.Status ==
                    AIModelTrainingRoutingStatus.TechnologyTaskNotConsumable &&
                    technology.Models.GetTrainingContributions().Count == contributionsBefore &&
                    ReferenceEquals(stateBeforeRoute, stateAfterRoute) &&
                    stateAfterRoute.Allocations.Count == 0 &&
                    stateAfterRoute.ProgressionRecords.Count == 0,
                "AIModelTaskRouting: training processor rejects technology without consuming or advancing work");
            context.Assert(!technology.Models.Assignments.TryAssignTechnologyObjective(
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    objective.ObjectiveId).Succeeded &&
                    technology.Router.RouteTask(
                        54,
                        2,
                        101,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        101,
                        assigned.Task.Identity.TaskId).Status ==
                    AIModelDepartmentTaskRoutingStatus.TaskAssignedElsewhere,
                "AIModelTaskRouting: reject routing the same active task from a second department");
            context.Assert(technology.Router.RouteTask(
                    55,
                    2,
                    102,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    102,
                    assigned.Task.Identity.TaskId,
                    assigned.Task.Revision + 1).Status ==
                    AIModelDepartmentTaskRoutingStatus.StaleRevision,
                "AIModelTaskRouting: reject stale technology task revisions");

            Fixture paused = CreateFixture();
            AIModelDepartmentTaskRoutingResult active =
                paused.Router.RouteTask(
                    56,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101);
            paused.Models.Assignments.TryPauseTask(
                101,
                AIResearchDepartmentManager.ResearchRoomPhysicalType,
                active.Task.Identity.TaskId,
                active.Task.Revision);
            context.Assert(paused.Router.RouteTask(
                    56,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101,
                    active.Task.Identity.TaskId).Status ==
                    AIModelDepartmentTaskRoutingStatus.PausedTask &&
                    paused.Router.RouteTask(
                        56,
                        2,
                        101,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        101).Status ==
                    AIModelDepartmentTaskRoutingStatus.MissingAssignment,
                "AIModelTaskRouting: reject paused tasks and report no active route for the department");
            context.Assert(paused.Models.Assignments.TryResumeTask(
                    102,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    active.Task.Identity.TaskId).Succeeded &&
                    paused.Router.RouteTask(
                        57,
                        2,
                        102,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        102).Task.Identity.TaskId == active.Task.Identity.TaskId &&
                    paused.Router.RouteTask(
                        58,
                        2,
                        101,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        101).Status == AIModelDepartmentTaskRoutingStatus.MissingAssignment,
                "AIModelTaskRouting: resume a paused task in another department without duplicating its route");

            Fixture reassigned = CreateFixture();
            AIModelDepartmentTaskRoutingResult originalTask =
                reassigned.Router.RouteTask(
                        65,
                        2,
                        101,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        101);
            reassigned.Models.TryCreateModel(
                "model-routing-replacement",
                "ai-model.audio",
                out _,
                out _);
            reassigned.Models.TryCreateInitialProject(
                "project-routing-replacement",
                "model-routing-replacement",
                out _,
                out _);
            reassigned.Models.TryPrepareProject("project-routing-replacement", out _);
            reassigned.Models.Assignments.TryAssign(
                101,
                AIResearchDepartmentManager.ResearchRoomPhysicalType,
                "project-routing-replacement",
                out _);
            reassigned.Models.TryStartProjectTraining(
                "project-routing-replacement",
                out _);
            context.Assert(reassigned.Router.RouteTask(
                        66,
                        2,
                        101,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        101).Task.Identity.ProjectId == "project-routing-replacement" &&
                        reassigned.Router.RouteTask(
                            67,
                            2,
                            101,
                            AIResearchDepartmentManager.ResearchRoomPhysicalType,
                            101,
                            originalTask.Task.Identity.TaskId).Status ==
                        AIModelDepartmentTaskRoutingStatus.PausedTask &&
                        reassigned.Models.Assignments.TryResumeTask(
                            101,
                            AIResearchDepartmentManager.ResearchRoomPhysicalType,
                            originalTask.Task.Identity.TaskId).Succeeded &&
                        reassigned.Router.RouteTask(
                            68,
                            2,
                            101,
                            AIResearchDepartmentManager.ResearchRoomPhysicalType,
                            101).Task.Identity.TaskId ==
                        originalTask.Task.Identity.TaskId,
                "AIModelTaskRouting: replacing and resuming tasks routes only the current active task");

            Fixture invalidated = CreateFixture();
            AIModelDepartmentTaskRoutingResult cancellable =
                invalidated.Router.RouteTask(
                    59,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101);
            invalidated.Models.TryCancelProject("project-training", out _);
            context.Assert(invalidated.Router.RouteTask(
                    59,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101,
                    cancellable.Task.Identity.TaskId).Status ==
                    AIModelDepartmentTaskRoutingStatus.InvalidatedTask,
                "AIModelTaskRouting: reject invalidated tasks after project cancellation");

            Fixture changedDuringAcceptance = CreateFixture();
            AIModelDepartmentTaskRoutingResult beforeAssignmentChange =
                changedDuringAcceptance.Router.RouteTask(
                    64,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101);
            bool assignmentChanged = false;
            AIModelTrainingContributionResult staleAcceptance =
                changedDuringAcceptance.Processor.ProcessWorkContribution(
                    64,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101,
                    () =>
                    {
                        if (assignmentChanged)
                            return true;
                        assignmentChanged = true;
                        return changedDuringAcceptance.Models.Assignments.TryPauseTask(
                            101,
                            AIResearchDepartmentManager.ResearchRoomPhysicalType,
                            beforeAssignmentChange.Task.Identity.TaskId,
                            beforeAssignmentChange.Task.Revision).Succeeded;
                    },
                    _ => 80m);
            context.Assert(staleAcceptance.Status == AIModelTrainingRoutingStatus.NoAssignedProject &&
                    changedDuringAcceptance.Models.GetTrainingContributions().Count == 0,
                "AIModelTaskRouting: reject contribution acceptance when the validated task revision changes",
                $"status={staleAcceptance.Status}, count={changedDuringAcceptance.Models.GetTrainingContributions().Count}");

            Fixture staleSource = CreateFixture();
            AIModel staleModel = new AIModel(
                "model-stale-source",
                CampaignId.ToString("D"),
                "421",
                "ai-model.graphics",
                new AIModelGameDate(1, 1, 0));
            AIModelTrainingProject sourceProject = AIModelTrainingProject
                .CreateInitialDevelopment("project-stale-source-original", staleModel)
                .TryTransitionTo(AIModelTrainingProjectState.Prepared).Project
                .TryTransitionTo(AIModelTrainingProjectState.Training).Project
                .WithTrainingProgress(1m, 1, 1m, 1);
            ModelEvaluationResult sourceEvaluation = CreatePassingEvaluation(
                staleModel,
                sourceProject,
                "evaluation-stale-source-original");
            sourceProject = sourceProject.TryTransitionTo(
                AIModelTrainingProjectState.EvaluatedPassed,
                sourceEvaluation).Project;
            sourceProject = sourceProject.TryTransitionTo(
                AIModelTrainingProjectState.Released).Project;
            staleModel = staleModel.WithReleasedVersion(new AIModelVersion(
                staleModel.ModelId,
                1,
                sourceProject,
                sourceEvaluation,
                new AIModelGameDate(1, 2, 1)));
            staleSource.Models.PublishState(new AIModelManager.AIModelManagerState(
                new[] { staleModel },
                new[] { sourceProject },
                new Dictionary<int, string>(),
                0,
                1));
            staleSource.Models.TryCreateImprovementProject(
                "project-stale-source",
                staleModel.ModelId,
                out _,
                out _);
            staleSource.Models.TryPrepareProject("project-stale-source", out _);
            staleSource.Models.Assignments.TryAssign(
                101,
                AIResearchDepartmentManager.ResearchRoomPhysicalType,
                "project-stale-source",
                out _);
            staleSource.Models.TryStartProjectTraining("project-stale-source", out _);
            AIModelDepartmentTaskRoutingResult staleModelRoute =
                staleSource.Router.RouteTask(
                    62,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101);
            AIModelTechnologyDevelopmentObjective staleObjective =
                CreateActiveTechnologyObjective(staleSource, "project-stale-source");
            AIModelTaskOperationResult staleTechnologyTask =
                staleSource.Models.Assignments.TryAssignTechnologyObjective(
                    102,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    staleObjective.ObjectiveId);
            Process(
                staleSource,
                62,
                2,
                new Dictionary<string, decimal>
                {
                    [AIModelSkillIds.Graphics] = 80m
                },
                departmentId: 101);
            staleSource.Models.ProcessTrainingWeek(
                new AIModelGameDate(3, 5, 2),
                new AIModelComputeCapacityService());
            staleSource.Models.TryGetOwnedProject(
                "project-stale-source",
                out AIModelTrainingProject completedImprovement,
                out _);
            ModelEvaluationResult improvementEvaluation = CreatePassingEvaluation(
                staleModel,
                completedImprovement,
                "evaluation-stale-source-improvement");
            staleSource.Models.TryCommitEvaluation(
                completedImprovement,
                staleSource.Context.Current,
                improvementEvaluation,
                out _,
                out _);
            staleSource.Models.TryReleaseVersion(
                completedImprovement.ProjectId,
                improvementEvaluation,
                out _,
                out _,
                out _);
            context.Assert(staleModelRoute.IsReady &&
                    staleTechnologyTask.Succeeded &&
                    staleSource.Router.RouteTask(
                        63,
                        2,
                        102,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType,
                        102,
                        staleTechnologyTask.Task.Identity.TaskId,
                        staleTechnologyTask.Task.Revision).Status ==
                    AIModelDepartmentTaskRoutingStatus.SourceVersionStale,
                "AIModelTaskRouting: reject technology tasks whose exact improvement source version became stale");

            Fixture completed = CreateFixture();
            AIModelDepartmentTaskRoutingResult completable =
                completed.Router.RouteTask(
                    60,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101);
            Process(completed, 60, 2, new Dictionary<string, decimal>
            {
                [AIModelSkillIds.Graphics] = 80m
            });
            completed.Models.ProcessTrainingWeek(
                new AIModelGameDate(3, 5, 2),
                new AIModelComputeCapacityService());
            context.Assert(completed.Router.RouteTask(
                    60,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101,
                    completable.Task.Identity.TaskId).Status ==
                    AIModelDepartmentTaskRoutingStatus.CompletedTask,
                "AIModelTaskRouting: reject completed training targets");

            Fixture foreign = CreateFixture();
            foreign.Context.Current = PlayerCompanyContextResult.AvailableFor(
                CampaignId,
                422);
            context.Assert(foreign.Router.RouteTask(
                    61,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101).Status == AIModelDepartmentTaskRoutingStatus.OwnershipMismatch,
                "AIModelTaskRouting: fail closed when task ownership differs from the active company");
        }

        private static AIModelTechnologyDevelopmentObjective CreateActiveTechnologyObjective(
            Fixture fixture,
            string projectId = "project-training")
        {
            AIResearchCatalog research = AIResearchCatalog.CreateDefault();
            AIModelCatalog modelCatalog = AIModelCatalog.CreateDefault(research);
            var technologyCatalog = new AIModelTechnologyCatalog(modelCatalog, research);
            var definition = new AIModelTechnologyDefinition(
                "ai-technology.routing-test",
                "ai_technology.routing_test.name",
                "ai_technology.routing_test.description",
                "ai-capability.routing-test",
                new[] { "ai-model.graphics" },
                AIModelTechnologyProgressionType.Binary,
                1);
            if (!technologyCatalog.TryRegister(definition, out string registrationError))
                throw new InvalidOperationException(registrationError);
            AIModelTechnologyStateSet baseline = AIModelTechnologyStateSet.Create(
                new[]
                {
                    new KeyValuePair<string, AIModelTechnologyState>(
                        definition.Id,
                        new AIModelTechnologyState(false, 0))
                },
                technologyCatalog,
                true);
            if (!fixture.Models.TryCreateTechnologyProjectState(
                    projectId,
                    baseline,
                    technologyCatalog,
                    out _,
                    out string stateError))
                throw new InvalidOperationException(stateError);
            var policies = new AIModelTechnologyProgressionPolicyRegistry();
            if (!policies.TryRegister(new RoutingTestPolicy(), out string policyError))
                throw new InvalidOperationException(policyError);
            AIModelProjectTechnologyResult created =
                fixture.Models.TryCreateTechnologyObjective(
                    projectId,
                    "objective-routing-test",
                    definition.Id,
                    AIModelTechnologyOperationKind.Acquire,
                    new AIModelTechnologyState(false, 0),
                    1,
                    "ai-technology-policy.routing-test",
                    1,
                    new AIModelTechnologyRequirementEvaluator(technologyCatalog),
                    null,
                    policies);
            if (!created.Succeeded)
                throw new InvalidOperationException(created.Error);
            return created.Objective;
        }

        private static ModelEvaluationResult CreatePassingEvaluation(
            AIModel model,
            AIModelTrainingProject project,
            string resultId)
        {
            return new ModelEvaluationResult(
                resultId,
                model.CampaignId,
                model.OwnerCompanyId,
                model.ModelId,
                model.TypeId,
                project.ProjectId,
                project.SourceVersionNumber,
                "ai-model.evaluation.v1",
                new AIModelGameDate(3, 5, 2),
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
                "routing-test.v1");
        }

        private static void RunContributionProcessing(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture();
            var skills = new Dictionary<string, decimal>
            {
                [AIModelSkillIds.Graphics] = 80m
            };
            AIModelTrainingContributionResult researcher = Process(fixture, 41, 7, skills);
            context.Assert(researcher.IsAccepted &&
                    researcher.Contribution.ContributionValue == 80m &&
                    researcher.TaskContribution != null &&
                    researcher.TaskContribution.ContributionId == researcher.Contribution.ContributionId &&
                    researcher.TaskContribution.SourceEventId == researcher.Contribution.SourceEventId &&
                    researcher.TaskContribution.RoomId == researcher.Contribution.DepartmentId &&
                    researcher.TaskContribution.TaskType == AIModelTaskType.ModelTraining &&
                    researcher.TaskContribution.TaskRevisionAtAcceptance.HasValue,
                "AIModelTrainingContribution: accept researcher work as linked legacy and task-bound records");
            context.Assert(fixture.Models.GetTaskContributions().Count == 1 &&
                    fixture.Models.TryGetTaskContributionSettlement(
                        researcher.Contribution.ContributionId,
                        out AIModelContributionSettlement initialSettlement) &&
                    initialSettlement.AcceptedWork == 80m &&
                    initialSettlement.PendingWork == 80m &&
                    initialSettlement.TrainingConsumedWork == 0m,
                "AIModelTrainingContribution: create an initially pending settlement without claiming Phase 6 consumption");
            AIModelTrainingContributionResult nonResearcher = Process(fixture, 42, 3, skills);
            context.Assert(nonResearcher.IsAccepted &&
                    nonResearcher.Contribution.ContributionValue == 80m,
                "AIModelTrainingContribution: accept non-researcher work with the same specialization skill");
            context.Assert(fixture.Models.GetTrainingContributions().Count == 2 &&
                    fixture.Models.GetTaskContributions().Count == 2,
                "AIModelTrainingContribution: both linked representations are committed once");

            AIModelTrainingContributionResult duplicate = Process(fixture, 42, 3, skills);
            context.Assert(duplicate.Status == AIModelTrainingRoutingStatus.DuplicateContribution &&
                    fixture.Models.GetTrainingContributions().Count == 2 &&
                    fixture.Models.GetTaskContributions().Count == 2,
                "AIModelTrainingContribution: reject repeated source events across both registries");

            Fixture phase6 = CreateFixture();
            AIModelTrainingContributionResult phase6Work = Process(phase6, 49, 3, skills);
            context.Assert(phase6Work.IsAccepted &&
                    phase6.Models.GetTrainingContributions().Any(
                        item => item.ContributionId == phase6Work.Contribution.ContributionId) &&
                    phase6.Models.GetConsumedContributionWork(phase6Work.Contribution.ContributionId) == 0m,
                "AIModelTrainingContribution: Phase 6 receives the legacy record and no work is consumed at intake");
            AIModelTrainingWeekResult phase6Result = phase6.Models.ProcessTrainingWeek(
                new AIModelGameDate(3, 5, 2),
                new AIModelComputeCapacityService());
            context.Assert(phase6Result.Succeeded &&
                    phase6.Models.GetConsumedContributionWork(phase6Work.Contribution.ContributionId) > 0m,
                "AIModelTrainingContribution: existing Phase 6 progression consumes the legacy representation");

            var missingSkills = new Dictionary<string, decimal>();
            AIModelTrainingContributionResult missing = Process(fixture, 43, 3, missingSkills);
            AIModelTrainingContributionResult negative = Process(
                fixture,
                44,
                3,
                new Dictionary<string, decimal> { [AIModelSkillIds.Graphics] = -1m });
            AIModelTrainingContributionResult zero = Process(
                fixture,
                45,
                3,
                new Dictionary<string, decimal> { [AIModelSkillIds.Graphics] = 0m });
            context.Assert(missing.Status == AIModelTrainingRoutingStatus.InvalidEmployeeSkills &&
                    negative.Status == AIModelTrainingRoutingStatus.InvalidEmployeeSkills &&
                    zero.Status == AIModelTrainingRoutingStatus.InvalidContribution &&
                    fixture.Models.GetTrainingContributions().Count == 2,
                "AIModelTrainingContribution: reject missing, negative, and zero-value skill input without mutation");

            AIModelCatalog weightedCatalog = AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault());
            AIModelDefinition weightedDefinition = new AIModelDefinition(
                AIModelType.Create("ai-model.weighted-test", "ai_model.type.weighted_test"),
                new[] { "ai.foundation.computation" },
                new[]
                {
                    new KeyValuePair<string, decimal>(AIModelSkillIds.Graphics, 0.75m),
                    new KeyValuePair<string, decimal>(AIModelSkillIds.Programming, 0.25m)
                },
                new TrainingResourceRequirements(10m, 2),
                new ComputeRequirements(2m),
                "ai_model.description.weighted_test",
                "ai-model.evaluation.v1",
                new[] { "quality.score" },
                new[] { "ai-application.weighted-test" });
            context.Assert(weightedCatalog.TryRegister(weightedDefinition, out _),
                "AIModelTrainingContribution: register test specialization using existing skill weights");
            Fixture weighted = CreateFixture("ai-model.weighted-test", weightedCatalog);
            var weightedSkills = new Dictionary<string, decimal>
            {
                [AIModelSkillIds.Graphics] = 80m,
                [AIModelSkillIds.Programming] = 40m
            };
            AIModelTrainingContributionResult weightedFirst = Process(weighted, 50, 2, weightedSkills);
            AIModelTrainingContributionResult weightedSecond = Process(weighted, 51, 2, weightedSkills);
            context.Assert(weightedFirst.IsAccepted &&
                    weightedSecond.IsAccepted &&
                    weightedFirst.Contribution.ContributionValue == 70m &&
                    weightedSecond.Contribution.ContributionValue == weightedFirst.Contribution.ContributionValue,
                "AIModelTrainingContribution: weighted specialization score is deterministic");

            Fixture invalidWork = CreateFixture();
            AIModelTrainingContributionResult staleAssignment =
                invalidWork.Processor.ProcessWorkContribution(
                    46,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101,
                    () => false,
                    _ => 50m);
            context.Assert(staleAssignment.Status == AIModelTrainingRoutingStatus.EmployeeNotEligible &&
                    invalidWork.Models.GetTrainingContributions().Count == 0,
                "AIModelTrainingContribution: reject changed live assignments without mutation");

            Fixture animation = CreateFixture("ai-model.animation");
            string requestedSkill = null;
            AIModelTrainingContributionResult animationResult =
                animation.Processor.ProcessWorkContribution(
                    47,
                    2,
                    101,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    101,
                    () => true,
                    skillId =>
                    {
                        requestedSkill = skillId;
                        return skillId == AIModelSkillIds.GameDesign ? 65m : (decimal?)null;
                    });
            context.Assert(animationResult.IsAccepted &&
                    requestedSkill == AIModelSkillIds.GameDesign &&
                    animationResult.Contribution.SkillSnapshot.ContainsKey(AIModelSkillIds.GameDesign),
                "AIModelTrainingContribution: animation uses the existing s_gamedesign proxy mapping");

            var mutableSkills = new Dictionary<string, decimal>
            {
                [AIModelSkillIds.Graphics] = 75m
            };
            AIModelTrainingContributionResult snapshotResult = Process(fixture, 48, 2, mutableSkills);
            mutableSkills[AIModelSkillIds.Graphics] = 1m;
            context.Assert(snapshotResult.IsAccepted &&
                    snapshotResult.Contribution.SkillSnapshot[AIModelSkillIds.Graphics] == 75m,
                "AIModelTrainingContribution: accepted skill snapshot is unaffected by later skill changes");
            bool immutableSnapshot = false;
            try
            {
                ((IDictionary<string, decimal>)snapshotResult.Contribution.SkillSnapshot)
                    [AIModelSkillIds.Graphics] = 2m;
            }
            catch (NotSupportedException)
            {
                immutableSnapshot = true;
            }
            context.Assert(immutableSnapshot,
                "AIModelTrainingContribution: callers cannot mutate the recorded skill snapshot");

            Fixture invalidContext = CreateFixture();
            invalidContext.Context.Current = PlayerCompanyContextResult.Unavailable(
                PlayerCompanyContextStatus.CampaignUnknown);
            context.Assert(Process(invalidContext, 52, 2, skills).Status ==
                    AIModelTrainingRoutingStatus.CampaignUnavailable &&
                    invalidContext.Models.GetTrainingContributions().Count == 0,
                "AIModelTrainingContribution: unavailable identity rejects work and leaves state unchanged");
        }

        private static void RunCompatibilityBridgeAtomicity(TestRunner.TestContext context)
        {
            Fixture mismatchedPair = CreateFixture();
            AIModelTaskAssignment task = mismatchedPair.Models.Assignments.GetActiveTask_NoLock(101);
            var taskContribution = new AIModelTrainingTaskContribution(
                Guid.NewGuid(),
                "bridge-mismatched-event",
                CampaignId.ToString("D"),
                "421",
                101,
                71,
                new AIModelGameDate(3, 5, 2),
                task.Identity.TaskId,
                task.Revision,
                AIModelTrainingTaskDestination.FromTaskIdentity(task.Identity),
                60m,
                new Dictionary<string, decimal> { [AIModelSkillIds.Graphics] = 60m },
                AIModelTrainingContributionProcessor.CurrentProcessorVersion);
            var mismatchedLegacy = new AIModelTrainingContribution(
                taskContribution.ContributionId,
                taskContribution.CampaignId,
                taskContribution.OwnerCompanyId,
                taskContribution.EmployeeId,
                taskContribution.DepartmentId,
                task.Identity.ProjectId,
                task.Identity.SourceVersionNumber,
                task.Identity.ModelId,
                task.Identity.SpecializationId,
                taskContribution.ContributionDate,
                taskContribution.SkillSnapshot,
                taskContribution.ContributionValue,
                "bridge-different-event",
                taskContribution.ProcessorVersion);

            bool legacyPairAccepted = mismatchedPair.Models.TryAcceptTaskContribution(
                taskContribution,
                mismatchedLegacy,
                101,
                out AIModelTaskContributionValidationResult legacyPairResult,
                out _,
                out _);
            context.Assert(!legacyPairAccepted &&
                    legacyPairResult.Status == AIModelTaskContributionValidationStatus.InternalFailure &&
                    mismatchedPair.Models.GetTrainingContributions().Count == 0 &&
                    mismatchedPair.Models.GetTaskContributions().Count == 0 &&
                    !mismatchedPair.Models.TryGetTaskContributionSettlement(
                        taskContribution.ContributionId,
                        out _),
                "AIModelTrainingContribution: mismatched legacy counterpart cannot leave a task-bound record accepted");

            Fixture staleTask = CreateFixture();
            AIModelTaskAssignment activeTask = staleTask.Models.Assignments.GetActiveTask_NoLock(101);
            Guid contributionId = Guid.NewGuid();
            const string sourceEventId = "bridge-stale-task-event";
            var staleTaskContribution = new AIModelTrainingTaskContribution(
                contributionId,
                sourceEventId,
                CampaignId.ToString("D"),
                "421",
                101,
                72,
                new AIModelGameDate(3, 5, 2),
                activeTask.Identity.TaskId,
                activeTask.Revision + 1,
                AIModelTrainingTaskDestination.FromTaskIdentity(activeTask.Identity),
                60m,
                new Dictionary<string, decimal> { [AIModelSkillIds.Graphics] = 60m },
                AIModelTrainingContributionProcessor.CurrentProcessorVersion);
            var matchingLegacy = new AIModelTrainingContribution(
                contributionId,
                CampaignId.ToString("D"),
                "421",
                72,
                101,
                activeTask.Identity.ProjectId,
                activeTask.Identity.SourceVersionNumber,
                activeTask.Identity.ModelId,
                activeTask.Identity.SpecializationId,
                new AIModelGameDate(3, 5, 2),
                staleTaskContribution.SkillSnapshot,
                60m,
                sourceEventId,
                AIModelTrainingContributionProcessor.CurrentProcessorVersion);

            bool staleAccepted = staleTask.Models.TryAcceptTaskContribution(
                staleTaskContribution,
                matchingLegacy,
                101,
                out AIModelTaskContributionValidationResult staleResult,
                out _,
                out _);
            context.Assert(!staleAccepted &&
                    staleResult.Status == AIModelTaskContributionValidationStatus.TaskRevisionMismatch &&
                    staleTask.Models.GetTrainingContributions().Count == 0 &&
                    staleTask.Models.GetTaskContributions().Count == 0,
                "AIModelTrainingContribution: failed task-bound acceptance cannot leave an unmatched Phase 6 record");
        }

        private static void RunPersistence(TestRunner.TestContext context)
        {
            Fixture source = CreateFixture();
            AIModelTrainingContributionResult accepted = Process(
                source,
                51,
                2,
                new Dictionary<string, decimal>
                {
                    [AIModelSkillIds.Graphics] = 92m
                });
            JObject payload = (JObject)source.Identity.SaveData();
            context.Assert(accepted.IsAccepted &&
                    (int)payload["ModelData"]["StateVersion"] == 7 &&
                    ((JArray)payload["ModelData"]["TrainingContributions"]).Count == 1,
                "AIModelTrainingPersistence: accepted records are stored in AIModels inner state v7");

            Fixture restored = CreateFixture();
            restored.Identity.LoadData(payload);
            restored.Models.OnSaveLoaded();
            AIModelTrainingContributionResult replayed = Process(
                restored,
                51,
                2,
                new Dictionary<string, decimal>
                {
                    [AIModelSkillIds.Graphics] = 92m
                });
            context.Assert(restored.Identity.CampaignId == CampaignId &&
                    restored.Models.GetTrainingContributions().Count == 1 &&
                    replayed.Status == AIModelTrainingRoutingStatus.DuplicateContribution,
                "AIModelTrainingPersistence: round trip preserves records and blocks replay after load");

            JObject versionTwo = (JObject)payload.DeepClone();
            versionTwo["ModelData"]["StateVersion"] = 2;
            ((JObject)versionTwo["ModelData"]["TrainingContributions"][0])
                .Property("SourceVersionNumber").Remove();
            Fixture migratedVersionTwo = CreateFixture();
            migratedVersionTwo.Identity.LoadData(versionTwo);
            context.Assert(migratedVersionTwo.Identity.CampaignId == CampaignId &&
                    migratedVersionTwo.Models.GetTrainingContributions().Count == 1 &&
                    migratedVersionTwo.Models.GetTrainingContributions()[0].SourceVersionNumber == null,
                "AIModelTrainingPersistence: prior AIModels inner state v2 migrates contribution source version from its project");

            JObject legacyState = (JObject)payload.DeepClone();
            legacyState["ModelData"]["StateVersion"] = 1;
            legacyState["ModelData"]["TrainingContributions"].Parent.Remove();
            Fixture legacy = CreateFixture();
            legacy.Identity.LoadData(legacyState);
            context.Assert(legacy.Identity.CampaignId == CampaignId &&
                    legacy.Models.GetTrainingContributions().Count == 0,
                "AIModelTrainingPersistence: prior AIModels inner state v1 migrates with empty contribution history");

            JObject malformed = (JObject)payload.DeepClone();
            malformed["ModelData"]["TrainingContributions"][0]["ContributionValue"] = 999m;
            Fixture rejected = CreateFixture();
            rejected.Identity.LoadData(payload);
            rejected.Identity.LoadData(malformed);
            context.Assert(rejected.Identity.CampaignId == CampaignId &&
                    rejected.Models.GetTrainingContributions().Count == 1 &&
                    JToken.DeepEquals(rejected.Identity.SaveData(), malformed),
                "AIModelTrainingPersistence: malformed contribution leaves active training state unchanged");

            JObject foreign = (JObject)payload.DeepClone();
            foreign["ModelData"]["TrainingContributions"][0]["OwnerCompanyId"] = "422";
            Fixture ownershipRejected = CreateFixture();
            ownershipRejected.Identity.LoadData(payload);
            ownershipRejected.Identity.LoadData(foreign);
            context.Assert(ownershipRejected.Identity.CampaignId == CampaignId &&
                    ownershipRejected.Models.GetTrainingContributions().Count == 1 &&
                    JToken.DeepEquals(ownershipRejected.Identity.SaveData(), foreign),
                "AIModelTrainingPersistence: contribution ownership mismatch leaves active state unchanged");

            JObject duplicate = (JObject)payload.DeepClone();
            ((JArray)duplicate["ModelData"]["TrainingContributions"]).Add(
                duplicate["ModelData"]["TrainingContributions"][0].DeepClone());
            Fixture duplicateRejected = CreateFixture();
            duplicateRejected.Identity.LoadData(payload);
            duplicateRejected.Identity.LoadData(duplicate);
            context.Assert(duplicateRejected.Identity.CampaignId == CampaignId &&
                    duplicateRejected.Models.GetTrainingContributions().Count == 1 &&
                    JToken.DeepEquals(duplicateRejected.Identity.SaveData(), duplicate),
                "AIModelTrainingPersistence: duplicate contribution identities leave active state unchanged");
        }

        private static AIModelTrainingRoutingResult Route(
            Fixture fixture,
            int employeeId,
            int profession)
        {
            return fixture.Router.Route(
                employeeId,
                profession,
                101,
                AIResearchDepartmentManager.ResearchRoomPhysicalType,
                101);
        }

        private static AIModelTrainingContributionResult Process(
            Fixture fixture,
            int employeeId,
            int profession,
            IReadOnlyDictionary<string, decimal> skills,
            int departmentId = 101)
        {
            return fixture.Processor.ProcessWorkContribution(
                employeeId,
                profession,
                departmentId,
                AIResearchDepartmentManager.ResearchRoomPhysicalType,
                departmentId,
                () => true,
                skillId => skills.TryGetValue(skillId, out decimal value)
                    ? value
                    : (decimal?)null);
        }

        private static Fixture CreateFixture(
            string specializationId = "ai-model.graphics",
            AIModelCatalog catalog = null)
        {
            catalog = catalog ?? AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault());
            var context = new MutableContext
            {
                Current = PlayerCompanyContextResult.AvailableFor(CampaignId, 421)
            };
            var departments = new AIResearchDepartmentManager();
            departments.LoadData(new JObject
            {
                ["Version"] = 1,
                ["Departments"] = new JArray(
                    DepartmentRecord(101),
                    DepartmentRecord(102)),
                ["InvalidDepartmentIds"] = new JObject()
            });
            var identity = new CampaignIdentityManager(
                () => PlayerCompanyIdentityValidationResult.AvailableFor(421),
                () => CampaignId);
            var prerequisites = new AIModelPrerequisiteChecker(
                new StaticPrerequisites());
            var models = new AIModelManager(
                () => context.Current,
                catalog,
                prerequisites,
                departments,
                () => new AIModelGameDate(3, 5, 2));
            identity.AttachModelManager(models);
            identity.OnNewGame();
            context.Current = PlayerCompanyContextResult.AvailableFor(
                identity.CampaignId.Value,
                421);

            AIModel model;
            AIModelTrainingProject project;
            if (catalog.TryGetDefinition(specializationId, out _))
            {
                models.TryCreateModel("model-training", specializationId, out model, out _);
                models.TryCreateInitialProject("project-training", model.ModelId, out project, out _);
            }
            else
            {
                model = new AIModel(
                    "model-training",
                    CampaignId.ToString("D"),
                    "421",
                    specializationId,
                    new AIModelGameDate(1, 1, 0));
                project = AIModelTrainingProject.CreateInitialDevelopment(
                    "project-training",
                    model);
            }

            project = project.TryTransitionTo(AIModelTrainingProjectState.Prepared).Project;
            project = project.TryTransitionTo(AIModelTrainingProjectState.Training).Project;
            model = model.WithLifecycleState(AIModelLifecycleState.Training);
            models.PublishState(new AIModelManager.AIModelManagerState(
                new[] { model },
                new[] { project },
                new Dictionary<int, string> { [101] = project.ProjectId },
                0,
                0));

            var router = new AIModelTrainingWorkRouter(
                () => context.Current,
                models,
                catalog,
                departments);
            var processor = new AIModelTrainingContributionProcessor(
                router,
                models,
                () => new AIModelGameDate(3, 5, 2));
            processor.Initialize();
            return new Fixture(identity, context, models, router, processor);
        }

        private static void SetProjectState(
            this Fixture fixture,
            AIModelTrainingProjectState targetState)
        {
            fixture.Models.TryGetOwnedModel("model-training", out AIModel model, out _);
            fixture.Models.TryGetOwnedProject("project-training", out AIModelTrainingProject project, out _);
            while (project.State != targetState)
            {
                AIModelProjectTransitionResult transition = project.TryTransitionTo(targetState);
                if (!transition.Succeeded)
                    throw new InvalidOperationException(transition.Error);
                project = transition.Project;
            }
            AIModelLifecycleState modelState = model.CurrentVersionNumber > 0
                ? AIModelLifecycleState.Released
                : AIModelLifecycleState.Development;
            fixture.Models.PublishState(new AIModelManager.AIModelManagerState(
                new[] { model.WithLifecycleState(modelState) },
                new[] { project },
                new Dictionary<int, string> { [101] = project.ProjectId },
                0,
                0));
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

        private sealed class Fixture
        {
            public CampaignIdentityManager Identity { get; }
            public MutableContext Context { get; }
            public AIModelManager Models { get; }
            public AIModelTrainingWorkRouter Router { get; }
            public AIModelTrainingContributionProcessor Processor { get; }

            public Fixture(
                CampaignIdentityManager identity,
                MutableContext context,
                AIModelManager models,
                AIModelTrainingWorkRouter router,
                AIModelTrainingContributionProcessor processor)
            {
                Identity = identity;
                Context = context;
                Models = models;
                Router = router;
                Processor = processor;
            }
        }

        private sealed class MutableContext
        {
            public PlayerCompanyContextResult Current { get; set; }
        }

        private sealed class StaticPrerequisites : IAIResearchPrerequisiteProvider
        {
            public bool IsAvailable => true;
            public AIResearchPrerequisiteStatus GetNodeStatus(string researchNodeId) =>
                AIResearchPrerequisiteStatus.Completed;
        }

        private sealed class RoutingTestPolicy : IAIModelTechnologyProgressionPolicy
        {
            public string Id => "ai-technology-policy.routing-test";
            public int Version => 1;

            public AIModelTechnologyProgressionPolicyResult Evaluate(
                AIModelTechnologyDevelopmentObjective objective,
                AIModelTechnologyDefinition definition,
                AIModelTechnologyState currentState,
                IReadOnlyList<AIModelTechnologyEvidenceAllocation> evidence)
            {
                return AIModelTechnologyProgressionPolicyResult.InsufficientEvidence(
                    "Routing tests do not progress technology.");
            }
        }
    }
}
