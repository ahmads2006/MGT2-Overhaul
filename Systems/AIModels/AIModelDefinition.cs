using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelDefinition : IAIModelSpecialization
    {
        private readonly string[] _requiredResearchNodeIds;
        private readonly string[] _evaluationCriteriaIds;
        private readonly AIModelEvaluationCriterionDefinition[] _evaluationCriteria;
        private readonly string[] _futureApplicationIds;
        private readonly ReadOnlyDictionary<string, decimal> _skillWeights;

        public AIModelType ModelType { get; }
        public string TypeId => ModelType.Id;
        public string Id => TypeId;
        public string DisplayNameKey => ModelType.DisplayNameKey;
        public string DescriptionKey { get; }
        public IReadOnlyList<string> RequiredResearchNodeIds =>
            Array.AsReadOnly(_requiredResearchNodeIds);
        public IReadOnlyDictionary<string, decimal> RelevantEmployeeSkillWeights => _skillWeights;
        public TrainingResourceRequirements TrainingRequirements { get; }
        public ComputeRequirements ComputeRequirements { get; }
        public string EvaluationSchemaId { get; }
        public IReadOnlyList<string> EvaluationCriteriaIds =>
            Array.AsReadOnly(_evaluationCriteriaIds);
        public IReadOnlyList<AIModelEvaluationCriterionDefinition> EvaluationCriteria =>
            Array.AsReadOnly(_evaluationCriteria);
        public IReadOnlyList<string> FutureApplicationIds =>
            Array.AsReadOnly(_futureApplicationIds);

        public IReadOnlyList<string> AllowedEvaluationMetricIds => EvaluationCriteriaIds;

        public AIModelDefinition(
            AIModelType modelType,
            IEnumerable<string> requiredResearchNodeIds,
            IEnumerable<string> allowedEvaluationMetricIds = null)
            : this(
                modelType,
                requiredResearchNodeIds,
                null,
                null,
                null,
                null,
                null,
                allowedEvaluationMetricIds,
                null)
        {
        }

        public AIModelDefinition(
            AIModelType modelType,
            IEnumerable<string> requiredResearchNodeIds,
            IEnumerable<KeyValuePair<string, decimal>> relevantEmployeeSkillWeights,
            TrainingResourceRequirements trainingRequirements,
            ComputeRequirements computeRequirements,
            string descriptionKey,
            string evaluationSchemaId,
            IEnumerable<string> evaluationCriteriaIds,
            IEnumerable<string> futureApplicationIds,
            IEnumerable<AIModelEvaluationCriterionDefinition> evaluationCriteria = null)
        {
            ModelType = modelType ?? throw new ArgumentNullException(nameof(modelType));
            _requiredResearchNodeIds = (requiredResearchNodeIds ??
                Enumerable.Empty<string>()).ToArray();
            string[] suppliedCriterionIds = (evaluationCriteriaIds ??
                Enumerable.Empty<string>()).ToArray();
            _evaluationCriteria = evaluationCriteria != null
                ? evaluationCriteria.ToArray()
                : suppliedCriterionIds
                    .Where(AIModelCatalog.IsValidIdentifier)
                    .Select(id => new AIModelEvaluationCriterionDefinition(id, 1m, 50m))
                    .ToArray();
            _evaluationCriteriaIds = evaluationCriteria != null
                ? _evaluationCriteria
                    .Where(criterion => criterion != null)
                    .Select(criterion => criterion.Id)
                    .ToArray()
                : suppliedCriterionIds;
            _futureApplicationIds = (futureApplicationIds ??
                Enumerable.Empty<string>()).ToArray();

            var weights = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, decimal> weight in
                relevantEmployeeSkillWeights ?? Enumerable.Empty<KeyValuePair<string, decimal>>())
            {
                if (weights.ContainsKey(weight.Key))
                    throw new ArgumentException($"Duplicate employee skill '{weight.Key}'.", nameof(relevantEmployeeSkillWeights));
                weights.Add(weight.Key, weight.Value);
            }

            _skillWeights = new ReadOnlyDictionary<string, decimal>(weights);
            TrainingRequirements = trainingRequirements;
            ComputeRequirements = computeRequirements;
            DescriptionKey = descriptionKey;
            EvaluationSchemaId = evaluationSchemaId;
        }

        internal static AIModelDefinition Snapshot(IAIModelSpecialization specialization)
        {
            if (specialization == null)
                throw new ArgumentNullException(nameof(specialization));

            return new AIModelDefinition(
                AIModelType.Create(specialization.Id, specialization.DisplayNameKey),
                specialization.RequiredResearchNodeIds,
                specialization.RelevantEmployeeSkillWeights,
                specialization.TrainingRequirements,
                specialization.ComputeRequirements,
                specialization.DescriptionKey,
                specialization.EvaluationSchemaId,
                specialization.EvaluationCriteriaIds,
                specialization.FutureApplicationIds,
                specialization is AIModelDefinition definition
                    ? definition.EvaluationCriteria
                    : specialization.EvaluationCriteriaIds.Select(id =>
                        new AIModelEvaluationCriterionDefinition(id, 1m, 50m)));
        }
    }
}
