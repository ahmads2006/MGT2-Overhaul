using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIModels;
using MGT2_OverhaulMod.Systems.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIStudioAssignmentTests
    {
        private static readonly Guid CampaignId =
            Guid.Parse("a4dd5686-5f45-43b6-9637-97c3bb0cb136");
        private const int CompanyId = 421;

        public static void Run(TestRunner.TestContext context)
        {
            ProjectBindingValidation(context);
            AssignmentValidationAndPolicy(context);
            VersionPinningAndAtomicity(context);
        }

        private static void ProjectBindingValidation(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture();
            AIStudioOperationResult<AIStudioProjectBinding> bound =
                fixture.Assignments.BindProject(1);
            context.Assert(bound.Succeeded &&
                    bound.Value.CampaignId == CampaignId &&
                    bound.Value.OwnerCompanyId == CompanyId &&
                    bound.Value.VanillaGameId == 1 &&
                    bound.Value.ProjectStatusSnapshot == AIStudioProjectStatus.InDevelopment &&
                    bound.Value.BindingId.Contains(CampaignId.ToString("N")),
                "AI Studio: bind a verified in-development project using campaign/company/game identity");

            AIStudioOperationResult<AIStudioProjectBinding> duplicate =
                fixture.Assignments.BindProject(1);
            context.Assert(!duplicate.Succeeded &&
                    duplicate.Status == AIStudioOperationStatus.DuplicateBinding &&
                    fixture.Assignments.GetProjectBinding(1).Value.BindingId == bound.Value.BindingId,
                "AI Studio: reject duplicate project bindings deterministically");

            context.Assert(!fixture.Assignments.BindProject(-1).Succeeded &&
                    !fixture.Assignments.BindProject(99).Succeeded,
                "AI Studio: reject invalid IDs and missing projects");

            fixture.Resolver.Set(2, 9, AIStudioProjectStatus.InDevelopment);
            fixture.Resolver.Set(3, CompanyId, AIStudioProjectStatus.Shelved);
            fixture.Resolver.Set(4, CompanyId, AIStudioProjectStatus.Released);
            fixture.Resolver.Set(5, CompanyId, AIStudioProjectStatus.Unverifiable);
            fixture.Resolver.Set(6, CompanyId, (AIStudioProjectStatus)99);
            fixture.Resolver.SetResolution(
                8,
                new AIStudioProjectResolution(9, CompanyId, AIStudioProjectStatus.InDevelopment));
            fixture.Resolver.SetResolution(10, null);
            context.Assert(
                fixture.Assignments.BindProject(2).Status == AIStudioOperationStatus.IdentityMismatch &&
                fixture.Assignments.BindProject(3).Status == AIStudioOperationStatus.ProjectNotEligible &&
                fixture.Assignments.BindProject(4).Status == AIStudioOperationStatus.ProjectNotEligible &&
                fixture.Assignments.BindProject(5).Status == AIStudioOperationStatus.ProjectUnavailable &&
                fixture.Assignments.BindProject(6).Status == AIStudioOperationStatus.ProjectUnavailable &&
                fixture.Assignments.BindProject(8).Status == AIStudioOperationStatus.ProjectUnavailable &&
                fixture.Assignments.BindProject(10).Status == AIStudioOperationStatus.ProjectUnavailable,
                "AI Studio: reject NPC-owned, shelved, released, and unverifiable/invalid-status projects");
            fixture.Resolver.Set(2, CompanyId, AIStudioProjectStatus.InDevelopment);
            context.Assert(
                fixture.Assignments.GetProjectBinding(2).Status == AIStudioOperationStatus.BindingMissing,
                "AI Studio: rejected project bindings do not leave partial manager state");

            fixture.Context.Current =
                PlayerCompanyContextResult.AvailableFor(Guid.NewGuid(), CompanyId);
            context.Assert(
                fixture.Assignments.GetProjectBinding(1).Status == AIStudioOperationStatus.BindingMissing,
                "AI Studio: campaign-scoped project key does not expose a binding from another campaign");
            fixture.Context.Current =
                PlayerCompanyContextResult.AvailableFor(CampaignId, CompanyId + 1);
            fixture.Resolver.Set(1, CompanyId, AIStudioProjectStatus.InDevelopment);
            context.Assert(
                fixture.Assignments.BindProject(1).Status == AIStudioOperationStatus.IdentityMismatch,
                "AI Studio: reject a game project whose owner differs from the current company");
            fixture.Context.Current =
                PlayerCompanyContextResult.Unavailable(PlayerCompanyContextStatus.CampaignUnknown);
            context.Assert(
                fixture.Assignments.BindProject(1).Status == AIStudioOperationStatus.ContextUnavailable,
                "AI Studio: fail closed when current campaign/company context is unavailable");
        }

        private static void AssignmentValidationAndPolicy(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture();
            context.Assert(
                fixture.Assignments.AssignModel(
                    1,
                    AIStudioWorkCategory.Graphics,
                    "model-graphics",
                    AIModelVersion.CreateVersionId("model-graphics", 1)).Status ==
                    AIStudioOperationStatus.BindingMissing,
                "AI Studio: reject model assignment until the project has been bound");
            fixture.Assignments.BindProject(1);

            AIStudioOperationResult<AIStudioModelAssignment> graphics =
                fixture.Assignments.AssignModel(
                    1,
                    AIStudioWorkCategory.Graphics,
                    "model-graphics",
                    AIModelVersion.CreateVersionId("model-graphics", 1));
            context.Assert(graphics.Succeeded &&
                    graphics.Value.ModelId == "model-graphics" &&
                    graphics.Value.SpecializationId == "ai-model.graphics" &&
                    graphics.Value.WorkCategory == AIStudioWorkCategory.Graphics &&
                    graphics.Value.VersionId == AIModelVersion.CreateVersionId("model-graphics", 1),
                "AI Studio: assign an owned model's exact passing released version to a supported workflow");

            context.Assert(
                fixture.Assignments.AssignModel(
                    1,
                    AIStudioWorkCategory.Graphics,
                    "model-graphics",
                    AIModelVersion.CreateVersionId("model-graphics", 1)).Status ==
                    AIStudioOperationStatus.AssignmentConflict &&
                fixture.Assignments.AssignModel(
                    1,
                    AIStudioWorkCategory.Audio,
                    "model-graphics",
                    AIModelVersion.CreateVersionId("model-graphics", 1)).Status ==
                    AIStudioOperationStatus.UnsupportedWorkflow,
                "AI Studio: prevent blending and reject specialization/workflow mismatches");

            AddForeignModel(
                fixture,
                "model-foreign-company",
                CampaignId,
                CompanyId + 1,
                "ai-model.graphics");
            AddForeignModel(
                fixture,
                "model-foreign-campaign",
                Guid.NewGuid(),
                CompanyId,
                "ai-model.graphics");
            fixture.Resolver.Set(7, CompanyId, AIStudioProjectStatus.InDevelopment);
            context.Assert(fixture.Assignments.BindProject(7).Succeeded &&
                    fixture.Assignments.AssignModel(
                        7,
                        AIStudioWorkCategory.Graphics,
                        "model-foreign-company",
                        AIModelVersion.CreateVersionId("model-foreign-company", 1)).Status ==
                    AIStudioOperationStatus.ModelUnavailable &&
                    fixture.Assignments.AssignModel(
                        7,
                        AIStudioWorkCategory.Graphics,
                        "model-foreign-campaign",
                        AIModelVersion.CreateVersionId("model-foreign-campaign", 1)).Status ==
                    AIStudioOperationStatus.ModelUnavailable,
                "AI Studio: reject models owned by another company or campaign");

            AIStudioOperationResult<AIStudioModelAssignment> missingModel =
                fixture.Assignments.ReplaceAssignment(
                    1,
                    AIStudioWorkCategory.Graphics,
                    "model-missing",
                    AIModelVersion.CreateVersionId("model-missing", 1));
            context.Assert(
                missingModel.Status == AIStudioOperationStatus.ModelUnavailable,
                "AI Studio: report missing models rather than misclassifying them as unsupported specializations");

            context.Assert(
                fixture.Assignments.AssignModel(
                    1,
                    AIStudioWorkCategory.Graphics,
                    "model-unreleased",
                    AIModelVersion.CreateVersionId("model-unreleased", 1)).Status ==
                    AIStudioOperationStatus.VersionUnavailable &&
                fixture.Assignments.AssignModel(
                    1,
                    AIStudioWorkCategory.Graphics,
                    "model-graphics",
                    "model-graphics.version-000099").Status ==
                    AIStudioOperationStatus.VersionUnavailable,
                "AI Studio: reject unreleased models and missing exact version IDs");

            context.Assert(
                fixture.Assignments.AssignModel(
                    1,
                    AIStudioWorkCategory.Gameplay,
                    "model-intelligence",
                    AIModelVersion.CreateVersionId("model-intelligence", 1)).Status ==
                    AIStudioOperationStatus.UnsupportedWorkflow &&
                fixture.Assignments.AssignModel(
                    1,
                    AIStudioWorkCategory.Technical,
                    "model-animation",
                    AIModelVersion.CreateVersionId("model-animation", 1)).Status ==
                    AIStudioOperationStatus.UnsupportedWorkflow,
                "AI Studio: leave Gameplay, Animation/Motion, and Game Intelligence workflows unsupported");

            AIStudioOperationResult<AIStudioModelAssignment> programming =
                fixture.Assignments.AssignModel(
                    1,
                    AIStudioWorkCategory.Technical,
                    "model-programming",
                    AIModelVersion.CreateVersionId("model-programming", 1));
            AIStudioOperationResult<AIStudioModelAssignment> audio =
                fixture.Assignments.AssignModel(
                    1,
                    AIStudioWorkCategory.Audio,
                    "model-audio",
                    AIModelVersion.CreateVersionId("model-audio", 1));
            context.Assert(programming.Succeeded && audio.Succeeded &&
                    fixture.Assignments.GetAssignmentsForProject(1).Value.Count == 3,
                "AI Studio: permit separate supported workflow assignments without automatic model blending");

            fixture.Resolver.Set(11, CompanyId, AIStudioProjectStatus.InDevelopment);
            var explicitlyMultiWorkflowCatalog = new AIStudioWorkflowSupportCatalog(
                new[]
                {
                    new KeyValuePair<string, AIStudioWorkCategory>(
                        "ai-model.graphics",
                        AIStudioWorkCategory.Graphics),
                    new KeyValuePair<string, AIStudioWorkCategory>(
                        "ai-model.graphics",
                        AIStudioWorkCategory.Technical)
                });
            var explicitlyConfiguredManager = new AIStudioAssignmentManager(
                new AIStudioEligibilityValidator(
                    new MutableContextProvider(fixture.Context),
                    fixture.Resolver,
                    fixture.Models,
                    explicitlyMultiWorkflowCatalog));
            bool multiWorkflowAllowed =
                explicitlyConfiguredManager.BindProject(11).Succeeded &&
                explicitlyConfiguredManager.AssignModel(
                    11,
                    AIStudioWorkCategory.Graphics,
                    "model-graphics",
                    AIModelVersion.CreateVersionId("model-graphics", 1)).Succeeded &&
                explicitlyConfiguredManager.AssignModel(
                    11,
                    AIStudioWorkCategory.Technical,
                    "model-graphics",
                    AIModelVersion.CreateVersionId("model-graphics", 1)).Succeeded;
            context.Assert(multiWorkflowAllowed,
                "AI Studio: allow one model across workflows only when both are explicitly declared supported");

            AIStudioOperationResult<AIStudioModelAssignment> replacement =
                fixture.Assignments.ReplaceAssignment(
                    1,
                    AIStudioWorkCategory.Graphics,
                    "model-programming",
                    AIModelVersion.CreateVersionId("model-programming", 1));
            context.Assert(
                !replacement.Succeeded &&
                    replacement.Status == AIStudioOperationStatus.UnsupportedWorkflow &&
                    fixture.Assignments.GetAssignment(
                        1,
                        AIStudioWorkCategory.Graphics).Value.AssignmentId ==
                    graphics.Value.AssignmentId,
                "AI Studio: failed replacement preserves the existing assignment");

            replacement = fixture.Assignments.ReplaceAssignment(
                1,
                AIStudioWorkCategory.Graphics,
                "model-graphics-alt",
                AIModelVersion.CreateVersionId("model-graphics-alt", 1));
            context.Assert(replacement.Succeeded &&
                    replacement.Value.Revision == graphics.Value.Revision + 1 &&
                    replacement.Value.AssignmentId != graphics.Value.AssignmentId &&
                    fixture.Assignments.GetAssignment(
                        1,
                        AIStudioWorkCategory.Graphics).Value.ModelId == "model-graphics-alt",
                "AI Studio: replacement is explicit and creates a new immutable assignment snapshot");

            AIStudioOperationResult<AIStudioModelAssignment> removed =
                fixture.Assignments.RemoveAssignment(1, AIStudioWorkCategory.Graphics);
            context.Assert(removed.Succeeded &&
                    removed.Value.VersionId == AIModelVersion.CreateVersionId("model-graphics-alt", 1) &&
                    fixture.Assignments.GetAssignment(
                        1,
                        AIStudioWorkCategory.Graphics).Status ==
                    AIStudioOperationStatus.AssignmentMissing &&
                    fixture.Assignments.AssignModel(
                        1,
                        AIStudioWorkCategory.Graphics,
                        "model-graphics",
                        AIModelVersion.CreateVersionId("model-graphics", 1)).Succeeded &&
                    fixture.Models.TryGetOwnedModel("model-graphics", out _, out _),
                "AI Studio: removing an assignment preserves its returned snapshot/model and allows reassignment");
        }

        private static void VersionPinningAndAtomicity(TestRunner.TestContext context)
        {
            Fixture fixture = CreateFixture();
            fixture.Assignments.BindProject(1);
            AIStudioOperationResult<AIStudioModelAssignment> initial =
                fixture.Assignments.AssignModel(
                    1,
                    AIStudioWorkCategory.Graphics,
                    "model-graphics",
                    AIModelVersion.CreateVersionId("model-graphics", 1));
            AIModelModelStateReplace(fixture, "model-graphics", model =>
                model.WithLifecycleState(AIModelLifecycleState.Training));

            AIStudioOperationResult<AIStudioModelAssignment> duringImprovement =
                fixture.Assignments.GetAssignment(1, AIStudioWorkCategory.Graphics);
            context.Assert(initial.Succeeded && duringImprovement.Succeeded &&
                    duringImprovement.Value.VersionId == initial.Value.VersionId,
                "AI Studio: keep an older pinned released version eligible while its model is improving");

            AIModel modelBeforeRelease = GetOwnedModel(fixture, "model-graphics");
            AIModelVersion versionTwo = CreateReleasedVersion(modelBeforeRelease, 2);
            AIModel updated = modelBeforeRelease.WithReleasedVersion(versionTwo);
            AIModelModelStateReplace(fixture, "model-graphics", _ => updated);

            AIStudioOperationResult<AIStudioModelAssignment> afterRelease =
                fixture.Assignments.GetAssignment(1, AIStudioWorkCategory.Graphics);
            context.Assert(afterRelease.Succeeded &&
                    afterRelease.Value.VersionId == initial.Value.VersionId &&
                    afterRelease.Value.VersionId != versionTwo.VersionId &&
                    afterRelease.Value.AssignmentId == initial.Value.AssignmentId,
                "AI Studio: later version release cannot upgrade or mutate an existing assignment");

            int beforeFailureCount =
                fixture.Assignments.GetAssignmentsForProject(1).Value.Count;
            AIStudioOperationResult<AIStudioModelAssignment> failed =
                fixture.Assignments.AssignModel(
                    1,
                    AIStudioWorkCategory.Audio,
                    "model-graphics",
                    AIModelVersion.CreateVersionId("model-graphics", 1));
            context.Assert(!failed.Succeeded &&
                    fixture.Assignments.GetAssignmentsForProject(1).Value.Count == beforeFailureCount,
                "AI Studio: failed assignment leaves all manager state unchanged");

            AIStudioOperationResult<AIStudioModelAssignment> removed =
                fixture.Assignments.RemoveAssignment(1, AIStudioWorkCategory.Graphics);
            AIModel preserved = GetOwnedModel(fixture, "model-graphics");
            bool reassigned = fixture.Assignments.AssignModel(
                1,
                AIStudioWorkCategory.Graphics,
                "model-graphics",
                AIModelVersion.CreateVersionId("model-graphics", 1)).Succeeded;
            context.Assert(removed.Succeeded &&
                    removed.Value.AssignmentId == initial.Value.AssignmentId &&
                    preserved.Versions.Count == 2 &&
                    reassigned,
                "AI Studio: active assignment removal leaves immutable model version history untouched");

            fixture.Resolver.Set(1, CompanyId, AIStudioProjectStatus.Released);
            AIStudioOperationResult<AIStudioModelAssignment> releasedProjectAssignment =
                fixture.Assignments.AssignModel(
                    1,
                    AIStudioWorkCategory.Audio,
                    "model-audio",
                    AIModelVersion.CreateVersionId("model-audio", 1));
            fixture.Resolver.Set(1, CompanyId, AIStudioProjectStatus.InDevelopment);
            AIStudioOperationResult<IReadOnlyList<AIStudioModelAssignment>> activeAssignments =
                fixture.Assignments.GetAssignmentsForProject(1);
            AIStudioOperationResult<IReadOnlyList<AIStudioModelAssignment>> historicalAssignments =
                fixture.Assignments.GetHistoricalAssignmentsForProject(1);
            context.Assert(releasedProjectAssignment.Status ==
                    AIStudioOperationStatus.ProjectNotEligible &&
                    activeAssignments.Status == AIStudioOperationStatus.ProjectNotEligible &&
                    historicalAssignments.Succeeded &&
                    historicalAssignments.Value.Count == beforeFailureCount,
                "AI Studio: observing release latches the binding inactive while preserving historical assignments");

            bool failedEvaluationRejected = false;
            try
            {
                AIModelVersion CreateVersionFromFailedEvaluation(AIModel source)
                {
                    AIModelTrainingProject project =
                        AIModelTrainingProject.CreateInitialDevelopment("failed-release-project", source);
                    project = project.TryTransitionTo(AIModelTrainingProjectState.Prepared).Project;
                    project = project.TryTransitionTo(AIModelTrainingProjectState.Training).Project;
                    project = project.WithTrainingProgress(1m, 1, 1m, 1);
                    var evaluation = new ModelEvaluationResult(
                        "failed-release-evaluation",
                        source.CampaignId,
                        source.OwnerCompanyId,
                        source.ModelId,
                        source.TypeId,
                        project.ProjectId,
                        null,
                        "ai-model.evaluation.v1",
                        new AIModelGameDate(1, 2, 1),
                        new[]
                        {
                            new AIModelEvaluationCriterionResult("quality.score", 10m, 1m, 50m)
                        },
                        10m,
                        false,
                        "ai-studio-test.v1");
                    project = project.TryTransitionTo(
                        AIModelTrainingProjectState.EvaluationFailed,
                        evaluation).Project;
                    project = project.TryTransitionTo(AIModelTrainingProjectState.Released).Project;
                    return new AIModelVersion(
                        source.ModelId,
                        source.CurrentVersionNumber + 1,
                        project,
                        evaluation);
                }

                CreateVersionFromFailedEvaluation(preserved);
            }
            catch (ArgumentException)
            {
                failedEvaluationRejected = true;
            }
            context.Assert(failedEvaluationRejected,
                "AI Studio: failed evaluation cannot be represented as a released model version");
        }

        private static Fixture CreateFixture()
        {
            var context = new MutableContext
            {
                Current = PlayerCompanyContextResult.AvailableFor(CampaignId, CompanyId)
            };
            AIModelCatalog catalog = AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault());
            var models = new AIModelManager(
                () => context.Current,
                catalog,
                new AIModelPrerequisiteChecker(new CompletedResearch()),
                new AIResearchDepartmentManager(),
                () => new AIModelGameDate(1, 1, 1));

            var modelList = new List<AIModel>();
            var projectList = new List<AIModelTrainingProject>();
            AddReleasedModel(models, modelList, projectList, "model-graphics", "ai-model.graphics");
            AddReleasedModel(models, modelList, projectList, "model-graphics-alt", "ai-model.graphics");
            AddReleasedModel(models, modelList, projectList, "model-programming", "ai-model.programming");
            AddReleasedModel(models, modelList, projectList, "model-audio", "ai-model.audio");
            AddReleasedModel(models, modelList, projectList, "model-animation", "ai-model.animation");
            AddReleasedModel(models, modelList, projectList, "model-intelligence", "ai-model.game-intelligence");

            models.TryCreateModel("model-unreleased", "ai-model.graphics", out AIModel unreleased, out _);
            modelList.Add(unreleased);
            models.PublishState(new AIModelManager.AIModelManagerState(
                modelList,
                projectList,
                new Dictionary<int, string>(),
                0,
                projectList.Count));

            var resolver = new MutableProjectResolver();
            resolver.Set(1, CompanyId, AIStudioProjectStatus.InDevelopment);
            var validator = new AIStudioEligibilityValidator(
                new MutableContextProvider(context),
                resolver,
                models,
                AIStudioWorkflowSupportCatalog.CreateInitial(catalog));
            return new Fixture(context, models, resolver, new AIStudioAssignmentManager(validator));
        }

        private static void AddReleasedModel(
            AIModelManager manager,
            ICollection<AIModel> models,
            ICollection<AIModelTrainingProject> projects,
            string modelId,
            string specializationId)
        {
            manager.TryCreateModel(modelId, specializationId, out AIModel model, out _);
            AIModelTrainingProject project = CreateReleasedProject(model, modelId);
            AIModelVersion version = new AIModelVersion(
                modelId,
                1,
                project,
                project.Evaluation,
                new AIModelGameDate(1, 2, 1));
            models.Add(model.WithReleasedVersion(version));
            projects.Add(project);
        }

        private static void AddForeignModel(
            Fixture fixture,
            string modelId,
            Guid campaignId,
            int companyId,
            string specializationId)
        {
            var source = new AIModel(
                modelId,
                campaignId.ToString("D"),
                companyId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                specializationId,
                new AIModelGameDate(1, 1, 1));
            AIModelTrainingProject project = CreateReleasedProject(source, modelId);
            var version = new AIModelVersion(
                modelId,
                1,
                project,
                project.Evaluation,
                new AIModelGameDate(1, 2, 1));
            AIModelManager.AIModelManagerState state = fixture.Models.CaptureState();
            fixture.Models.PublishState(new AIModelManager.AIModelManagerState(
                state.Models.Concat(new[] { source.WithReleasedVersion(version) }),
                state.Projects.Concat(new[] { project }),
                state.Assignments,
                state.ModelSequence,
                state.ProjectSequence,
                state.TrainingContributions,
                state.BaseComputeCapacity,
                state.LastProcessedTrainingWeek,
                state.TrainingContributionConsumption));
        }

        private static AIModelTrainingProject CreateReleasedProject(AIModel model, string suffix)
        {
            AIModelTrainingProject project =
                AIModelTrainingProject.CreateInitialDevelopment("studio-release-" + suffix, model);
            project = project.TryTransitionTo(AIModelTrainingProjectState.Prepared).Project;
            project = project.TryTransitionTo(AIModelTrainingProjectState.Training).Project;
            project = project.WithTrainingProgress(1m, 1, 1m, 1);
            var evaluation = new ModelEvaluationResult(
                "studio-evaluation-" + suffix,
                model.CampaignId,
                model.OwnerCompanyId,
                model.ModelId,
                model.TypeId,
                project.ProjectId,
                null,
                "ai-model.evaluation.v1",
                new AIModelGameDate(1, 2, 1),
                new[]
                {
                    new AIModelEvaluationCriterionResult("quality.score", 100m, 1m, 50m)
                },
                100m,
                true,
                "ai-studio-test.v1");
            project = project.TryTransitionTo(
                AIModelTrainingProjectState.EvaluatedPassed,
                evaluation).Project;
            return project.TryTransitionTo(AIModelTrainingProjectState.Released).Project;
        }

        private static AIModelVersion CreateReleasedVersion(AIModel model, int versionNumber)
        {
            AIModelTrainingProject project = AIModelTrainingProject.CreateImprovement(
                "studio-improvement-" + model.ModelId,
                model,
                model.CurrentVersionNumber);
            project = project.TryTransitionTo(AIModelTrainingProjectState.Prepared).Project;
            project = project.TryTransitionTo(AIModelTrainingProjectState.Training).Project;
            project = project.WithTrainingProgress(1m, 1, 1m, 1);
            var evaluation = new ModelEvaluationResult(
                "studio-improvement-evaluation-" + model.ModelId,
                model.CampaignId,
                model.OwnerCompanyId,
                model.ModelId,
                model.TypeId,
                project.ProjectId,
                model.CurrentVersionNumber,
                "ai-model.evaluation.v1",
                new AIModelGameDate(1, 3, 1),
                new[]
                {
                    new AIModelEvaluationCriterionResult("quality.score", 100m, 1m, 50m)
                },
                100m,
                true,
                "ai-studio-test.v1");
            project = project.TryTransitionTo(
                AIModelTrainingProjectState.EvaluatedPassed,
                evaluation).Project;
            project = project.TryTransitionTo(AIModelTrainingProjectState.Released).Project;
            return new AIModelVersion(
                model.ModelId,
                versionNumber,
                project,
                evaluation,
                new AIModelGameDate(1, 3, 1));
        }

        private static AIModel GetOwnedModel(Fixture fixture, string modelId)
        {
            if (!fixture.Models.TryGetOwnedModel(modelId, out AIModel model, out string error))
                throw new InvalidOperationException(error);
            return model;
        }

        private static void AIModelModelStateReplace(
            Fixture fixture,
            string modelId,
            Func<AIModel, AIModel> replace)
        {
            AIModelManager.AIModelManagerState state = fixture.Models.CaptureState();
            AIModel[] models = state.Models
                .Select(model => string.Equals(model.ModelId, modelId, StringComparison.Ordinal)
                    ? replace(model)
                    : model)
                .ToArray();
            fixture.Models.PublishState(new AIModelManager.AIModelManagerState(
                models,
                state.Projects,
                state.Assignments,
                state.ModelSequence,
                state.ProjectSequence,
                state.TrainingContributions,
                state.BaseComputeCapacity,
                state.LastProcessedTrainingWeek,
                state.TrainingContributionConsumption));
        }

        private sealed class Fixture
        {
            public MutableContext Context { get; }
            public AIModelManager Models { get; }
            public MutableProjectResolver Resolver { get; }
            public AIStudioAssignmentManager Assignments { get; }

            public Fixture(
                MutableContext context,
                AIModelManager models,
                MutableProjectResolver resolver,
                AIStudioAssignmentManager assignments)
            {
                Context = context;
                Models = models;
                Resolver = resolver;
                Assignments = assignments;
            }
        }

        private sealed class MutableContext
        {
            public PlayerCompanyContextResult Current { get; set; }
        }

        private sealed class MutableContextProvider : IPlayerCompanyContextProvider
        {
            private readonly MutableContext _context;

            public MutableContextProvider(MutableContext context)
            {
                _context = context;
            }

            public PlayerCompanyContextResult Resolve()
            {
                return _context.Current;
            }
        }

        private sealed class MutableProjectResolver : IAIStudioProjectResolver
        {
            private readonly Dictionary<int, AIStudioProjectResolution> _projects =
                new Dictionary<int, AIStudioProjectResolution>();

            public void Set(
                int gameId,
                int? ownerCompanyId,
                AIStudioProjectStatus status)
            {
                _projects[gameId] = new AIStudioProjectResolution(gameId, ownerCompanyId, status);
            }

            public void SetResolution(int requestedGameId, AIStudioProjectResolution resolution)
            {
                _projects[requestedGameId] = resolution;
            }

            public AIStudioProjectResolution Resolve(int vanillaGameId)
            {
                return _projects.TryGetValue(vanillaGameId, out AIStudioProjectResolution resolution)
                    ? resolution
                    : new AIStudioProjectResolution(
                        vanillaGameId,
                        null,
                        AIStudioProjectStatus.Missing);
            }
        }

        private sealed class CompletedResearch : IAIResearchPrerequisiteProvider
        {
            public bool IsAvailable => true;
            public AIResearchPrerequisiteStatus GetNodeStatus(string researchNodeId) =>
                AIResearchPrerequisiteStatus.Completed;
        }
    }
}
