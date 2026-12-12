using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIModels;
using MGT2_OverhaulMod.Systems.AIResearch;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIModelTechnologyRequirementTests
    {
        private const string Graphics = "ai-model.graphics";
        private const string ResearchNode = "ai.foundation.computation";
        private const string BinaryTechnology = "ai-technology.binary-test";
        private const string ProgressiveTechnology = "ai-technology.progressive-test";
        private const string RootTechnology = "ai-technology.root-test";
        private const string MiddleTechnology = "ai-technology.middle-test";
        private const string LeafTechnology = "ai-technology.leaf-test";

        public static void Run(TestRunner.TestContext context)
        {
            ResearchRequirements(context);
            TechnologyRequirements(context);
            NestedDependencies(context);
            DeterminismAndImmutability(context);
            InvalidContextsAndRequirementKinds(context);
        }

        private static void ResearchRequirements(TestRunner.TestContext context)
        {
            AIModelTechnologyRequirementEvaluator evaluator = CreateEvaluator(
                Definition("ai-technology.research-test", research: new[] { ResearchNode }));
            AIModelTechnologyRequirement requirement = ResearchRequirement(ResearchNode);

            AIModelTechnologyRequirementResult completed = evaluator.EvaluateRequirement(
                requirement,
                CreateContext(
                    research: States(ResearchNode, AIResearchPrerequisiteStatus.Completed)));
            AIModelTechnologyRequirementResult incomplete = evaluator.EvaluateRequirement(
                requirement,
                CreateContext(
                    research: States(ResearchNode, AIResearchPrerequisiteStatus.NotCompleted)));
            AIModelTechnologyRequirementResult missing = evaluator.EvaluateRequirement(
                requirement,
                CreateContext(research: null));
            AIModelTechnologyRequirementResult missingNode = evaluator.EvaluateRequirement(
                requirement,
                CreateContext(research: Array.Empty<KeyValuePair<string, AIResearchPrerequisiteStatus>>()));
            AIModelTechnologyRequirementResult unavailable = evaluator.EvaluateRequirement(
                requirement,
                CreateContext(
                    research: States(ResearchNode, AIResearchPrerequisiteStatus.Unavailable)));

            context.Assert(completed.Satisfied &&
                    completed.Status == AIModelTechnologyRequirementStatus.Satisfied,
                "AIModelTechnologyRequirements: completed research prerequisite passes");
            context.Assert(!incomplete.Satisfied &&
                    incomplete.Status == AIModelTechnologyRequirementStatus.NotSatisfied,
                "AIModelTechnologyRequirements: incomplete research prerequisite fails");
            context.Assert(missing.Status == AIModelTechnologyRequirementStatus.ResearchStateUnavailable &&
                    missingNode.Status == AIModelTechnologyRequirementStatus.ResearchStateUnavailable &&
                    unavailable.Status == AIModelTechnologyRequirementStatus.ResearchStateUnavailable,
                "AIModelTechnologyRequirements: missing or unavailable research state is explicit");

            AIModelTechnologyRequirementResult unknown = evaluator.EvaluateRequirement(
                new AIModelTechnologyRequirement(
                    "req-unknown-research",
                    AIModelTechnologyRequirementKind.ResearchNodeCompleted,
                    "ai.research.unknown"),
                CreateContext(research: new[]
                {
                    new KeyValuePair<string, AIResearchPrerequisiteStatus>(
                        "ai.research.unknown",
                        AIResearchPrerequisiteStatus.Completed)
                }));
            context.Assert(unknown.Status ==
                    AIModelTechnologyRequirementStatus.UnknownRequirementReference,
                "AIModelTechnologyRequirements: unknown research reference is not trusted from caller state");
        }

        private static void TechnologyRequirements(TestRunner.TestContext context)
        {
            AIModelTechnologyRequirementEvaluator evaluator = CreateEvaluator(
                Definition(BinaryTechnology, progressionType: AIModelTechnologyProgressionType.Binary, maxLevel: 1),
                Definition(ProgressiveTechnology, progressionType: AIModelTechnologyProgressionType.Progressive, maxLevel: 4));
            AIModelTechnologyRequirement acquiredBinary = new AIModelTechnologyRequirement(
                "req-binary-acquired",
                AIModelTechnologyRequirementKind.TechnologyAcquired,
                BinaryTechnology);
            AIModelTechnologyRequirement progressiveAtThree = new AIModelTechnologyRequirement(
                "req-progressive-level-three",
                AIModelTechnologyRequirementKind.TechnologyDevelopmentLevel,
                ProgressiveTechnology,
                3);

            AIModelTechnologyRequirementResult acquired = evaluator.EvaluateRequirement(
                acquiredBinary,
                CreateContext(technologies: TechnologyStates(
                    BinaryTechnology,
                    new AIModelTechnologyState(true, 1))));
            AIModelTechnologyRequirementResult unacquired = evaluator.EvaluateRequirement(
                acquiredBinary,
                CreateContext(technologies: TechnologyStates(
                    BinaryTechnology,
                    new AIModelTechnologyState(false, 0))));
            AIModelTechnologyRequirementResult absent = evaluator.EvaluateRequirement(
                acquiredBinary,
                CreateContext(technologies: Array.Empty<KeyValuePair<string, AIModelTechnologyState>>()));
            AIModelTechnologyRequirementResult unavailable = evaluator.EvaluateRequirement(
                acquiredBinary,
                CreateContext(technologies: null));

            context.Assert(acquired.Satisfied &&
                    unacquired.Status == AIModelTechnologyRequirementStatus.NotSatisfied,
                "AIModelTechnologyRequirements: binary dependency requires actual acquired state");
            context.Assert(absent.Status == AIModelTechnologyRequirementStatus.NotSatisfied &&
                    unavailable.Status == AIModelTechnologyRequirementStatus.TechnologyStateMissing,
                "AIModelTechnologyRequirements: absent state differs from unavailable technology state");

            AIModelTechnologyRequirementResult below = evaluator.EvaluateRequirement(
                progressiveAtThree,
                CreateContext(technologies: TechnologyStates(
                    ProgressiveTechnology,
                    new AIModelTechnologyState(true, 2))));
            AIModelTechnologyRequirementResult at = evaluator.EvaluateRequirement(
                progressiveAtThree,
                CreateContext(technologies: TechnologyStates(
                    ProgressiveTechnology,
                    new AIModelTechnologyState(true, 3))));
            AIModelTechnologyRequirementResult above = evaluator.EvaluateRequirement(
                progressiveAtThree,
                CreateContext(technologies: TechnologyStates(
                    ProgressiveTechnology,
                    new AIModelTechnologyState(true, 4))));
            context.Assert(below.Status == AIModelTechnologyRequirementStatus.NotSatisfied &&
                    at.Satisfied && above.Satisfied,
                "AIModelTechnologyRequirements: progressive dependency compares levels below, at, and above minimum");

            AIModelTechnologyRequirementResult unknown = evaluator.EvaluateRequirement(
                new AIModelTechnologyRequirement(
                    "req-unknown-technology",
                    AIModelTechnologyRequirementKind.TechnologyAcquired,
                    "ai-technology.unknown"),
                CreateContext(technologies: Array.Empty<KeyValuePair<string, AIModelTechnologyState>>()));
            context.Assert(unknown.Status ==
                    AIModelTechnologyRequirementStatus.UnknownRequirementReference,
                "AIModelTechnologyRequirements: unknown technology reference is explicit");

            AIModelTechnologyRequirementResult binaryLevel = evaluator.EvaluateRequirement(
                new AIModelTechnologyRequirement(
                    "req-binary-progress",
                    AIModelTechnologyRequirementKind.TechnologyDevelopmentLevel,
                    BinaryTechnology),
                CreateContext(technologies: TechnologyStates(
                    BinaryTechnology,
                    new AIModelTechnologyState(true, 1))));
            context.Assert(binaryLevel.Status ==
                    AIModelTechnologyRequirementStatus.InvalidRequirement,
                "AIModelTechnologyRequirements: reject progressive-level requirement for binary technology");

            AIModelTechnologyRequirementResult aboveMaximum = evaluator.EvaluateRequirement(
                new AIModelTechnologyRequirement(
                    "req-progressive-level-above-maximum",
                    AIModelTechnologyRequirementKind.TechnologyDevelopmentLevel,
                    ProgressiveTechnology,
                    5),
                CreateContext(technologies: TechnologyStates(
                    ProgressiveTechnology,
                    new AIModelTechnologyState(true, 4))));
            context.Assert(aboveMaximum.Status ==
                    AIModelTechnologyRequirementStatus.InvalidRequirement,
                "AIModelTechnologyRequirements: reject required levels above the definition maximum");
        }

        private static void NestedDependencies(TestRunner.TestContext context)
        {
            AIModelTechnologyDefinition leaf = Definition(
                LeafTechnology,
                research: new[] { ResearchNode });
            AIModelTechnologyDefinition middle = Definition(
                MiddleTechnology,
                dependencies: new[]
                {
                    new AIModelTechnologyDependency(LeafTechnology)
                });
            AIModelTechnologyDefinition root = Definition(
                RootTechnology,
                research: new[] { ResearchNode },
                dependencies: new[]
                {
                    new AIModelTechnologyDependency(MiddleTechnology)
                });
            AIModelTechnologyRequirementEvaluator evaluator = CreateEvaluator(root, middle, leaf);

            AIModelTechnologyEvaluationResult satisfied = evaluator.EvaluateTechnologyRequirements(
                RootTechnology,
                CreateContext(
                    research: States(ResearchNode, AIResearchPrerequisiteStatus.Completed),
                    technologies: new[]
                    {
                        Pair(MiddleTechnology, new AIModelTechnologyState(true, 1)),
                        Pair(LeafTechnology, new AIModelTechnologyState(true, 1))
                    }));
            context.Assert(satisfied.Satisfied && satisfied.Requirements.Count == 4 &&
                    satisfied.Requirements.All(result => result.Satisfied),
                "AIModelTechnologyRequirements: recursively validates acquired nested dependencies and their prerequisites");

            AIModelTechnologyEvaluationResult unacquired = evaluator.EvaluateTechnologyRequirements(
                RootTechnology,
                CreateContext(
                    research: States(ResearchNode, AIResearchPrerequisiteStatus.Completed),
                    technologies: TechnologyStates(
                        MiddleTechnology,
                        new AIModelTechnologyState(false, 0))));
            context.Assert(unacquired.Status == AIModelTechnologyRequirementStatus.NotSatisfied &&
                    unacquired.Requirements.Any(result =>
                        result.ReferenceId == MiddleTechnology && !result.Satisfied),
                "AIModelTechnologyRequirements: dependency definition alone does not satisfy its acquisition requirement");

            AIModelTechnologyEvaluationResult nestedMissingResearch =
                evaluator.EvaluateTechnologyRequirements(
                    RootTechnology,
                    CreateContext(
                        research: null,
                        technologies: new[]
                        {
                            Pair(MiddleTechnology, new AIModelTechnologyState(true, 1)),
                            Pair(LeafTechnology, new AIModelTechnologyState(true, 1))
                        }));
            context.Assert(nestedMissingResearch.Requirements.Count(result =>
                    result.Status == AIModelTechnologyRequirementStatus.ResearchStateUnavailable) == 2,
                "AIModelTechnologyRequirements: missing nested research state remains unavailable");

            AIModelTechnologyEvaluationResult incompatible = CreateEvaluator(
                    Definition(
                        "ai-technology.other-specialty",
                        specializations: new[] { "ai-model.audio" }))
                .EvaluateTechnologyRequirements(
                    "ai-technology.other-specialty",
                    CreateContext(specialization: Graphics));
            context.Assert(incompatible.Status ==
                    AIModelTechnologyRequirementStatus.IncompatibleSpecialization,
                "AIModelTechnologyRequirements: reject target specialization mismatch");
        }

        private static void DeterminismAndImmutability(TestRunner.TestContext context)
        {
            string[] researchIds = { "ai.foundation.computation" };
            AIModelTechnologyDefinition definition = Definition(
                RootTechnology,
                research: researchIds,
                dependencies: new[]
                {
                    new AIModelTechnologyDependency(LeafTechnology),
                    new AIModelTechnologyDependency(MiddleTechnology)
                });
            AIModelTechnologyRequirementEvaluator evaluator = CreateEvaluator(
                definition,
                Definition(MiddleTechnology),
                Definition(LeafTechnology));
            var researchInput = new Dictionary<string, AIResearchPrerequisiteStatus>
            {
                [ResearchNode] = AIResearchPrerequisiteStatus.Completed
            };
            var technologyInput = new Dictionary<string, AIModelTechnologyState>
            {
                [LeafTechnology] = new AIModelTechnologyState(true, 1),
                [MiddleTechnology] = new AIModelTechnologyState(true, 1)
            };
            var evaluationContext = new AIModelTechnologyEvaluationContext(
                Guid.Parse("5c996595-5e1e-4e3b-a7c3-811453a764e1"),
                17,
                "model-test",
                Graphics,
                researchInput,
                technologyInput);
            AIModelTechnologyEvaluationResult first = evaluator.EvaluateTechnologyRequirements(
                RootTechnology,
                evaluationContext);
            AIModelTechnologyEvaluationResult second = evaluator.EvaluateTechnologyRequirements(
                RootTechnology,
                evaluationContext);

            researchIds[0] = "ai.research.unknown";
            researchInput[ResearchNode] = AIResearchPrerequisiteStatus.Unavailable;
            technologyInput[LeafTechnology] = new AIModelTechnologyState(false, 0);

            context.Assert(evaluationContext.ResearchStates[ResearchNode] ==
                    AIResearchPrerequisiteStatus.Completed &&
                    evaluationContext.TechnologyStates[LeafTechnology].IsAcquired &&
                    definition.RequiredResearchNodeIds.Contains(ResearchNode),
                "AIModelTechnologyRequirements: context and definition snapshot supplied collections");
            context.Assert(first.Status == second.Status &&
                    first.Requirements.Select(ResultFingerprint)
                        .SequenceEqual(second.Requirements.Select(ResultFingerprint)) &&
                    first.Requirements.Select(result => result.RequirementId)
                        .SequenceEqual(first.Requirements.Select(result => result.RequirementId)
                            .OrderBy(id => id, StringComparer.Ordinal)),
                "AIModelTechnologyRequirements: repeated evaluation has deterministic ordered results");

            bool readOnly = false;
            try
            {
                ((IDictionary<string, AIModelTechnologyState>)evaluationContext.TechnologyStates)
                    .Clear();
            }
            catch (NotSupportedException)
            {
                readOnly = true;
            }
            context.Assert(readOnly,
                "AIModelTechnologyRequirements: supplied technology state is exposed read-only");
        }

        private static void InvalidContextsAndRequirementKinds(TestRunner.TestContext context)
        {
            AIModelTechnologyRequirementEvaluator evaluator = CreateEvaluator(
                Definition(RootTechnology));
            var invalidIdentity = new AIModelTechnologyEvaluationContext(
                Guid.Empty,
                0,
                "bad model",
                Graphics,
                null,
                null);
            var duplicateTechnologyStates = new AIModelTechnologyEvaluationContext(
                Guid.NewGuid(),
                1,
                "model-test",
                Graphics,
                null,
                new[]
                {
                    Pair(BinaryTechnology, new AIModelTechnologyState(true, 1)),
                    Pair(BinaryTechnology, new AIModelTechnologyState(true, 1))
                });
            var invalidLevel = new AIModelTechnologyEvaluationContext(
                Guid.NewGuid(),
                1,
                "model-test",
                Graphics,
                null,
                TechnologyStates(RootTechnology, new AIModelTechnologyState(true, 5)));
            var invalidResearchStatus = new AIModelTechnologyEvaluationContext(
                Guid.NewGuid(),
                1,
                "model-test",
                Graphics,
                States(ResearchNode, (AIResearchPrerequisiteStatus)99),
                null);
            AIModelTechnologyRequirementResult badInput = evaluator.EvaluateRequirement(
                new AIModelTechnologyRequirement(
                    "req-invalid-context",
                    AIModelTechnologyRequirementKind.TechnologyAcquired,
                    RootTechnology),
                invalidIdentity);
            AIModelTechnologyRequirementResult duplicateInput = evaluator.EvaluateRequirement(
                new AIModelTechnologyRequirement(
                    "req-duplicate-context",
                    AIModelTechnologyRequirementKind.TechnologyAcquired,
                    RootTechnology),
                duplicateTechnologyStates);
            AIModelTechnologyRequirementResult malformedState = evaluator.EvaluateRequirement(
                new AIModelTechnologyRequirement(
                    "req-malformed-state",
                    AIModelTechnologyRequirementKind.TechnologyAcquired,
                    RootTechnology),
                invalidLevel);
            context.Assert(badInput.Status == AIModelTechnologyRequirementStatus.InvalidContext &&
                    duplicateInput.Status == AIModelTechnologyRequirementStatus.InvalidContext &&
                    malformedState.Status == AIModelTechnologyRequirementStatus.InvalidContext &&
                    !invalidResearchStatus.IsValid,
                "AIModelTechnologyRequirements: malformed identity, state, and research status fail closed");

            var unknownSpecialization = CreateContext(specialization: "ai-model.unknown");
            context.Assert(evaluator.EvaluateTechnologyRequirements(
                        RootTechnology,
                        unknownSpecialization).Status ==
                    AIModelTechnologyRequirementStatus.InvalidContext,
                "AIModelTechnologyRequirements: unregistered context specialization is invalid");

            AIModelTechnologyRequirementResult unsupported = evaluator.EvaluateRequirement(
                new AIModelTechnologyRequirement(
                    "req-future-kind",
                    (AIModelTechnologyRequirementKind)99,
                    RootTechnology),
                CreateContext());
            context.Assert(unsupported.Status ==
                    AIModelTechnologyRequirementStatus.UnsupportedRequirementKind,
                "AIModelTechnologyRequirements: unsupported requirement kinds return a typed result");

            AIModelTechnologyEvaluationResult unknownTarget = evaluator.EvaluateTechnologyRequirements(
                "ai-technology.unknown",
                CreateContext());
            context.Assert(unknownTarget.Status ==
                    AIModelTechnologyRequirementStatus.UnknownRequirementReference,
                "AIModelTechnologyRequirements: unknown target technology returns a typed result");

            bool invalidAcquisitionLevelRejected = false;
            try
            {
                new AIModelTechnologyRequirement(
                    "req-invalid-acquired-level",
                    AIModelTechnologyRequirementKind.TechnologyAcquired,
                    BinaryTechnology,
                    2);
            }
            catch (ArgumentOutOfRangeException)
            {
                invalidAcquisitionLevelRejected = true;
            }
            context.Assert(invalidAcquisitionLevelRejected,
                "AIModelTechnologyRequirements: acquisition requirements use canonical minimum level one");
        }

        private static AIModelTechnologyDefinition Definition(
            string id,
            IEnumerable<string> research = null,
            IEnumerable<AIModelTechnologyDependency> dependencies = null,
            IEnumerable<string> specializations = null,
            AIModelTechnologyProgressionType progressionType =
                AIModelTechnologyProgressionType.Progressive,
            int maxLevel = 4)
        {
            return new AIModelTechnologyDefinition(
                id,
                "ai_technology.test.name",
                "ai_technology.test.description",
                "ai-capability.test",
                specializations ?? new[] { Graphics },
                progressionType,
                maxLevel,
                research,
                dependencies);
        }

        private static AIModelTechnologyRequirement ResearchRequirement(string researchId)
        {
            return new AIModelTechnologyRequirement(
                "req-research-" + researchId,
                AIModelTechnologyRequirementKind.ResearchNodeCompleted,
                researchId);
        }

        private static AIModelTechnologyRequirementEvaluator CreateEvaluator(
            params AIModelTechnologyDefinition[] definitions)
        {
            AIModelCatalog specializations =
                AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault());
            return new AIModelTechnologyRequirementEvaluator(
                new AIModelTechnologyCatalog(
                    definitions,
                    specializations,
                    AIResearchCatalog.CreateDefault()));
        }

        private static AIModelTechnologyEvaluationContext CreateContext(
            IEnumerable<KeyValuePair<string, AIResearchPrerequisiteStatus>> research = null,
            IEnumerable<KeyValuePair<string, AIModelTechnologyState>> technologies = null,
            string specialization = Graphics)
        {
            return new AIModelTechnologyEvaluationContext(
                Guid.Parse("5c996595-5e1e-4e3b-a7c3-811453a764e1"),
                17,
                "model-test",
                specialization,
                research,
                technologies);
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

        private static KeyValuePair<string, AIModelTechnologyState>[] TechnologyStates(
            string id,
            AIModelTechnologyState state)
        {
            return new[] { Pair(id, state) };
        }

        private static KeyValuePair<string, AIModelTechnologyState> Pair(
            string id,
            AIModelTechnologyState state)
        {
            return new KeyValuePair<string, AIModelTechnologyState>(id, state);
        }

        private static string ResultFingerprint(AIModelTechnologyRequirementResult result)
        {
            return result.RequirementId + "|" + result.ReferenceId + "|" +
                result.RequirementKind + "|" + result.Status + "|" + result.Explanation;
        }
    }
}
