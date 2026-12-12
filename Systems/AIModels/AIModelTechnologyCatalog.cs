using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIResearch;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTechnologyCatalog
    {
        private readonly object _lock = new object();
        private readonly Dictionary<string, AIModelTechnologyDefinition> _definitions =
            new Dictionary<string, AIModelTechnologyDefinition>(StringComparer.Ordinal);
        private readonly IAIModelSpecializationCatalog _specializations;
        private readonly AIResearchCatalog _researchCatalog;

        public IReadOnlyList<AIModelTechnologyDefinition> Definitions
        {
            get
            {
                lock (_lock)
                {
                    return Array.AsReadOnly(_definitions.Values
                        .OrderBy(definition => definition.Id, StringComparer.Ordinal)
                        .ToArray());
                }
            }
        }

        public AIModelTechnologyCatalog(
            IAIModelSpecializationCatalog specializations,
            AIResearchCatalog researchCatalog)
        {
            _specializations = specializations ??
                throw new ArgumentNullException(nameof(specializations));
            _researchCatalog = researchCatalog ??
                throw new ArgumentNullException(nameof(researchCatalog));
        }

        public AIModelTechnologyCatalog(
            IEnumerable<AIModelTechnologyDefinition> definitions,
            IAIModelSpecializationCatalog specializations,
            AIResearchCatalog researchCatalog)
            : this(specializations, researchCatalog)
        {
            if (definitions == null)
                throw new ArgumentNullException(nameof(definitions));

            AIModelTechnologyDefinition[] supplied = definitions.ToArray();
            if (supplied.Any(definition => definition == null))
                throw new ArgumentException(
                    "Technology catalog cannot contain null definitions.",
                    nameof(definitions));

            var staged = new Dictionary<string, AIModelTechnologyDefinition>(
                StringComparer.Ordinal);
            foreach (AIModelTechnologyDefinition definition in supplied)
            {
                if (!staged.TryAddCompat(definition.Id, definition))
                    throw new ArgumentException(
                        $"Duplicate technology ID '{definition.Id}'.",
                        nameof(definitions));
            }

            foreach (AIModelTechnologyDefinition definition in staged.Values)
            {
                if (!TryValidateDefinition(
                        definition,
                        staged,
                        out string error))
                {
                    throw new ArgumentException(error, nameof(definitions));
                }
            }

            if (HasDependencyCycle(staged, out string cycleError))
                throw new ArgumentException(cycleError, nameof(definitions));

            foreach (KeyValuePair<string, AIModelTechnologyDefinition> entry in staged)
                _definitions.Add(entry.Key, entry.Value);
        }

        public bool TryGetDefinition(
            string technologyId,
            out AIModelTechnologyDefinition definition)
        {
            if (string.IsNullOrWhiteSpace(technologyId))
            {
                definition = null;
                return false;
            }

            lock (_lock)
                return _definitions.TryGetValue(technologyId, out definition);
        }

        public bool IsKnownResearchPrerequisite(string researchNodeId)
        {
            return _researchCatalog.TryGetDefinition(researchNodeId, out _);
        }

        public bool IsKnownSpecialization(string specializationId)
        {
            return _specializations.TryGetSpecialization(specializationId, out _);
        }

        public IReadOnlyList<AIModelTechnologyDefinition> GetDefinitionsForSpecialization(
            string specializationId)
        {
            if (string.IsNullOrWhiteSpace(specializationId) ||
                !_specializations.TryGetSpecialization(specializationId, out _))
            {
                return Array.Empty<AIModelTechnologyDefinition>();
            }

            lock (_lock)
            {
                return Array.AsReadOnly(_definitions.Values
                    .Where(definition => definition.ApplicableSpecializationIds.Contains(
                        specializationId,
                        StringComparer.Ordinal))
                    .OrderBy(definition => definition.Id, StringComparer.Ordinal)
                    .ToArray());
            }
        }

        public bool TryRegister(
            AIModelTechnologyDefinition definition,
            out string error)
        {
            error = null;
            if (definition == null)
            {
                error = "Technology definition cannot be null.";
                return false;
            }

            lock (_lock)
            {
                if (_definitions.ContainsKey(definition.Id))
                {
                    error = $"Duplicate technology ID '{definition.Id}'.";
                    return false;
                }

                var candidateDefinitions = new Dictionary<string, AIModelTechnologyDefinition>(
                    _definitions,
                    StringComparer.Ordinal)
                {
                    [definition.Id] = definition
                };
                if (!TryValidateDefinition(definition, candidateDefinitions, out error))
                    return false;

                if (HasDependencyCycle(candidateDefinitions, out error))
                    return false;

                _definitions.Add(definition.Id, definition);
                return true;
            }
        }

        private bool TryValidateDefinition(
            AIModelTechnologyDefinition definition,
            IReadOnlyDictionary<string, AIModelTechnologyDefinition> candidates,
            out string error)
        {
            error = null;
            foreach (string specializationId in definition.ApplicableSpecializationIds)
            {
                if (!_specializations.TryGetSpecialization(specializationId, out _))
                {
                    error = $"Technology '{definition.Id}' references unknown specialization '{specializationId}'.";
                    return false;
                }
            }

            foreach (string researchNodeId in definition.RequiredResearchNodeIds)
            {
                if (!_researchCatalog.TryGetDefinition(researchNodeId, out _))
                {
                    error = $"Technology '{definition.Id}' references unknown research prerequisite '{researchNodeId}'.";
                    return false;
                }
            }

            foreach (AIModelTechnologyDependency dependency in definition.Dependencies)
            {
                if (!candidates.TryGetValue(
                        dependency.TechnologyId,
                        out AIModelTechnologyDefinition dependencyDefinition))
                {
                    error = $"Technology '{definition.Id}' references unknown technology dependency '{dependency.TechnologyId}'.";
                    return false;
                }
                if (string.Equals(definition.Id, dependency.TechnologyId, StringComparison.Ordinal))
                {
                    error = $"Technology '{definition.Id}' cannot depend on itself.";
                    return false;
                }
                if (dependency.MinimumDevelopmentLevel >
                    dependencyDefinition.MaximumDevelopmentLevel)
                {
                    error = $"Technology '{definition.Id}' requires level {dependency.MinimumDevelopmentLevel} " +
                        $"of '{dependency.TechnologyId}', whose maximum is {dependencyDefinition.MaximumDevelopmentLevel}.";
                    return false;
                }
                if (definition.ApplicableSpecializationIds.Any(specializationId =>
                        !dependencyDefinition.ApplicableSpecializationIds.Contains(
                            specializationId,
                            StringComparer.Ordinal)))
                {
                    error = $"Technology dependency '{dependency.TechnologyId}' does not apply to every specialization supported by '{definition.Id}'.";
                    return false;
                }
            }

            return true;
        }

        private static bool HasDependencyCycle(
            IReadOnlyDictionary<string, AIModelTechnologyDefinition> definitions,
            out string error)
        {
            var states = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (AIModelTechnologyDefinition definition in definitions.Values)
            {
                if (HasDependencyCycle(definition.Id, definitions, states))
                {
                    error = $"Technology dependency graph contains a cycle involving '{definition.Id}'.";
                    return true;
                }
            }

            error = null;
            return false;
        }

        private static bool HasDependencyCycle(
            string technologyId,
            IReadOnlyDictionary<string, AIModelTechnologyDefinition> definitions,
            IDictionary<string, int> states)
        {
            if (states.TryGetValue(technologyId, out int state))
                return state == 1;

            states[technologyId] = 1;
            foreach (AIModelTechnologyDependency dependency in
                definitions[technologyId].Dependencies)
            {
                if (HasDependencyCycle(dependency.TechnologyId, definitions, states))
                    return true;
            }

            states[technologyId] = 2;
            return false;
        }
    }
}
