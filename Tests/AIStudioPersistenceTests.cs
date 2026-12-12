using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIModels;
using MGT2_OverhaulMod.Systems.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIStudioPersistenceTests
    {
        private static readonly Guid CampaignId =
            Guid.Parse("688dfbce-72cf-4e27-aab1-532a0902115b");
        private const int CompanyId = 421;

        public static void Run(TestRunner.TestContext context)
        {
            SerializationAndVersionPinning(context);
            LegacyMigrations(context);
            InvalidRestoresAreAtomicAndRetryable(context);
        }

        private static void SerializationAndVersionPinning(TestRunner.TestContext context)
        {
            Fixture empty = CreateFixture();
            JObject emptyPayload = (JObject)empty.Identity.SaveData();
            context.Assert(
                (int)emptyPayload["ModelData"]["StateVersion"] == 8 &&
                (int)emptyPayload["ModelData"]["AIStudio"]["StateVersion"] == 1 &&
                ((JArray)emptyPayload["ModelData"]["AIStudio"]["ProjectBindings"]).Count == 0 &&
                ((JArray)emptyPayload["ModelData"]["AIStudio"]["ModelAssignments"]).Count == 0,
                "AI Studio persistence: serialize an empty studio state in inner schema v8");

            Fixture source = CreateFixture();
            context.Assert(source.Assignments.BindProject(1).Succeeded &&
                    source.Assignments.BindProject(2).Succeeded &&
                    source.Assignments.AssignModel(
                        1,
                        AIStudioWorkCategory.Graphics,
                        "model-graphics",
                        AIModelVersion.CreateVersionId("model-graphics", 1)).Succeeded &&
                    source.Assignments.AssignModel(
                        1,
                        AIStudioWorkCategory.Audio,
                        "model-audio",
                        AIModelVersion.CreateVersionId("model-audio", 1)).Succeeded &&
                    source.Assignments.AssignModel(
                        1,
                        AIStudioWorkCategory.Technical,
                        "model-programming",
                        AIModelVersion.CreateVersionId("model-programming", 1)).Succeeded &&
                    source.Assignments.AssignModel(
                        2,
                        AIStudioWorkCategory.Graphics,
                        "model-graphics",
                        AIModelVersion.CreateVersionId("model-graphics", 1)).Succeeded,
                "AI Studio persistence: create multiple project bindings and supported workflow assignments");

            JObject payload = (JObject)source.Identity.SaveData();
            JObject repeated = (JObject)source.Identity.SaveData();
            JToken studio = payload["ModelData"]["AIStudio"];
            context.Assert(
                JToken.DeepEquals(payload, repeated) &&
                ((JArray)studio["ProjectBindings"]).Count == 2 &&
                ((JArray)studio["ModelAssignments"]).Count == 4 &&
                (string)studio["ModelAssignments"][0]["VersionId"] ==
                    AIModelVersion.CreateVersionId("model-graphics", 1) &&
                JToken.DeepEquals(payload, repeated),
                "AI Studio persistence: serialize deterministically with exact pinned versions");

            Fixture restored = CreateFixture();
            restored.Identity.LoadData(payload);
            AIStudioOperationResult<IReadOnlyList<AIStudioModelAssignment>> assignments =
                restored.Assignments.GetAssignmentsForProject(1);
            bool restoredModelFound = restored.Models.TryGetOwnedModel(
                "model-graphics",
                out AIModel restoredModel,
                out _);
            bool restoredProjectsFound = restored.Models.TryGetOwnedProjects(
                out IReadOnlyList<AIModelTrainingProject> projects,
                out _);
            context.Assert(
                restored.Identity.LastAIStudioRestorationResult?.Succeeded == true &&
                restored.Identity.CampaignId == CampaignId &&
                assignments.Succeeded &&
                assignments.Value.Count == 3 &&
                assignments.Value.Any(item =>
                    item.ModelId == "model-graphics" &&
                    item.VersionId == AIModelVersion.CreateVersionId("model-graphics", 1)) &&
                restoredModelFound &&
                restoredModel.CurrentVersionNumber == 2 &&
                restoredModel.LifecycleState == AIModelLifecycleState.Training &&
                restoredProjectsFound &&
                projects.Any(project => project.State == AIModelTrainingProjectState.Prepared),
                "AI Studio persistence: restore pinned v1 while preserving newer version history and active improvement state",
                $"restore={restored.Identity.LastAIStudioRestorationResult?.Status}: " +
                    $"{restored.Identity.LastAIStudioRestorationResult?.Error ?? "none"}");

            AIStudioOperationResult<AIStudioModelAssignment> exact =
                restored.Assignments.GetAssignment(1, AIStudioWorkCategory.Graphics);
            context.Assert(exact.Succeeded &&
                    exact.Value.VersionId == AIModelVersion.CreateVersionId("model-graphics", 1) &&
                    exact.Value.VersionId != AIModelVersion.CreateVersionId(
                        "model-graphics",
                        restoredModel.CurrentVersionNumber),
                "AI Studio persistence: restoration never upgrades a pinned assignment to the latest version");
        }

        private static void LegacyMigrations(TestRunner.TestContext context)
        {
            for (int version = 1; version <= 5; version++)
            {
                Fixture fixture = CreateFixture();
                JObject payload = new JObject
                {
                    ["PayloadVersion"] = CampaignIdentityManager.CurrentPayloadVersion,
                    ["CampaignId"] = CampaignId.ToString("D"),
                    ["ModelData"] = CreateLegacyModelData(version)
                };
                fixture.Identity.LoadData(payload);
                JObject migrated = (JObject)fixture.Identity.SaveData();
                context.Assert(
                    fixture.Identity.CampaignId == CampaignId &&
                    fixture.Identity.LastAIStudioRestorationResult?.Succeeded == true &&
                    (int)migrated["ModelData"]["StateVersion"] == 8 &&
                    ((JArray)migrated["ModelData"]["AIStudio"]["ProjectBindings"]).Count == 0 &&
                    ((JArray)migrated["ModelData"]["AIStudio"]["ModelAssignments"]).Count == 0,
                    $"AI Studio persistence: migrate inner v{version} to v7 with empty studio state");
            }

            Fixture legacyRoot = CreateFixture();
            legacyRoot.Identity.LoadData(new JObject
            {
                ["PayloadVersion"] = CampaignIdentityManager.LegacyPayloadVersion,
                ["CampaignId"] = CampaignId.ToString("D")
            });
            JObject migratedRoot = (JObject)legacyRoot.Identity.SaveData();
            context.Assert(
                legacyRoot.Identity.CampaignId == CampaignId &&
                (int)migratedRoot["PayloadVersion"] == CampaignIdentityManager.CurrentPayloadVersion &&
                (int)migratedRoot["ModelData"]["StateVersion"] == 8,
                "AI Studio persistence: preserve legacy root campaign identity while emitting inner v8");

            Fixture populatedV5 = CreateFixture();
            JObject populatedV5Payload = (JObject)populatedV5.Identity.SaveData();
            JObject populatedV5ModelData = (JObject)populatedV5Payload["ModelData"];
            populatedV5ModelData["StateVersion"] = 5;
            populatedV5ModelData.Property("AIStudio").Remove();
            populatedV5.Identity.LoadData(populatedV5Payload);
            bool restoredModel = populatedV5.Models.TryGetOwnedModel(
                "model-graphics",
                out AIModel graphics,
                out _);
            bool restoredProjects = populatedV5.Models.TryGetOwnedProjects(
                out IReadOnlyList<AIModelTrainingProject> projects,
                out _);
            IReadOnlyList<AIModelTrainingContribution> contributions =
                populatedV5.Models.GetTrainingContributions();
            JObject migratedV5 = (JObject)populatedV5.Identity.SaveData();
            context.Assert(
                populatedV5.Identity.LastAIStudioRestorationResult?.Succeeded == true &&
                restoredModel &&
                graphics.Versions.Count == 2 &&
                graphics.LifecycleState == AIModelLifecycleState.Training &&
                restoredProjects &&
                projects.Any(project => project.State == AIModelTrainingProjectState.Prepared) &&
                contributions.Count == 4 &&
                (int)migratedV5["ModelData"]["StateVersion"] == 8 &&
                ((JArray)migratedV5["ModelData"]["AIStudio"]["ProjectBindings"]).Count == 0,
                "AI Studio persistence: v5-to-v6 migration preserves model versions, training state, and contribution history");
        }

        private static void InvalidRestoresAreAtomicAndRetryable(TestRunner.TestContext context)
        {
            Fixture source = CreateFixture();
            source.Assignments.BindProject(1);
            source.Assignments.AssignModel(
                1,
                AIStudioWorkCategory.Graphics,
                "model-graphics",
                AIModelVersion.CreateVersionId("model-graphics", 1));
            JObject validPayload = (JObject)source.Identity.SaveData();

            var invalidCases = new List<KeyValuePair<string, Action<JObject, Fixture>>>
            {
                new KeyValuePair<string, Action<JObject, Fixture>>(
                    "campaign mismatch",
                    (payload, _) => payload["ModelData"]["AIStudio"]["ProjectBindings"][0]["CampaignId"] =
                        Guid.NewGuid().ToString("D")),
                new KeyValuePair<string, Action<JObject, Fixture>>(
                    "company mismatch",
                    (payload, _) => payload["ModelData"]["AIStudio"]["ProjectBindings"][0]["OwnerCompanyId"] = CompanyId + 1),
                new KeyValuePair<string, Action<JObject, Fixture>>(
                    "missing project",
                    (_, fixture) => fixture.Resolver.Remove(1)),
                new KeyValuePair<string, Action<JObject, Fixture>>(
                    "NPC-owned project",
                    (_, fixture) => fixture.Resolver.Set(1, CompanyId + 1, AIStudioProjectStatus.InDevelopment)),
                new KeyValuePair<string, Action<JObject, Fixture>>(
                    "shelved project",
                    (_, fixture) => fixture.Resolver.Set(1, CompanyId, AIStudioProjectStatus.Shelved)),
                new KeyValuePair<string, Action<JObject, Fixture>>(
                    "released project",
                    (_, fixture) => fixture.Resolver.Set(1, CompanyId, AIStudioProjectStatus.Released)),
                new KeyValuePair<string, Action<JObject, Fixture>>(
                    "missing model",
                    (payload, _) => payload["ModelData"]["AIStudio"]["ModelAssignments"][0]["ModelId"] = "missing-model"),
                new KeyValuePair<string, Action<JObject, Fixture>>(
                    "missing pinned version",
                    (payload, _) => payload["ModelData"]["AIStudio"]["ModelAssignments"][0]["VersionId"] = "model-graphics.version-000099"),
                new KeyValuePair<string, Action<JObject, Fixture>>(
                    "unsupported workflow",
                    (payload, _) => payload["ModelData"]["AIStudio"]["ModelAssignments"][0]["WorkCategory"] = "Audio"),
                new KeyValuePair<string, Action<JObject, Fixture>>(
                    "duplicate workflow",
                    (payload, _) =>
                    {
                        JObject data = (JObject)payload["ModelData"]["AIStudio"];
                        JObject duplicate = (JObject)data["ModelAssignments"][0].DeepClone();
                        duplicate["AssignmentId"] = "ai-studio-assignment-00000002";
                        data["AssignmentSequence"] = 2;
                        ((JArray)data["ModelAssignments"]).Add(duplicate);
                    }),
                new KeyValuePair<string, Action<JObject, Fixture>>(
                    "malformed payload",
                    (payload, _) => payload["ModelData"]["AIStudio"]["ModelAssignments"] = "bad")
            };

            foreach (KeyValuePair<string, Action<JObject, Fixture>> invalidCase in invalidCases)
            {
                Fixture target = CreateFixture();
                target.Identity.LoadData(validPayload);
                JObject activePayload = (JObject)target.Identity.SaveData();
                JObject invalid = (JObject)validPayload.DeepClone();
                invalidCase.Value(invalid, target);
                int activeCreatedYear =
                    (int)activePayload["ModelData"]["Models"][0]["CreatedDate"]["Year"];
                invalid["ModelData"]["Models"][0]["CreatedDate"]["Year"] =
                    activeCreatedYear + 1;
                target.Identity.LoadData(invalid);
                AIStudioAssignmentManager.AIStudioAssignmentState activeStudio =
                    target.Assignments.CaptureState();
                context.Assert(
                    target.Identity.CampaignId == CampaignId &&
                    target.Identity.LastAIStudioRestorationResult != null &&
                    !target.Identity.LastAIStudioRestorationResult.Succeeded &&
                    target.Models.TryGetOwnedModel("model-graphics", out AIModel model, out _) &&
                    model.Versions.Count == 2 &&
                    model.CreatedDate.Year == activeCreatedYear &&
                    activeStudio.Assignments.Length == 1 &&
                    JToken.DeepEquals(
                        ((JObject)target.Identity.SaveData())["ModelData"]["AIStudio"],
                        invalid["ModelData"]["AIStudio"]),
                    $"AI Studio persistence: reject {invalidCase.Key} without partial model or AI Studio publication",
                    $"restore={target.Identity.LastAIStudioRestorationResult?.Status}: " +
                        $"{target.Identity.LastAIStudioRestorationResult?.Error ?? "none"}");
            }

            Fixture retry = CreateFixture();
            retry.Resolver.Set(1, CompanyId, AIStudioProjectStatus.Shelved);
            retry.Identity.LoadData(validPayload);
            bool failedClosed =
                retry.Identity.LastAIStudioRestorationResult?.Status ==
                    AIStudioRestorationStatus.ProjectNotEligible &&
                !retry.Assignments.GetAssignment(1, AIStudioWorkCategory.Graphics).Succeeded;
            retry.Resolver.Set(1, CompanyId, AIStudioProjectStatus.InDevelopment);
            retry.Identity.LoadData(validPayload);
            context.Assert(
                failedClosed &&
                retry.Identity.LastAIStudioRestorationResult?.Succeeded == true &&
                retry.Assignments.GetAssignment(
                    1,
                    AIStudioWorkCategory.Graphics).Value.VersionId ==
                AIModelVersion.CreateVersionId("model-graphics", 1),
                "AI Studio persistence: failed restoration is all-or-nothing and succeeds on deterministic retry");
        }

        private static JObject CreateLegacyModelData(int version)
        {
            var data = new JObject
            {
                ["StateVersion"] = version,
                ["ModelSequence"] = 0,
                ["ProjectSequence"] = 0,
                ["Models"] = new JArray(),
                ["Projects"] = new JArray(),
                ["Assignments"] = new JArray()
            };
            if (version >= 2)
                data["TrainingContributions"] = new JArray();
            if (version >= 4)
            {
                data["BaseComputeCapacity"] = 1m;
                data["LastProcessedTrainingWeek"] = JValue.CreateNull();
                data["TrainingContributionConsumption"] = new JArray();
            }
            return data;
        }

        private static Fixture CreateFixture()
        {
            var current = PlayerCompanyContextResult.AvailableFor(CampaignId, CompanyId);
            var catalog = AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault());
            var models = new AIModelManager(
                () => current,
                catalog,
                new AIModelPrerequisiteChecker(new CompletedResearch()),
                new AIResearchDepartmentManager(),
                () => new AIModelGameDate(1, 1, 1));
            var identity = new CampaignIdentityManager(
                () => PlayerCompanyIdentityValidationResult.AvailableFor(CompanyId),
                () => CampaignId);
            identity.AttachModelManager(models);
            identity.OnNewGame();

            AIModel graphics = CreateReleasedModel("model-graphics", "ai-model.graphics", out AIModelTrainingProject graphicsV1);
            AIModelVersion graphicsV2 = CreateReleasedVersion(graphics, 2);
            graphics = graphics.WithReleasedVersion(graphicsV2);
            AIModelTrainingProject activeImprovement = AIModelTrainingProject.CreateImprovement(
                "improvement-model-graphics",
                graphics,
                2);
            activeImprovement = activeImprovement.TryTransitionTo(
                AIModelTrainingProjectState.Prepared).Project;
            graphics = graphics.WithLifecycleState(AIModelLifecycleState.Training);

            AIModel audio = CreateReleasedModel("model-audio", "ai-model.audio", out AIModelTrainingProject audioProject);
            AIModel programming = CreateReleasedModel(
                "model-programming",
                "ai-model.programming",
                out AIModelTrainingProject programmingProject);
            AIModelTrainingContribution[] contributions =
            {
                CreateFixtureContribution(graphics, graphicsV1, 101, catalog),
                CreateFixtureContribution(graphics, GetVersionProject(graphicsV2), 102, catalog),
                CreateFixtureContribution(audio, audioProject, 103, catalog),
                CreateFixtureContribution(programming, programmingProject, 104, catalog)
            };
            var consumption = contributions.ToDictionary(
                contribution => contribution.ContributionId,
                _ => 1m);
            models.PublishState(new AIModelManager.AIModelManagerState(
                new[] { graphics, audio, programming },
                new[]
                {
                    graphicsV1,
                    graphicsV2.Evaluation == null ? null : GetVersionProject(graphicsV2),
                    activeImprovement,
                    audioProject,
                    programmingProject
                }.Where(project => project != null),
                new Dictionary<int, string>(),
                0,
                0,
                contributions,
                1m,
                null,
                consumption));

            var resolver = new MutableProjectResolver();
            resolver.Set(1, CompanyId, AIStudioProjectStatus.InDevelopment);
            resolver.Set(2, CompanyId, AIStudioProjectStatus.InDevelopment);
            var contextProvider = new FixedContextProvider(current);
            var assignments = new AIStudioAssignmentManager(
                new AIStudioEligibilityValidator(
                    contextProvider,
                    resolver,
                    models,
                    AIStudioWorkflowSupportCatalog.CreateInitial(catalog)));

            identity.AttachAIStudioAssignmentManager(assignments);
            return new Fixture(identity, models, assignments, resolver);
        }

        private static AIModel CreateReleasedModel(
            string modelId,
            string specializationId,
            out AIModelTrainingProject releasedProject)
        {
            var model = new AIModel(
                modelId,
                CampaignId.ToString("D"),
                CompanyId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                specializationId,
                new AIModelGameDate(1, 1, 1));
            releasedProject = CreateReleasedProject(model, modelId, null);
            return model.WithReleasedVersion(new AIModelVersion(
                modelId,
                1,
                releasedProject,
                releasedProject.Evaluation,
                new AIModelGameDate(1, 2, 1)));
        }

        private static AIModelVersion CreateReleasedVersion(AIModel model, int versionNumber)
        {
            AIModelTrainingProject project =
                AIModelTrainingProject.CreateImprovement(
                    "release-model-graphics-v2",
                    model,
                    model.CurrentVersionNumber);
            project = project.TryTransitionTo(AIModelTrainingProjectState.Prepared).Project;
            project = project.TryTransitionTo(AIModelTrainingProjectState.Training).Project;
            project = project.WithTrainingProgress(1m, 1, 1m, 1);
            var evaluation = CreateEvaluation(
                model,
                project,
                "evaluation-model-graphics-v2",
                model.CurrentVersionNumber);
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

        private static AIModelTrainingProject GetVersionProject(AIModelVersion version)
        {
            return AIModelTrainingProject.Restore(
                version.ProjectId,
                version.ModelId,
                version.CampaignId,
                version.OwnerCompanyId,
                version.PreviousVersionNumber.HasValue
                    ? AIModelTrainingProjectKind.Improvement
                    : AIModelTrainingProjectKind.InitialDevelopment,
                version.PreviousVersionNumber,
                AIModelTrainingProjectState.Released,
                version.Evaluation,
                1m,
                1);
        }

        private static AIModelTrainingProject CreateReleasedProject(
            AIModel model,
            string suffix,
            int? sourceVersion)
        {
            AIModelTrainingProject project = sourceVersion.HasValue
                ? AIModelTrainingProject.CreateImprovement(
                    "release-" + suffix,
                    model,
                    sourceVersion.Value)
                : AIModelTrainingProject.CreateInitialDevelopment(
                    "release-" + suffix,
                    model);
            project = project.TryTransitionTo(AIModelTrainingProjectState.Prepared).Project;
            project = project.TryTransitionTo(AIModelTrainingProjectState.Training).Project;
            project = project.WithTrainingProgress(1m, 1, 1m, 1);
            ModelEvaluationResult evaluation = CreateEvaluation(
                model,
                project,
                "evaluation-" + suffix,
                sourceVersion);
            project = project.TryTransitionTo(
                AIModelTrainingProjectState.EvaluatedPassed,
                evaluation).Project;
            return project.TryTransitionTo(AIModelTrainingProjectState.Released).Project;
        }

        private static ModelEvaluationResult CreateEvaluation(
            AIModel model,
            AIModelTrainingProject project,
            string evaluationId,
            int? sourceVersion)
        {
            return new ModelEvaluationResult(
                evaluationId,
                model.CampaignId,
                model.OwnerCompanyId,
                model.ModelId,
                model.TypeId,
                project.ProjectId,
                sourceVersion,
                "ai-model.evaluation.v1",
                new AIModelGameDate(1, 2, 1),
                new[]
                {
                    new AIModelEvaluationCriterionResult("quality.score", 100m, 1m, 50m)
                },
                100m,
                true,
                "ai-studio-persistence-test.v1");
        }

        private static AIModelTrainingContribution CreateFixtureContribution(
            AIModel model,
            AIModelTrainingProject project,
            int departmentId,
            AIModelCatalog catalog)
        {
            if (!catalog.TryGetDefinition(model.TypeId, out AIModelDefinition definition))
                throw new InvalidOperationException(
                    $"Test specialization '{model.TypeId}' is not registered.");
            var date = new AIModelGameDate(1, 2, 1);
            PlayerCompanyContextResult context = PlayerCompanyContextResult.AvailableFor(
                Guid.Parse(model.CampaignId),
                CompanyId);
            return AIModelTrainingContribution.Restore(
                Guid.NewGuid(),
                model.CampaignId,
                model.OwnerCompanyId,
                departmentId,
                departmentId,
                project.ProjectId,
                project.SourceVersionNumber,
                model.ModelId,
                model.TypeId,
                date,
                definition.RelevantEmployeeSkillWeights.Select(skill =>
                    new KeyValuePair<string, decimal>(skill.Key, 1m)),
                1m,
                AIModelTrainingContributionProcessor.CreateSourceEventId(
                    context,
                    date,
                    departmentId,
                    departmentId),
                AIModelTrainingContributionProcessor.CurrentProcessorVersion);
        }

        private sealed class Fixture
        {
            public CampaignIdentityManager Identity { get; }
            public AIModelManager Models { get; }
            public AIStudioAssignmentManager Assignments { get; }
            public MutableProjectResolver Resolver { get; }

            public Fixture(
                CampaignIdentityManager identity,
                AIModelManager models,
                AIStudioAssignmentManager assignments,
                MutableProjectResolver resolver)
            {
                Identity = identity;
                Models = models;
                Assignments = assignments;
                Resolver = resolver;
            }
        }

        private sealed class FixedContextProvider : IPlayerCompanyContextProvider
        {
            private readonly PlayerCompanyContextResult _context;

            public FixedContextProvider(PlayerCompanyContextResult context)
            {
                _context = context;
            }

            public PlayerCompanyContextResult Resolve()
            {
                return _context;
            }
        }

        private sealed class MutableProjectResolver : IAIStudioProjectResolver
        {
            private readonly Dictionary<int, AIStudioProjectResolution> _projects =
                new Dictionary<int, AIStudioProjectResolution>();

            public void Set(
                int gameId,
                int ownerCompanyId,
                AIStudioProjectStatus status)
            {
                _projects[gameId] =
                    new AIStudioProjectResolution(gameId, ownerCompanyId, status);
            }

            public void Remove(int gameId)
            {
                _projects.Remove(gameId);
            }

            public AIStudioProjectResolution Resolve(int vanillaGameId)
            {
                return _projects.TryGetValue(vanillaGameId, out AIStudioProjectResolution value)
                    ? value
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
