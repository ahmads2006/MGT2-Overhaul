using System;
using System.Collections.Generic;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTechnologyRequirementEvaluator
    {
        private readonly AIModelTechnologyCatalog _catalog;

        public AIModelTechnologyRequirementEvaluator(AIModelTechnologyCatalog catalog)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        internal bool UsesCatalog(AIModelTechnologyCatalog catalog)
        {
            return ReferenceEquals(_catalog, catalog);
        }

        public AIModelTechnologyEvaluationResult EvaluateTechnologyRequirements(
            string technologyId,
            AIModelTechnologyEvaluationContext context)
        {
            if (context == null || !context.IsValid)
            {
                return AIModelTechnologyEvaluationResult.Failure(
                    AIModelTechnologyRequirementStatus.InvalidContext,
                    context?.ValidationError ?? "Technology evaluation context is missing.");
            }
            if (!_catalog.IsKnownSpecialization(context.TargetSpecializationId))
            {
                return AIModelTechnologyEvaluationResult.Failure(
                    AIModelTechnologyRequirementStatus.InvalidContext,
                    $"Specialization '{context.TargetSpecializationId}' is not registered.");
            }

            Dictionary<string, AIModelTechnologyDefinition> definitions = _catalog.Definitions
                .ToDictionary(definition => definition.Id, StringComparer.Ordinal);
            if (!definitions.TryGetValue(
                    technologyId ?? string.Empty,
                    out AIModelTechnologyDefinition target))
            {
                return AIModelTechnologyEvaluationResult.Failure(
                    AIModelTechnologyRequirementStatus.UnknownRequirementReference,
                    $"Technology '{technologyId}' is not registered.");
            }

            var results = new List<AIModelTechnologyRequirementResult>();
            if (!IsApplicable(target, context.TargetSpecializationId))
            {
                return AIModelTechnologyEvaluationResult.Failure(
                    AIModelTechnologyRequirementStatus.IncompatibleSpecialization,
                    $"Technology '{target.Id}' does not apply to specialization '{context.TargetSpecializationId}'.");
            }

            var evaluatedDefinitions = new HashSet<string>(StringComparer.Ordinal);
            EvaluateDefinitionRequirements(
                target,
                context,
                definitions,
                evaluatedDefinitions,
                results);
            return new AIModelTechnologyEvaluationResult(results);
        }

        public AIModelTechnologyRequirementResult EvaluateRequirement(
            AIModelTechnologyRequirement requirement,
            AIModelTechnologyEvaluationContext context)
        {
            if (context == null || !context.IsValid)
            {
                return CreateResult(
                    requirement,
                    AIModelTechnologyRequirementStatus.InvalidContext,
                    context?.ValidationError ?? "Technology evaluation context is missing.");
            }
            if (requirement == null)
            {
                return new AIModelTechnologyRequirementResult(
                    "requirement.missing",
                    string.Empty,
                    (AIModelTechnologyRequirementKind)(-1),
                    AIModelTechnologyRequirementStatus.InvalidContext,
                    "Technology requirement is missing.");
            }
            if (!_catalog.IsKnownSpecialization(context.TargetSpecializationId))
            {
                return CreateResult(
                    requirement,
                    AIModelTechnologyRequirementStatus.InvalidContext,
                    $"Specialization '{context.TargetSpecializationId}' is not registered.");
            }

            Dictionary<string, AIModelTechnologyDefinition> definitions = _catalog.Definitions
                .ToDictionary(definition => definition.Id, StringComparer.Ordinal);
            return EvaluateRequirementCore(requirement, context, definitions);
        }

        private void EvaluateDefinitionRequirements(
            AIModelTechnologyDefinition definition,
            AIModelTechnologyEvaluationContext context,
            IReadOnlyDictionary<string, AIModelTechnologyDefinition> definitions,
            ISet<string> evaluatedDefinitions,
            ICollection<AIModelTechnologyRequirementResult> results)
        {
            if (!evaluatedDefinitions.Add(definition.Id))
                return;

            foreach (string researchNodeId in definition.RequiredResearchNodeIds
                .OrderBy(id => id, StringComparer.Ordinal))
            {
                var requirement = new AIModelTechnologyRequirement(
                    CreateRequirementId(
                        definition.Id,
                        AIModelTechnologyRequirementKind.ResearchNodeCompleted,
                        researchNodeId),
                    AIModelTechnologyRequirementKind.ResearchNodeCompleted,
                    researchNodeId);
                results.Add(EvaluateResearchRequirement(requirement, context));
            }

            foreach (AIModelTechnologyDependency dependency in definition.Dependencies
                .OrderBy(item => item.TechnologyId, StringComparer.Ordinal))
            {
                AIModelTechnologyRequirementKind kind =
                    dependency.MinimumDevelopmentLevel == 1
                        ? AIModelTechnologyRequirementKind.TechnologyAcquired
                        : AIModelTechnologyRequirementKind.TechnologyDevelopmentLevel;
                var requirement = new AIModelTechnologyRequirement(
                    CreateRequirementId(definition.Id, kind, dependency.TechnologyId),
                    kind,
                    dependency.TechnologyId,
                    dependency.MinimumDevelopmentLevel);
                AIModelTechnologyRequirementResult result = EvaluateTechnologyRequirement(
                    requirement,
                    context,
                    definitions);
                results.Add(result);

                if (!result.Satisfied ||
                    !definitions.TryGetValue(
                        dependency.TechnologyId,
                        out AIModelTechnologyDefinition dependencyDefinition) ||
                    !IsApplicable(dependencyDefinition, context.TargetSpecializationId))
                {
                    continue;
                }

                EvaluateDefinitionRequirements(
                    dependencyDefinition,
                    context,
                    definitions,
                    evaluatedDefinitions,
                    results);
            }
        }

        private AIModelTechnologyRequirementResult EvaluateRequirementCore(
            AIModelTechnologyRequirement requirement,
            AIModelTechnologyEvaluationContext context,
            IReadOnlyDictionary<string, AIModelTechnologyDefinition> definitions)
        {
            switch (requirement.Kind)
            {
                case AIModelTechnologyRequirementKind.ResearchNodeCompleted:
                    return EvaluateResearchRequirement(requirement, context);
                case AIModelTechnologyRequirementKind.TechnologyAcquired:
                case AIModelTechnologyRequirementKind.TechnologyDevelopmentLevel:
                    return EvaluateTechnologyRequirement(
                        requirement,
                        context,
                        definitions);
                default:
                    return CreateResult(
                        requirement,
                        AIModelTechnologyRequirementStatus.UnsupportedRequirementKind,
                        $"Requirement '{requirement.Id}' uses unsupported kind '{requirement.Kind}'.");
            }
        }

        private AIModelTechnologyRequirementResult EvaluateResearchRequirement(
            AIModelTechnologyRequirement requirement,
            AIModelTechnologyEvaluationContext context)
        {
            if (!_catalog.IsKnownResearchPrerequisite(requirement.ReferenceId))
            {
                return CreateResult(
                    requirement,
                    AIModelTechnologyRequirementStatus.UnknownRequirementReference,
                    $"Research prerequisite '{requirement.ReferenceId}' is not registered.");
            }
            if (!context.HasResearchState)
            {
                return CreateResult(
                    requirement,
                    AIModelTechnologyRequirementStatus.ResearchStateUnavailable,
                    $"Research state for prerequisite '{requirement.ReferenceId}' was not supplied.");
            }
            if (!context.ResearchStates.TryGetValue(
                    requirement.ReferenceId,
                    out AIResearchPrerequisiteStatus researchStatus))
            {
                return CreateResult(
                    requirement,
                    AIModelTechnologyRequirementStatus.ResearchStateUnavailable,
                    $"Research state for prerequisite '{requirement.ReferenceId}' is missing.");
            }

            switch (researchStatus)
            {
                case AIResearchPrerequisiteStatus.Completed:
                    return CreateResult(
                        requirement,
                        AIModelTechnologyRequirementStatus.Satisfied,
                        $"Research prerequisite '{requirement.ReferenceId}' is completed.");
                case AIResearchPrerequisiteStatus.NotCompleted:
                    return CreateResult(
                        requirement,
                        AIModelTechnologyRequirementStatus.NotSatisfied,
                        $"Research prerequisite '{requirement.ReferenceId}' is not completed.");
                case AIResearchPrerequisiteStatus.UnknownNode:
                    return CreateResult(
                        requirement,
                        AIModelTechnologyRequirementStatus.UnknownRequirementReference,
                        $"Research prerequisite '{requirement.ReferenceId}' is unknown.");
                case AIResearchPrerequisiteStatus.Unavailable:
                    return CreateResult(
                        requirement,
                        AIModelTechnologyRequirementStatus.ResearchStateUnavailable,
                        $"Research state for prerequisite '{requirement.ReferenceId}' is unavailable.");
                default:
                    return CreateResult(
                        requirement,
                        AIModelTechnologyRequirementStatus.ResearchStateUnavailable,
                        $"Research state for prerequisite '{requirement.ReferenceId}' is invalid.");
            }
        }

        private static AIModelTechnologyRequirementResult EvaluateTechnologyRequirement(
            AIModelTechnologyRequirement requirement,
            AIModelTechnologyEvaluationContext context,
            IReadOnlyDictionary<string, AIModelTechnologyDefinition> definitions)
        {
            if (!definitions.TryGetValue(
                    requirement.ReferenceId,
                    out AIModelTechnologyDefinition definition))
            {
                return CreateResult(
                    requirement,
                    AIModelTechnologyRequirementStatus.UnknownRequirementReference,
                    $"Technology reference '{requirement.ReferenceId}' is not registered.");
            }
            if (requirement.Kind == AIModelTechnologyRequirementKind.TechnologyDevelopmentLevel &&
                definition.ProgressionType != AIModelTechnologyProgressionType.Progressive)
            {
                return CreateResult(
                    requirement,
                    AIModelTechnologyRequirementStatus.InvalidRequirement,
                    $"Technology '{definition.Id}' is binary and has no progressive development levels.");
            }
            if (requirement.MinimumDevelopmentLevel > definition.MaximumDevelopmentLevel)
            {
                return CreateResult(
                    requirement,
                    AIModelTechnologyRequirementStatus.InvalidRequirement,
                    $"Requirement level {requirement.MinimumDevelopmentLevel} exceeds technology '{definition.Id}' maximum level {definition.MaximumDevelopmentLevel}.");
            }
            if (!IsApplicable(definition, context.TargetSpecializationId))
            {
                return CreateResult(
                    requirement,
                    AIModelTechnologyRequirementStatus.IncompatibleSpecialization,
                    $"Technology '{definition.Id}' does not apply to specialization '{context.TargetSpecializationId}'.");
            }
            if (!context.HasTechnologyState)
            {
                return CreateResult(
                    requirement,
                    AIModelTechnologyRequirementStatus.TechnologyStateMissing,
                    $"Technology state for '{definition.Id}' was not supplied.");
            }

            AIModelTechnologyStateSet stateSet = context.TechnologyStateSet;
            if (stateSet != null)
            {
                if (stateSet.Availability == AIModelTechnologyStateSetAvailability.Malformed)
                {
                    return CreateResult(
                        requirement,
                        AIModelTechnologyRequirementStatus.InvalidTechnologyState,
                        stateSet.Error ?? "Technology state set is malformed.");
                }
                if (stateSet.Availability ==
                    AIModelTechnologyStateSetAvailability.Unavailable)
                {
                    return CreateResult(
                        requirement,
                        AIModelTechnologyRequirementStatus.TechnologyStateMissing,
                        stateSet.Error ?? "Technology state set is unavailable.");
                }
                if (stateSet.Availability ==
                        AIModelTechnologyStateSetAvailability.Incomplete &&
                    !stateSet.TryGetState(definition.Id, out _))
                {
                    return CreateResult(
                        requirement,
                        AIModelTechnologyRequirementStatus.TechnologyStateMissing,
                        $"Technology state for '{definition.Id}' is absent from an incomplete state set.");
                }
            }
            if (!context.TechnologyStates.TryGetValue(
                    definition.Id,
                    out AIModelTechnologyState state))
            {
                return CreateResult(
                    requirement,
                    AIModelTechnologyRequirementStatus.NotSatisfied,
                    $"Technology '{definition.Id}' has no acquired state.");
            }
            if (!state.IsValidFor(definition))
            {
                return CreateResult(
                    requirement,
                    AIModelTechnologyRequirementStatus.InvalidContext,
                    $"Technology state for '{definition.Id}' is malformed or exceeds its definition.");
            }
            if (!state.IsAcquired)
            {
                return CreateResult(
                    requirement,
                    AIModelTechnologyRequirementStatus.NotSatisfied,
                    $"Technology '{definition.Id}' has not been acquired.");
            }

            int minimumLevel = requirement.Kind == AIModelTechnologyRequirementKind.TechnologyAcquired
                ? 1
                : requirement.MinimumDevelopmentLevel;
            if (state.DevelopmentLevel < minimumLevel)
            {
                return CreateResult(
                    requirement,
                    AIModelTechnologyRequirementStatus.NotSatisfied,
                    $"Technology '{definition.Id}' is at level {state.DevelopmentLevel}; level {minimumLevel} is required.");
            }

            return CreateResult(
                requirement,
                AIModelTechnologyRequirementStatus.Satisfied,
                $"Technology '{definition.Id}' satisfies the required level {minimumLevel}.");
        }

        private static bool IsApplicable(
            AIModelTechnologyDefinition definition,
            string specializationId)
        {
            return definition.ApplicableSpecializationIds.Contains(
                specializationId,
                StringComparer.Ordinal);
        }

        private static AIModelTechnologyRequirementResult CreateResult(
            AIModelTechnologyRequirement requirement,
            AIModelTechnologyRequirementStatus status,
            string explanation)
        {
            return new AIModelTechnologyRequirementResult(
                requirement?.Id ?? "requirement.invalid",
                requirement?.ReferenceId ?? string.Empty,
                requirement?.Kind ?? (AIModelTechnologyRequirementKind)(-1),
                status,
                explanation);
        }

        private static string CreateRequirementId(
            string technologyId,
            AIModelTechnologyRequirementKind kind,
            string referenceId)
        {
            return "req-" + technologyId + "-" + kind.ToString().ToLowerInvariant() +
                "-" + referenceId;
        }
    }
}
