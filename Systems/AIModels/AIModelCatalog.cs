using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MGT2_OverhaulMod.Systems.AIResearch;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelCatalog : IAIModelSpecializationCatalog
    {
        private static readonly Regex StableIdentifierPattern = new Regex(
            @"^[a-z0-9]+(?:[._-][a-z0-9]+)*$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private readonly object _lock = new object();
        private readonly Dictionary<string, AIModelDefinition> _definitions =
            new Dictionary<string, AIModelDefinition>(StringComparer.Ordinal);
        private readonly AIResearchCatalog _researchCatalog;

        public IReadOnlyList<AIModelDefinition> Definitions
        {
            get
            {
                lock (_lock)
                    return Array.AsReadOnly(_definitions.Values
                        .OrderBy(definition => definition.Id, StringComparer.Ordinal)
                        .ToArray());
            }
        }

        public IReadOnlyList<IAIModelSpecialization> Specializations
        {
            get
            {
                lock (_lock)
                    return Array.AsReadOnly(_definitions.Values
                        .OrderBy(definition => definition.Id, StringComparer.Ordinal)
                        .Cast<IAIModelSpecialization>()
                        .ToArray());
            }
        }

        public AIModelCatalog(AIResearchCatalog researchCatalog)
        {
            _researchCatalog = researchCatalog ??
                throw new ArgumentNullException(nameof(researchCatalog));
        }

        public AIModelCatalog(
            IEnumerable<AIModelDefinition> definitions,
            AIResearchCatalog researchCatalog)
            : this(researchCatalog)
        {
            if (definitions == null)
                throw new ArgumentNullException(nameof(definitions));

            AIModelDefinition[] supplied = definitions.ToArray();
            if (supplied.Length == 0)
                throw new ArgumentException("Model catalog must contain at least one definition.", nameof(definitions));

            foreach (AIModelDefinition definition in supplied)
            {
                if (!TryRegister(definition, out string error))
                    throw new ArgumentException(error, nameof(definitions));
            }
        }

        public bool TryGetDefinition(string typeId, out AIModelDefinition definition)
        {
            if (string.IsNullOrWhiteSpace(typeId))
            {
                definition = null;
                return false;
            }

            lock (_lock)
                return _definitions.TryGetValue(typeId, out definition);
        }

        public bool TryGetSpecialization(
            string specializationId,
            out IAIModelSpecialization specialization)
        {
            bool found = TryGetDefinition(specializationId, out AIModelDefinition definition);
            specialization = definition;
            return found;
        }

        public bool TryRegister(IAIModelSpecialization specialization, out string error)
        {
            error = null;
            if (specialization == null)
            {
                error = "Specialization definition cannot be null.";
                return false;
            }

            AIModelDefinition snapshot;
            try
            {
                snapshot = AIModelDefinition.Snapshot(specialization);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is ArgumentNullException)
            {
                error = $"Specialization definition is invalid: {ex.Message}";
                return false;
            }

            List<string> errors = Validate(snapshot, _researchCatalog);
            if (errors.Count != 0)
            {
                error = string.Join(Environment.NewLine, errors);
                return false;
            }

            lock (_lock)
            {
                if (_definitions.ContainsKey(snapshot.Id))
                {
                    error = $"Duplicate specialization ID '{snapshot.Id}'.";
                    return false;
                }

                _definitions.Add(snapshot.Id, snapshot);
            }

            return true;
        }

        public static bool IsValidIdentifier(string value)
        {
            return !string.IsNullOrWhiteSpace(value) &&
                StableIdentifierPattern.IsMatch(value);
        }

        public static AIModelCatalog CreateDefault(AIResearchCatalog researchCatalog)
        {
            if (researchCatalog == null)
                throw new ArgumentNullException(nameof(researchCatalog));

            var catalog = new AIModelCatalog(researchCatalog);
            string[] prerequisites = { "ai.foundation.computation" };
            foreach (AIModelDefinition definition in CreateInitialDefinitions(prerequisites))
            {
                if (!catalog.TryRegister(definition, out string error))
                    throw new InvalidOperationException(error);
            }

            return catalog;
        }

        /// <summary>
        /// Provides provisional configurable baseline requirements and neutral unit skill weights,
        /// not final balance values.
        /// Animation uses the verified game-design skill as a temporary proxy because no dedicated
        /// animation skill field has been confirmed in the supported game assembly.
        /// </summary>
        public static IReadOnlyList<AIModelDefinition> CreateInitialDefinitions(
            IEnumerable<string> requiredResearchNodeIds)
        {
            if (requiredResearchNodeIds == null)
                throw new ArgumentNullException(nameof(requiredResearchNodeIds));

            string[] prerequisites = requiredResearchNodeIds.ToArray();
            var training = new TrainingResourceRequirements(1m, 1);
            var compute = new ComputeRequirements(1m);
            const string evaluationSchema = "ai-model.evaluation.v1";
            AIModelEvaluationCriterionDefinition[] criteria =
            {
                new AIModelEvaluationCriterionDefinition(
                    AIModelContributionSkillMetricProvider.ContributionSkillScoreMetric,
                    1m,
                    50m)
            };

            return Array.AsReadOnly(new[]
            {
                CreateInitialDefinition(
                    AIModelType.All[0], prerequisites, AIModelSkillIds.Graphics,
                    "ai_model.description.graphics", training, compute, evaluationSchema, criteria,
                    "ai-application.graphics"),
                CreateInitialDefinition(
                    AIModelType.All[1], prerequisites, AIModelSkillIds.Programming,
                    "ai_model.description.programming", training, compute, evaluationSchema, criteria,
                    "ai-application.programming"),
                CreateInitialDefinition(
                    AIModelType.All[2], prerequisites, AIModelSkillIds.Sound,
                    "ai_model.description.audio", training, compute, evaluationSchema, criteria,
                    "ai-application.audio"),
                CreateInitialDefinition(
                    AIModelType.All[3], prerequisites, AIModelSkillIds.GameDesign,
                    "ai_model.description.animation", training, compute, evaluationSchema, criteria,
                    "ai-application.animation"),
                CreateInitialDefinition(
                    AIModelType.All[4], prerequisites, AIModelSkillIds.GameTesting,
                    "ai_model.description.game_intelligence", training, compute, evaluationSchema, criteria,
                    "ai-application.game-intelligence")
            });
        }

        private static AIModelDefinition CreateInitialDefinition(
            AIModelType modelType,
            IEnumerable<string> prerequisites,
            string skillId,
            string descriptionKey,
            TrainingResourceRequirements training,
            ComputeRequirements compute,
            string evaluationSchema,
            IEnumerable<AIModelEvaluationCriterionDefinition> criteria,
            string applicationId)
        {
            return new AIModelDefinition(
                modelType,
                prerequisites,
                new[] { new KeyValuePair<string, decimal>(skillId, 1m) },
                training,
                compute,
                descriptionKey,
                evaluationSchema,
                criteria.Select(criterion => criterion.Id),
                new[] { applicationId },
                criteria);
        }

        private static List<string> Validate(
            AIModelDefinition definition,
            AIResearchCatalog researchCatalog)
        {
            var errors = new List<string>();
            string typeId = definition?.Id;
            if (definition == null)
            {
                errors.Add("Model catalog contains a null definition.");
                return errors;
            }

            if (!IsValidIdentifier(typeId))
                errors.Add($"Specialization ID '{typeId}' is invalid.");
            if (!IsValidIdentifier(definition.DisplayNameKey))
                errors.Add($"Specialization '{typeId}' has an invalid display localization key.");
            if (!IsValidIdentifier(definition.DescriptionKey))
                errors.Add($"Specialization '{typeId}' has an invalid description localization key.");

            var seenPrerequisites = new HashSet<string>(StringComparer.Ordinal);
            foreach (string prerequisiteId in definition.RequiredResearchNodeIds)
            {
                if (!IsValidIdentifier(prerequisiteId))
                {
                    errors.Add($"Specialization '{typeId}' contains an invalid research prerequisite ID.");
                    continue;
                }

                if (!seenPrerequisites.Add(prerequisiteId))
                    errors.Add($"Specialization '{typeId}' contains duplicate research prerequisite '{prerequisiteId}'.");
                else if (!researchCatalog.TryGetDefinition(prerequisiteId, out _))
                    errors.Add($"Specialization '{typeId}' references unknown research node '{prerequisiteId}'.");
            }

            if (definition.RelevantEmployeeSkillWeights.Count == 0)
                errors.Add($"Specialization '{typeId}' must define at least one relevant employee skill.");
            foreach (KeyValuePair<string, decimal> skill in definition.RelevantEmployeeSkillWeights)
            {
                if (!AIModelSkillIds.IsSupported(skill.Key))
                    errors.Add($"Specialization '{typeId}' references unsupported employee skill '{skill.Key}'.");
                if (skill.Value <= 0m || skill.Value > 1m)
                    errors.Add($"Specialization '{typeId}' has an invalid weight for employee skill '{skill.Key}'.");
            }

            if (definition.TrainingRequirements == null ||
                definition.TrainingRequirements.RequiredWork <= 0m ||
                definition.TrainingRequirements.MinimumWeeks <= 0)
                errors.Add($"Specialization '{typeId}' must define positive training requirements.");
            if (definition.ComputeRequirements == null ||
                definition.ComputeRequirements.UnitsPerWeek <= 0m)
                errors.Add($"Specialization '{typeId}' must define positive compute requirements.");
            if (!IsValidIdentifier(definition.EvaluationSchemaId))
                errors.Add($"Specialization '{typeId}' must define a valid evaluation schema ID.");

            ValidateIdentifiers(
                typeId,
                definition.EvaluationCriteriaIds,
                "evaluation criteria",
                errors,
                requireAtLeastOne: true);
            if (definition.EvaluationCriteria.Count != definition.EvaluationCriteriaIds.Count)
                errors.Add($"Specialization '{typeId}' contains an invalid evaluation criterion.");
            var seenCriteria = new HashSet<string>(StringComparer.Ordinal);
            foreach (AIModelEvaluationCriterionDefinition criterion in definition.EvaluationCriteria)
            {
                if (criterion == null ||
                    !IsValidIdentifier(criterion.Id) ||
                    criterion.Weight <= 0m ||
                    criterion.MinimumScore < 0m ||
                    !seenCriteria.Add(criterion.Id))
                {
                    errors.Add($"Specialization '{typeId}' contains an invalid or duplicate evaluation criterion.");
                }
            }
            ValidateIdentifiers(
                typeId,
                definition.FutureApplicationIds,
                "future application",
                errors,
                requireAtLeastOne: true);

            return errors;
        }

        private static void ValidateIdentifiers(
            string specializationId,
            IEnumerable<string> identifiers,
            string label,
            ICollection<string> errors,
            bool requireAtLeastOne)
        {
            string[] values = identifiers.ToArray();
            if (requireAtLeastOne && values.Length == 0)
                errors.Add($"Specialization '{specializationId}' must define at least one {label}.");

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string value in values)
            {
                if (!IsValidIdentifier(value))
                {
                    errors.Add($"Specialization '{specializationId}' contains an invalid {label} ID '{value}'.");
                    continue;
                }

                if (!seen.Add(value))
                    errors.Add($"Specialization '{specializationId}' contains duplicate {label} ID '{value}'.");
            }
        }
    }
}
