using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIModels;
using MGT2_OverhaulMod.Systems.AIResearch;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIModelTechnologyCatalogTests
    {
        public static void Run(TestRunner.TestContext context)
        {
            DefinitionValidation(context);
            CatalogFilteringAndSnapshots(context);
            RegistrationValidation(context);
            BatchDependencyValidation(context);
        }

        private static void DefinitionValidation(TestRunner.TestContext context)
        {
            string[] specializations = { "ai-model.graphics" };
            string[] researchPrerequisites = { "ai.foundation.computation" };
            var definition = new AIModelTechnologyDefinition(
                "ai-technology.texture-generation",
                "ai_technology.texture_generation.name",
                "ai_technology.texture_generation.description",
                "ai-capability.texture-generation",
                specializations,
                AIModelTechnologyProgressionType.Progressive,
                4,
                researchPrerequisites,
                canBeDevelopedThroughTraining: true);

            specializations[0] = "ai-model.programming";
            researchPrerequisites[0] = "ai.research.unknown";
            context.Assert(definition.ApplicableSpecializationIds.SequenceEqual(
                    new[] { "ai-model.graphics" }) &&
                    definition.RequiredResearchNodeIds.SequenceEqual(
                        new[] { "ai.foundation.computation" }),
                "AIModelTechnologies: definitions snapshot caller-owned identifier collections");

            bool readOnly = false;
            try
            {
                ((IList<string>)definition.ApplicableSpecializationIds).Add("ai-model.audio");
            }
            catch (NotSupportedException)
            {
                readOnly = true;
            }
            context.Assert(readOnly,
                "AIModelTechnologies: definition collections are exposed read-only");
            context.Assert(definition.ProgressionType == AIModelTechnologyProgressionType.Progressive &&
                    definition.MaximumDevelopmentLevel == 4 &&
                    definition.CanBeDevelopedThroughTraining,
                "AIModelTechnologies: valid progressive metadata is retained");

            ExpectArgumentFailure(context,
                "AIModelTechnologies: reject invalid stable technology identifiers",
                () => CreateDefinition(id: "Bad Technology"));
            ExpectArgumentFailure(context,
                "AIModelTechnologies: reject invalid localization identifiers",
                () => CreateDefinition(displayNameKey: "Invalid Name"));
            ExpectArgumentFailure(context,
                "AIModelTechnologies: reject invalid capability identifiers",
                () => CreateDefinition(capabilityId: "texture capability"));
            ExpectArgumentFailure(context,
                "AIModelTechnologies: require at least one applicable specialization",
                () => CreateDefinition(specializations: Array.Empty<string>()));
            ExpectArgumentFailure(context,
                "AIModelTechnologies: reject duplicate applicable specializations",
                () => CreateDefinition(specializations: new[]
                {
                    "ai-model.graphics",
                    "ai-model.graphics"
                }));
            ExpectArgumentFailure(context,
                "AIModelTechnologies: binary technologies require canonical maximum level one",
                () => CreateDefinition(
                    progressionType: AIModelTechnologyProgressionType.Binary,
                    maximumDevelopmentLevel: 2));
            ExpectArgumentFailure(context,
                "AIModelTechnologies: progressive technologies require multiple levels",
                () => CreateDefinition(
                    progressionType: AIModelTechnologyProgressionType.Progressive,
                    maximumDevelopmentLevel: 1));
            ExpectArgumentFailure(context,
                "AIModelTechnologies: reject training development on binary technologies",
                () => CreateDefinition(
                    progressionType: AIModelTechnologyProgressionType.Binary,
                    maximumDevelopmentLevel: 1,
                    canBeDevelopedThroughTraining: true));
            ExpectArgumentFailure(context,
                "AIModelTechnologies: reject invalid progression type",
                () => CreateDefinition(
                    progressionType: (AIModelTechnologyProgressionType)99));
            ExpectArgumentFailure(context,
                "AIModelTechnologies: reject invalid research prerequisite identifiers",
                () => CreateDefinition(researchPrerequisites: new[] { "Bad Research ID" }));
            ExpectArgumentFailure(context,
                "AIModelTechnologies: reject duplicate research prerequisites",
                () => CreateDefinition(researchPrerequisites: new[]
                {
                    "ai.foundation.computation",
                    "ai.foundation.computation"
                }));

            ExpectArgumentFailure(context,
                "AIModelTechnologies: reject invalid dependency identifiers",
                () => new AIModelTechnologyDependency("Bad Technology"));
            ExpectArgumentFailure(context,
                "AIModelTechnologies: reject nonpositive dependency levels",
                () => new AIModelTechnologyDependency(
                    "ai-technology.texture-generation",
                    0));
            ExpectArgumentFailure(context,
                "AIModelTechnologies: reject duplicate technology dependencies",
                () => CreateDefinition(dependencies: new[]
                {
                    new AIModelTechnologyDependency("ai-technology.texture-generation"),
                    new AIModelTechnologyDependency("ai-technology.texture-generation")
                }));
        }

        private static void CatalogFilteringAndSnapshots(TestRunner.TestContext context)
        {
            AIModelCatalog specializations = CreateSpecializationCatalog();
            AIResearchCatalog research = AIResearchCatalog.CreateDefault();
            AIModelTechnologyDefinition graphicsRoot = CreateDefinition(
                id: "ai-technology.graphics-root",
                specializations: new[] { "ai-model.graphics" });
            AIModelTechnologyDefinition graphicsLeaf = CreateDefinition(
                id: "ai-technology.graphics-leaf",
                specializations: new[] { "ai-model.graphics" },
                dependencies: new[]
                {
                    new AIModelTechnologyDependency(graphicsRoot.Id)
                });
            AIModelTechnologyDefinition audioTech = CreateDefinition(
                id: "ai-technology.audio-processing",
                capabilityId: "ai-capability.audio-processing",
                specializations: new[] { "ai-model.audio" });

            var catalog = new AIModelTechnologyCatalog(
                new[] { graphicsLeaf, audioTech, graphicsRoot },
                specializations,
                research);

            context.Assert(catalog.Definitions.Select(definition => definition.Id)
                    .SequenceEqual(new[]
                    {
                        "ai-technology.audio-processing",
                        "ai-technology.graphics-leaf",
                        "ai-technology.graphics-root"
                    }, StringComparer.Ordinal),
                "AIModelTechnologies: catalog returns definitions in stable ID order");
            context.Assert(catalog.GetDefinitionsForSpecialization("ai-model.graphics")
                    .Select(definition => definition.Id)
                    .SequenceEqual(new[]
                    {
                        "ai-technology.graphics-leaf",
                        "ai-technology.graphics-root"
                    }, StringComparer.Ordinal) &&
                    catalog.GetDefinitionsForSpecialization("ai-model.audio")
                        .Select(definition => definition.Id)
                        .SequenceEqual(new[] { "ai-technology.audio-processing" }),
                "AIModelTechnologies: specialization lookup filters the global registry");
            context.Assert(catalog.GetDefinitionsForSpecialization("ai-model.programming").Count == 0 &&
                    catalog.GetDefinitionsForSpecialization("ai-model.unknown").Count == 0,
                "AIModelTechnologies: empty and unknown specialization trees fail closed");
            context.Assert(catalog.TryGetDefinition(graphicsRoot.Id, out AIModelTechnologyDefinition found) &&
                    ReferenceEquals(found, graphicsRoot) &&
                    !catalog.TryGetDefinition(null, out _),
                "AIModelTechnologies: catalog resolves exact stable IDs and rejects empty lookups");

            bool readOnly = false;
            try
            {
                ((IList<AIModelTechnologyDefinition>)catalog.Definitions).Clear();
            }
            catch (NotSupportedException)
            {
                readOnly = true;
            }
            context.Assert(readOnly,
                "AIModelTechnologies: catalog definitions are exposed read-only");
        }

        private static void RegistrationValidation(TestRunner.TestContext context)
        {
            AIModelCatalog specializations = CreateSpecializationCatalog();
            AIResearchCatalog research = AIResearchCatalog.CreateDefault();
            var catalog = new AIModelTechnologyCatalog(specializations, research);

            context.Assert(!catalog.TryRegister(CreateDefinition(
                        specializations: new[] { "ai-model.unknown" }),
                    out string unknownSpecializationError) &&
                    !string.IsNullOrWhiteSpace(unknownSpecializationError),
                "AIModelTechnologies: reject unregistered specialization references");
            context.Assert(!catalog.TryRegister(CreateDefinition(
                        researchPrerequisites: new[] { "ai.research.unknown" }),
                    out string unknownResearchError) &&
                    !string.IsNullOrWhiteSpace(unknownResearchError),
                "AIModelTechnologies: reject unknown research prerequisite references");
            context.Assert(!catalog.TryRegister(CreateDefinition(
                        dependencies: new[]
                        {
                            new AIModelTechnologyDependency("ai-technology.missing")
                        }),
                    out string unknownDependencyError) &&
                    !string.IsNullOrWhiteSpace(unknownDependencyError),
                "AIModelTechnologies: reject unknown technology dependencies");

            var prerequisite = CreateDefinition(id: "ai-technology.prerequisite");
            var dependent = CreateDefinition(
                id: "ai-technology.dependent",
                dependencies: new[]
                {
                    new AIModelTechnologyDependency(prerequisite.Id)
                });
            context.Assert(catalog.TryRegister(prerequisite, out _) &&
                    catalog.TryRegister(dependent, out _),
                "AIModelTechnologies: register definitions after validating their dependencies");
            context.Assert(!catalog.TryRegister(prerequisite, out string duplicateError) &&
                    !string.IsNullOrWhiteSpace(duplicateError),
                "AIModelTechnologies: reject duplicate technology IDs");

            var wrongLevelCatalog = new AIModelTechnologyCatalog(specializations, research);
            var binaryPrerequisite = CreateDefinition(
                id: "ai-technology.binary",
                progressionType: AIModelTechnologyProgressionType.Binary,
                maximumDevelopmentLevel: 1);
            wrongLevelCatalog.TryRegister(binaryPrerequisite, out _);
            context.Assert(!wrongLevelCatalog.TryRegister(CreateDefinition(
                        id: "ai-technology.requires-invalid-level",
                        dependencies: new[]
                        {
                            new AIModelTechnologyDependency(binaryPrerequisite.Id, 2)
                        }),
                    out string invalidLevelError) &&
                    !string.IsNullOrWhiteSpace(invalidLevelError),
                "AIModelTechnologies: reject dependency levels above the prerequisite maximum");

            var scopeCatalog = new AIModelTechnologyCatalog(specializations, research);
            scopeCatalog.TryRegister(CreateDefinition(
                id: "ai-technology.graphics-only",
                specializations: new[] { "ai-model.graphics" }), out _);
            context.Assert(!scopeCatalog.TryRegister(CreateDefinition(
                        id: "ai-technology.cross-scope",
                        specializations: new[]
                        {
                            "ai-model.graphics",
                            "ai-model.programming"
                        },
                        dependencies: new[]
                        {
                            new AIModelTechnologyDependency("ai-technology.graphics-only")
                        }),
                    out string scopeError) &&
                    !string.IsNullOrWhiteSpace(scopeError),
                "AIModelTechnologies: dependencies must support every specialization in the dependent definition");
        }

        private static void BatchDependencyValidation(TestRunner.TestContext context)
        {
            AIModelCatalog specializations = CreateSpecializationCatalog();
            AIResearchCatalog research = AIResearchCatalog.CreateDefault();

            var root = CreateDefinition(id: "ai-technology.batch-root");
            var leaf = CreateDefinition(
                id: "ai-technology.batch-leaf",
                dependencies: new[]
                {
                    new AIModelTechnologyDependency(root.Id)
                });
            var forwardReferenceCatalog = new AIModelTechnologyCatalog(
                new[] { leaf, root },
                specializations,
                research);
            context.Assert(forwardReferenceCatalog.Definitions.Count == 2,
                "AIModelTechnologies: batch registration accepts valid forward references");

            var first = CreateDefinition(
                id: "ai-technology.cycle-first",
                dependencies: new[]
                {
                    new AIModelTechnologyDependency("ai-technology.cycle-second")
                });
            var second = CreateDefinition(
                id: "ai-technology.cycle-second",
                dependencies: new[]
                {
                    new AIModelTechnologyDependency(first.Id)
                });
            ExpectCatalogFailure(
                context,
                "AIModelTechnologies: reject dependency cycles in batch registration",
                new[] { first, second },
                specializations,
                research);

            ExpectCatalogFailure(
                context,
                "AIModelTechnologies: reject unknown dependencies in batch registration",
                new[]
                {
                    CreateDefinition(
                        dependencies: new[]
                        {
                            new AIModelTechnologyDependency("ai-technology.unregistered")
                        })
                },
                specializations,
                research);
            ExpectCatalogFailure(
                context,
                "AIModelTechnologies: reject duplicate IDs in batch registration",
                new[]
                {
                    CreateDefinition(id: "ai-technology.duplicate"),
                    CreateDefinition(id: "ai-technology.duplicate")
                },
                specializations,
                research);
            ExpectCatalogFailure(
                context,
                "AIModelTechnologies: reject null entries in batch registration",
                new AIModelTechnologyDefinition[] { null },
                specializations,
                research);
        }

        private static AIModelTechnologyDefinition CreateDefinition(
            string id = "ai-technology.test",
            string displayNameKey = "ai_technology.test.name",
            string descriptionKey = "ai_technology.test.description",
            string capabilityId = "ai-capability.test",
            IEnumerable<string> specializations = null,
            AIModelTechnologyProgressionType progressionType =
                AIModelTechnologyProgressionType.Progressive,
            int maximumDevelopmentLevel = 3,
            IEnumerable<string> researchPrerequisites = null,
            IEnumerable<AIModelTechnologyDependency> dependencies = null,
            bool canBeDevelopedThroughTraining = false)
        {
            return new AIModelTechnologyDefinition(
                id,
                displayNameKey,
                descriptionKey,
                capabilityId,
                specializations ?? new[] { "ai-model.graphics" },
                progressionType,
                maximumDevelopmentLevel,
                researchPrerequisites ?? new[] { "ai.foundation.computation" },
                dependencies,
                canBeDevelopedThroughTraining);
        }

        private static AIModelCatalog CreateSpecializationCatalog()
        {
            return AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault());
        }

        private static void ExpectArgumentFailure(
            TestRunner.TestContext context,
            string name,
            Action action)
        {
            bool failed = false;
            try
            {
                action();
            }
            catch (ArgumentException)
            {
                failed = true;
            }

            context.Assert(failed, name);
        }

        private static void ExpectCatalogFailure(
            TestRunner.TestContext context,
            string name,
            IEnumerable<AIModelTechnologyDefinition> definitions,
            AIModelCatalog specializations,
            AIResearchCatalog research)
        {
            bool failed = false;
            try
            {
                new AIModelTechnologyCatalog(definitions, specializations, research);
            }
            catch (ArgumentException)
            {
                failed = true;
            }

            context.Assert(failed, name);
        }
    }
}
