using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIModels;
using MGT2_OverhaulMod.Systems.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch.Models;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIModelDomainTests
    {
        public static void Run(TestRunner.TestContext context)
        {
            TypeDefinitionsAndCatalog(context);
            SpecializationRegistration(context);
            CatalogValidation(context);
            ResearchPrerequisites(context);
            TrainingProjectLifecycle(context);
            ModelProjectVersionRelationships(context);
        }

        private static void TypeDefinitionsAndCatalog(TestRunner.TestContext context)
        {
            AIResearchCatalog research = AIResearchCatalog.CreateDefault();
            AIModelCatalog catalog = AIModelCatalog.CreateDefault(research);
            string[] expectedIds =
            {
                "ai-model.graphics",
                "ai-model.programming",
                "ai-model.audio",
                "ai-model.animation",
                "ai-model.game-intelligence"
            };

            context.Assert(AIModelType.All.Select(type => type.Id)
                    .SequenceEqual(expectedIds, StringComparer.Ordinal),
                "AIModels: all five stable specialization IDs are registered");
            context.Assert(AIModelType.All.All(type =>
                    !string.Equals(type.Id, type.DisplayNameKey, StringComparison.Ordinal) &&
                    type.DisplayNameKey.StartsWith("ai_model.type.", StringComparison.Ordinal)),
                "AIModels: localization keys are separate from persisted type IDs");
            context.Assert(catalog.Definitions.Count == 5 &&
                    catalog.Definitions.All(definition =>
                        definition.RequiredResearchNodeIds.SequenceEqual(
                            new[] { "ai.foundation.computation" })),
                "AIModels: default catalog uses the verified computational-foundations node");
            context.Assert(!AIModelType.TryGet("ai-model.unknown", out _) &&
                    !catalog.TryGetDefinition("ai-model.unknown", out _),
                "AIModels: unknown specialization identifiers are rejected");
            context.Assert(catalog.Definitions.All(definition =>
                    definition.TrainingRequirements.RequiredWork > 0m &&
                    definition.TrainingRequirements.MinimumWeeks > 0 &&
                    definition.ComputeRequirements.UnitsPerWeek > 0m &&
                    definition.EvaluationCriteriaIds.Count > 0 &&
                    definition.FutureApplicationIds.Count > 0),
                "AIModels: initial specializations expose valid configurable requirements and metadata");
            context.Assert(catalog.TryGetDefinition("ai-model.animation", out AIModelDefinition animation) &&
                    animation.RelevantEmployeeSkillWeights.ContainsKey(AIModelSkillIds.GameDesign),
                "AIModels: animation currently uses the documented game-design proxy skill");
        }

        private static void SpecializationRegistration(TestRunner.TestContext context)
        {
            AIResearchCatalog research = AIResearchCatalog.CreateDefault();
            var catalog = new AIModelCatalog(research);
            foreach (AIModelDefinition definition in AIModelCatalog.CreateInitialDefinitions(
                new[] { "ai.foundation.computation" }))
            {
                context.Assert(catalog.TryRegister(definition, out _),
                    $"AIModels: register initial specialization '{definition.Id}'");
            }

            var additional = CreateSpecialization(
                "ai-model.test-specialty",
                "ai_model.type.test_specialty",
                new[] { "s_grafik" });
            bool additionalRegistered = catalog.TryRegister(additional, out _);
            bool additionalFound = catalog.TryGetSpecialization(
                additional.Id,
                out IAIModelSpecialization registered);
            context.Assert(additionalRegistered && additionalFound &&
                    registered != null && registered.Id == additional.Id,
                "AIModels: add a new specialization without changing the catalog implementation");
            context.Assert(new AIModel(
                    "model-extension",
                    "campaign-001",
                    "company-player",
                    registered.Id).TypeId == registered.Id,
                "AIModels: model contract accepts an extension registered by the specialization catalog");

            context.Assert(!catalog.TryRegister(additional, out string duplicateError) &&
                    !string.IsNullOrWhiteSpace(duplicateError),
                "AIModels: reject duplicate specialization IDs with an error");

            ExpectArgumentFailure(context, "AIModels: reject malformed specialization IDs", () =>
                AIModelType.Create("Bad ID", "ai_model.type.bad"));

            var invalidWeight = CreateSpecialization(
                "ai-model.invalid-weight",
                "ai_model.type.invalid_weight",
                new[] { "s_grafik" },
                weight: 1.1m);
            context.Assert(!catalog.TryRegister(invalidWeight, out _),
                "AIModels: reject invalid employee skill weights");

            var unsupportedSkill = CreateSpecialization(
                "ai-model.unsupported-skill",
                "ai_model.type.unsupported_skill",
                new[] { "s_animation" });
            context.Assert(!catalog.TryRegister(unsupportedSkill, out _),
                "AIModels: reject unverified employee skill fields");

            var missingMetadata = new AIModelDefinition(
                AIModelType.Create("ai-model.missing-metadata", "ai_model.type.missing_metadata"),
                new[] { "ai.foundation.computation" });
            context.Assert(!catalog.TryRegister(missingMetadata, out _),
                "AIModels: reject specialization definitions with missing required metadata");

            string[] prerequisites = { "ai.foundation.computation" };
            decimal[] weights = { 1m };
            var mutableDefinition = CreateSpecialization(
                "ai-model.immutable-test",
                "ai_model.type.immutable_test",
                new[] { "s_grafik" },
                prerequisites,
                weights);
            context.Assert(catalog.TryRegister(mutableDefinition, out _),
                "AIModels: register specialization before checking snapshot immutability");
            prerequisites[0] = "ai.research.unknown";
            weights[0] = 0m;
            context.Assert(catalog.TryGetDefinition("ai-model.immutable-test", out AIModelDefinition snapshot) &&
                    snapshot.RequiredResearchNodeIds.SequenceEqual(
                        new[] { "ai.foundation.computation" }) &&
                    snapshot.RelevantEmployeeSkillWeights[AIModelSkillIds.Graphics] == 1m,
                "AIModels: registered specialization data is immutable and detached from caller collections");
        }

        private static void CatalogValidation(TestRunner.TestContext context)
        {
            AIResearchCatalog research = AIResearchCatalog.CreateDefault();
            AIModelType graphics = GetType("ai-model.graphics");
            AIModelType programming = GetType("ai-model.programming");

            ExpectInvalidCatalog(context, research, "AIModels: reject duplicate model type IDs",
                Definition(graphics, Array.Empty<string>()),
                Definition(graphics, Array.Empty<string>()));
            ExpectInvalidCatalog(context, research, "AIModels: reject unknown research prerequisite",
                Definition(graphics, new[] { "ai.research.unknown" }));
            ExpectInvalidCatalog(context, research, "AIModels: reject duplicate research prerequisites",
                Definition(graphics, new[]
                {
                    "ai.foundation.computation",
                    "ai.foundation.computation"
                }));
            ExpectInvalidCatalog(context, research, "AIModels: reject malformed research prerequisite IDs",
                Definition(graphics, new[] { "Invalid Research ID" }));
            ExpectInvalidCatalog(context, research, "AIModels: reject malformed evaluation metric IDs",
                Definition(graphics, Array.Empty<string>(), new[] { "Visual Quality" }));
            ExpectInvalidCatalog(context, research, "AIModels: reject duplicate evaluation metric IDs",
                Definition(programming, Array.Empty<string>(), new[] { "quality.score", "quality.score" }));
            ExpectArgumentFailure(context, "AIModels: reject nonpositive training work", () =>
                new TrainingResourceRequirements(0m, 1));
            ExpectArgumentFailure(context, "AIModels: reject nonpositive minimum training duration", () =>
                new TrainingResourceRequirements(1m, 0));
            ExpectArgumentFailure(context, "AIModels: reject nonpositive compute requirement", () =>
                new ComputeRequirements(0m));

            var nullDefinition = new AIModelDefinition[] { null };
            ExpectInvalidCatalog(context, research, "AIModels: reject null catalog definitions", nullDefinition);
            ExpectInvalidCatalog(context, research, "AIModels: reject empty catalog",
                Array.Empty<AIModelDefinition>());
            context.Assert(!AIModelCatalog.IsValidIdentifier("Upper.Case") &&
                    !AIModelCatalog.IsValidIdentifier("contains whitespace") &&
                    AIModelCatalog.IsValidIdentifier("ai.model_type-v2"),
                "AIModels: stable identifiers enforce normalized machine-readable syntax");
        }

        private static void ResearchPrerequisites(TestRunner.TestContext context)
        {
            AIModelDefinition definition = AIModelCatalog.CreateDefault(
                AIResearchCatalog.CreateDefault()).Definitions[0];
            var service = new FakeResearchService();
            var adapter = new AIResearchPrerequisiteAdapter(service);
            var checker = new AIModelPrerequisiteChecker(adapter);

            service.SetStatus("ai.foundation.computation", ResearchNodeStatus.Completed);
            AIModelPrerequisiteCheckResult completed = checker.Check(definition);
            context.Assert(completed.IsEligible && completed.ProviderAvailable &&
                    completed.UnmetResearchNodeIds.Count == 0,
                "AIModels: completed research prerequisites permit eligibility");

            service.SetStatus("ai.foundation.computation", ResearchNodeStatus.Locked);
            AIModelPrerequisiteCheckResult incomplete = checker.Check(definition);
            context.Assert(!incomplete.IsEligible &&
                    incomplete.UnmetResearchNodeIds.SequenceEqual(
                        new[] { "ai.foundation.computation" }),
                "AIModels: incomplete research prerequisite blocks eligibility");

            context.Assert(adapter.GetNodeStatus("ai.research.unknown") ==
                    AIResearchPrerequisiteStatus.UnknownNode,
                "AIModels: unknown research node fails closed");

            var missingProviderChecker = new AIModelPrerequisiteChecker(null);
            AIModelPrerequisiteCheckResult missingProvider =
                missingProviderChecker.Check(definition);
            context.Assert(!missingProvider.IsEligible &&
                    !missingProvider.ProviderAvailable &&
                    missingProvider.UnmetResearchNodeIds.Count == 1,
                "AIModels: missing research provider fails closed");

            var throwingAdapter = new AIResearchPrerequisiteAdapter(
                new FakeResearchService { ThrowOnQuery = true });
            context.Assert(throwingAdapter.GetNodeStatus("ai.foundation.computation") ==
                    AIResearchPrerequisiteStatus.Unavailable,
                "AIModels: unavailable research service fails closed");

            context.Assert(new AIResearchPrerequisiteAdapter(null).GetNodeStatus(
                    "ai.foundation.computation") == AIResearchPrerequisiteStatus.Unavailable,
                "AIModels: absent research service reports unavailable");
        }

        private static void TrainingProjectLifecycle(TestRunner.TestContext context)
        {
            var model = NewModel("model-lifecycle");
            AIModelTrainingProject created =
                AIModelTrainingProject.CreateInitialDevelopment("project-lifecycle", model);
            AIModelProjectTransitionResult prepared = created.TryTransitionTo(
                AIModelTrainingProjectState.Prepared);
            AIModelProjectTransitionResult training = prepared.Project.TryTransitionTo(
                AIModelTrainingProjectState.Training);
            AIModelProjectTransitionResult completed = training.Project.TryTransitionTo(
                AIModelTrainingProjectState.TrainingCompleted);
            ModelEvaluationResult passedEvaluation = Evaluation(
                "eval-lifecycle-pass", model.ModelId, created.ProjectId, passed: true);
            AIModelProjectTransitionResult evaluated = completed.Project.TryTransitionTo(
                AIModelTrainingProjectState.EvaluatedPassed,
                passedEvaluation);
            AIModelProjectTransitionResult released = evaluated.Project.TryTransitionTo(
                AIModelTrainingProjectState.Released);

            context.Assert(prepared.Succeeded && training.Succeeded && completed.Succeeded &&
                    evaluated.Succeeded && released.Succeeded &&
                    released.Project.State == AIModelTrainingProjectState.Released,
                "AIModels: valid project lifecycle transitions are accepted");
            context.Assert(created.State == AIModelTrainingProjectState.Created &&
                    completed.Project.State == AIModelTrainingProjectState.TrainingCompleted,
                "AIModels: project state transitions return new immutable project values");

            AIModelProjectTransitionResult invalid = created.TryTransitionTo(
                AIModelTrainingProjectState.Training);
            context.Assert(!invalid.Succeeded &&
                    invalid.Status == AIModelProjectTransitionStatus.InvalidTransition &&
                    ReferenceEquals(invalid.Project, created) &&
                    created.State == AIModelTrainingProjectState.Created,
                "AIModels: invalid transitions fail explicitly without partial mutation");

            AIModelProjectTransitionResult failedEvaluation = completed.Project.TryTransitionTo(
                AIModelTrainingProjectState.EvaluationFailed,
                Evaluation("eval-lifecycle-fail", model.ModelId, created.ProjectId, passed: false));
            AIModelProjectTransitionResult failedRelease = failedEvaluation.Project.TryTransitionTo(
                AIModelTrainingProjectState.Released);
            context.Assert(failedEvaluation.Succeeded &&
                    failedEvaluation.Project.State == AIModelTrainingProjectState.EvaluationFailed &&
                    !failedRelease.Succeeded,
                "AIModels: failed evaluation cannot release a model version");

            AIModelProjectTransitionResult missingEvaluation = completed.Project.TryTransitionTo(
                AIModelTrainingProjectState.EvaluatedPassed);
            context.Assert(!missingEvaluation.Succeeded &&
                    missingEvaluation.Status == AIModelProjectTransitionStatus.InvalidEvaluation &&
                    ReferenceEquals(missingEvaluation.Project, completed.Project),
                "AIModels: evaluation is a separate required transition");

            AIModelProjectTransitionResult cancelled = created.TryTransitionTo(
                AIModelTrainingProjectState.Cancelled);
            AIModelProjectTransitionResult cancelledPrepared = prepared.Project.TryTransitionTo(
                AIModelTrainingProjectState.Cancelled);
            AIModelProjectTransitionResult cancelledTraining = training.Project.TryTransitionTo(
                AIModelTrainingProjectState.Cancelled);
            context.Assert(cancelled.Succeeded &&
                    cancelledPrepared.Succeeded &&
                    cancelledTraining.Succeeded &&
                    !cancelled.Project.TryTransitionTo(AIModelTrainingProjectState.Prepared).Succeeded &&
                    !released.Project.TryTransitionTo(AIModelTrainingProjectState.Training).Succeeded,
                "AIModels: cancellation and release are terminal for active-training transitions");
        }

        private static void ModelProjectVersionRelationships(TestRunner.TestContext context)
        {
            AIModel model = NewModel("model-001");
            AIModelTrainingProject initial =
                AIModelTrainingProject.CreateInitialDevelopment("project-initial", model);
            var initialEvaluation = Evaluation("eval-initial", model.ModelId, initial.ProjectId);
            AIModelTrainingProject completedInitial = CompleteAndEvaluate(initial, initialEvaluation);
            ExpectArgumentFailure(context, "AIModels: reject version creation before project release", () =>
                new AIModelVersion(
                    model.ModelId,
                    1,
                    completedInitial,
                    initialEvaluation,
                    new AIModelGameDate(1, 1, 1)));
            AIModelTrainingProject releasedInitial = Release(completedInitial);
            var versionOne = new AIModelVersion(
                model.ModelId, 1, releasedInitial, initialEvaluation, new AIModelGameDate(1, 1, 1));
            AIModel releasedModel = model.WithReleasedVersion(versionOne);
            AIModelTrainingProject improvement = AIModelTrainingProject.CreateImprovement(
                "project-improvement",
                releasedModel,
                1);
            var improvementEvaluation = Evaluation(
                "eval-improvement",
                model.ModelId,
                improvement.ProjectId);
            AIModelTrainingProject completedImprovement =
                CompleteAndEvaluate(improvement, improvementEvaluation);
            AIModelTrainingProject releasedImprovement = Release(completedImprovement);
            var versionTwo = new AIModelVersion(
                model.ModelId, 2, releasedImprovement, improvementEvaluation, new AIModelGameDate(1, 1, 2));
            AIModel improvedModel = releasedModel.WithReleasedVersion(versionTwo);

            context.Assert(initial.Kind == AIModelTrainingProjectKind.InitialDevelopment &&
                    initial.SourceVersionNumber == null &&
                    improvement.Kind == AIModelTrainingProjectKind.Improvement &&
                    improvement.SourceVersionNumber == 1,
                "AIModels: initial and improvement projects have distinct source-version rules");
            context.Assert(improvedModel.CampaignId == "campaign-001" &&
                    improvedModel.OwnerCompanyId == "company-player" &&
                    improvedModel.CurrentVersionNumber == 2 &&
                    improvedModel.Versions.Count == 2 &&
                    improvedModel.Versions[0].VersionNumber == 1 &&
                    improvedModel.Versions[1].VersionNumber == 2,
                "AIModels: model ownership and immutable version history remain linked");

            ExpectArgumentFailure(context, "AIModels: reject malformed model identity", () =>
                new AIModel("bad model", "campaign-001", "company-player", "ai-model.graphics"));
            context.Assert(new AIModel(
                    "model-extension",
                    "campaign-001",
                    "company-player",
                    "ai-model.extension").TypeId == "ai-model.extension",
                "AIModels: model contracts accept stable specialization IDs beyond the built-in set");
            ExpectArgumentFailure(context, "AIModels: reject malformed specialization ID on model", () =>
                new AIModel("model-002", "campaign-001", "company-player", "Invalid Type"));
            ExpectArgumentFailure(context, "AIModels: reject malformed project ID", () =>
                AIModelTrainingProject.CreateInitialDevelopment("bad project", model));
            ExpectArgumentFailure(context, "AIModels: reject improvement with an unknown source version", () =>
                AIModelTrainingProject.CreateImprovement("project-bad-source", releasedModel, 2));
            ExpectArgumentFailure(context, "AIModels: reject improvement from a stale source version", () =>
                AIModelTrainingProject.CreateImprovement("project-stale-source", improvedModel, 1));
            ExpectArgumentFailure(context, "AIModels: reject initial development for a released model", () =>
                AIModelTrainingProject.CreateInitialDevelopment("project-second-initial", releasedModel));
            ExpectArgumentFailure(context, "AIModels: reject mismatched evaluation project", () =>
                new AIModelVersion(
                    model.ModelId,
                    1,
                    releasedInitial,
                    Evaluation("eval-wrong-project", model.ModelId, "another-project")));
            ExpectArgumentFailure(context, "AIModels: reject nonsequential release version", () =>
                releasedModel.WithReleasedVersion(versionOne));
            ExpectArgumentFailure(context, "AIModels: reject malformed metric identifiers", () =>
                new ModelEvaluationResult(
                    "eval-invalid-metric",
                    model.ModelId,
                    initial.ProjectId,
                    "evaluator.v1",
                    new[] { new KeyValuePair<string, decimal>("Quality Metric", 0.5m) }));
            ExpectArgumentFailure(context, "AIModels: reject duplicate metric identifiers", () =>
                new ModelEvaluationResult(
                    "eval-duplicate-metric",
                    model.ModelId,
                    initial.ProjectId,
                    "evaluator.v1",
                    new[]
                    {
                        new KeyValuePair<string, decimal>("quality.score", 0.5m),
                        new KeyValuePair<string, decimal>("quality.score", 0.6m)
                    }));
            context.Assert(versionTwo.SourceTrainingProjectId == improvement.ProjectId &&
                    versionTwo.EvaluationResultId == improvementEvaluation.ResultId &&
                    versionTwo.EvaluatorSchemaVersion == improvementEvaluation.EvaluatorSchemaVersion &&
                    versionTwo.PreviousVersionNumber == 1 &&
                    versionTwo.ReleaseDate == new AIModelGameDate(1, 1, 2),
                "AIModels: released version captures project, evaluation, date and predecessor metadata");
            context.Assert(improvementEvaluation.EvaluationDate == new AIModelGameDate(1, 1, 1) &&
                    improvementEvaluation.OverallResult == 0.75m &&
                    improvementEvaluation.Passed &&
                    improvementEvaluation.Provenance == "test.fixture.v1",
                "AIModels: evaluation records date, overall result, pass status and provenance");
            IDictionary<string, decimal> evaluationMetrics =
                (IDictionary<string, decimal>)improvementEvaluation.Metrics;
            bool immutableEvaluationMetrics = false;
            try
            {
                evaluationMetrics["quality.score"] = 0m;
            }
            catch (NotSupportedException)
            {
                immutableEvaluationMetrics = true;
            }
            context.Assert(immutableEvaluationMetrics &&
                    improvementEvaluation.Metrics["quality.score"] == 0.75m,
                "AIModels: evaluation metrics are immutable to callers");
            ExpectArgumentFailure(context, "AIModels: reject release from a failed evaluation", () =>
                new AIModelVersion(
                    model.ModelId,
                    2,
                    Release(CompleteAndEvaluate(
                        improvement,
                        Evaluation("eval-failed-release", model.ModelId, improvement.ProjectId, passed: false))),
                    Evaluation("eval-failed-release", model.ModelId, improvement.ProjectId, passed: false),
                    new AIModelGameDate(1, 1, 3)));
        }

        private static AIModelTrainingProject CompleteAndEvaluate(
            AIModelTrainingProject project,
            ModelEvaluationResult evaluation)
        {
            project = project.TryTransitionTo(AIModelTrainingProjectState.Prepared).Project;
            project = project.TryTransitionTo(AIModelTrainingProjectState.Training).Project;
            project = project.TryTransitionTo(AIModelTrainingProjectState.TrainingCompleted).Project;
            return project.TryTransitionTo(
                evaluation.Passed
                    ? AIModelTrainingProjectState.EvaluatedPassed
                    : AIModelTrainingProjectState.EvaluationFailed,
                evaluation).Project;
        }

        private static AIModelTrainingProject Release(AIModelTrainingProject project)
        {
            return project.TryTransitionTo(AIModelTrainingProjectState.Released).Project;
        }

        private static AIModel NewModel(string id)
        {
            return new AIModel(
                id,
                "campaign-001",
                "company-player",
                "ai-model.graphics");
        }

        private static AIModelDefinition CreateSpecialization(
            string id,
            string displayNameKey,
            IEnumerable<string> skillIds,
            string[] prerequisites = null,
            decimal[] weights = null,
            decimal weight = 1m)
        {
            string[] selectedSkills = skillIds.ToArray();
            string[] selectedPrerequisites = prerequisites ??
                new[] { "ai.foundation.computation" };
            decimal[] selectedWeights = weights ??
                Enumerable.Repeat(weight, selectedSkills.Length).ToArray();

            return new AIModelDefinition(
                AIModelType.Create(id, displayNameKey),
                selectedPrerequisites,
                selectedSkills.Select((skill, index) =>
                    new KeyValuePair<string, decimal>(skill, selectedWeights[index])),
                new TrainingResourceRequirements(10m, 2),
                new ComputeRequirements(2m),
                displayNameKey + ".description",
                "ai-model.evaluation.v1",
                new[] { "quality.score" },
                new[] { "ai-application.test" });
        }

        private static AIModelDefinition Definition(
            AIModelType type,
            IEnumerable<string> prerequisites,
            IEnumerable<string> metrics = null)
        {
            return new AIModelDefinition(type, prerequisites, metrics);
        }

        private static AIModelType GetType(string id)
        {
            if (!AIModelType.TryGet(id, out AIModelType modelType))
                throw new InvalidOperationException($"Missing model type '{id}'.");
            return modelType;
        }

        private static ModelEvaluationResult Evaluation(
            string resultId,
            string modelId,
            string projectId,
            bool passed = true)
        {
            return new ModelEvaluationResult(
                resultId,
                modelId,
                projectId,
                "evaluator.v1",
                new AIModelGameDate(1, 1, 1),
                new[]
                {
                    new KeyValuePair<string, decimal>("quality.score", 0.75m)
                },
                0.75m,
                passed,
                "test.fixture.v1");
        }

        private static void ExpectInvalidCatalog(
            TestRunner.TestContext context,
            AIResearchCatalog research,
            string name,
            params AIModelDefinition[] definitions)
        {
            bool rejected = false;
            try
            {
                new AIModelCatalog(definitions, research);
            }
            catch (ArgumentException)
            {
                rejected = true;
            }
            context.Assert(rejected, name);
        }

        private static void ExpectArgumentFailure(
            TestRunner.TestContext context,
            string name,
            Action action)
        {
            bool rejected = false;
            try
            {
                action();
            }
            catch (ArgumentException)
            {
                rejected = true;
            }
            context.Assert(rejected, name);
        }

        private sealed class FakeResearchService : IAIResearchService
        {
            private readonly AIResearchCatalog _catalog = AIResearchCatalog.CreateDefault();
            private readonly Dictionary<string, ResearchNodeStatus> _statuses =
                new Dictionary<string, ResearchNodeStatus>(StringComparer.Ordinal);

            public bool ThrowOnQuery { get; set; }
            public IReadOnlyList<ResearchNodeDefinition> Definitions => _catalog.Definitions;

            public void SetStatus(string nodeId, ResearchNodeStatus status)
            {
                _statuses[nodeId] = status;
            }

            public IReadOnlyList<ResearchNodeState> GetNodeStates()
            {
                return _catalog.Definitions
                    .Select(definition => GetNodeState(definition.Id))
                    .ToArray();
            }

            public ResearchNodeState GetNodeState(string nodeId)
            {
                if (ThrowOnQuery)
                    throw new InvalidOperationException("Simulated unavailable research service.");
                if (!_catalog.TryGetDefinition(nodeId, out ResearchNodeDefinition definition))
                    return null;

                _statuses.TryGetValue(nodeId, out ResearchNodeStatus status);
                return new ResearchNodeState(definition, status, 0m, definition.WorkCost, 0, 1, null);
            }

            public AIResearchOperationResult ApplyResearchWork(
                string nodeId,
                decimal workAmount,
                int departmentId)
            {
                return AIResearchOperationResult.Success();
            }

            public IReadOnlyCollection<string> GetCompletedUnlockEffectIds()
            {
                return Array.Empty<string>();
            }
        }
    }
}
