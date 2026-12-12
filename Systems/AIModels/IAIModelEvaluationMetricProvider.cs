using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public interface IAIModelEvaluationMetricProvider
    {
        bool TryGetMetric(
            string criterionId,
            AIModel model,
            AIModelTrainingProject project,
            IReadOnlyList<AIModelConsumedContribution> contributions,
            out decimal metric,
            out string error);
    }

    public sealed class AIModelConsumedContribution
    {
        public AIModelTrainingContribution Contribution { get; }
        public decimal ConsumedWork { get; }

        internal AIModelConsumedContribution(
            AIModelTrainingContribution contribution,
            decimal consumedWork)
        {
            Contribution = contribution;
            ConsumedWork = consumedWork;
        }
    }
}
