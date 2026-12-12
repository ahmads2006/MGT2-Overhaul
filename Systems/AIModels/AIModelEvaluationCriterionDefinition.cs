using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelEvaluationCriterionDefinition
    {
        public string Id { get; }
        public decimal Weight { get; }
        public decimal MinimumScore { get; }

        public AIModelEvaluationCriterionDefinition(
            string id,
            decimal weight,
            decimal minimumScore)
        {
            if (!AIModelCatalog.IsValidIdentifier(id))
                throw new ArgumentException("Evaluation criterion ID must be valid.", nameof(id));
            if (weight <= 0m)
                throw new ArgumentOutOfRangeException(nameof(weight));
            if (minimumScore < 0m)
                throw new ArgumentOutOfRangeException(nameof(minimumScore));

            Id = id;
            Weight = weight;
            MinimumScore = minimumScore;
        }
    }

    public sealed class AIModelEvaluationCriterionResult
    {
        public string CriterionId { get; }
        public decimal MetricValue { get; }
        public decimal Weight { get; }
        public decimal MinimumScore { get; }
        public bool Passed { get; }

        public AIModelEvaluationCriterionResult(
            string criterionId,
            decimal metricValue,
            decimal weight,
            decimal minimumScore)
        {
            if (!AIModelCatalog.IsValidIdentifier(criterionId))
                throw new ArgumentException("Evaluation criterion ID must be valid.", nameof(criterionId));
            if (metricValue < 0m)
                throw new ArgumentOutOfRangeException(nameof(metricValue));
            if (weight <= 0m)
                throw new ArgumentOutOfRangeException(nameof(weight));
            if (minimumScore < 0m)
                throw new ArgumentOutOfRangeException(nameof(minimumScore));

            CriterionId = criterionId;
            MetricValue = metricValue;
            Weight = weight;
            MinimumScore = minimumScore;
            Passed = metricValue >= minimumScore;
        }
    }
}
