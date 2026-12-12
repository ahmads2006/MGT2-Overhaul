using System;
using System.Collections.Generic;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelContributionSkillMetricProvider :
        IAIModelEvaluationMetricProvider
    {
        public const string ContributionSkillScoreMetric = "quality.score";

        public bool TryGetMetric(
            string criterionId,
            AIModel model,
            AIModelTrainingProject project,
            IReadOnlyList<AIModelConsumedContribution> contributions,
            out decimal metric,
            out string error)
        {
            metric = 0m;
            error = null;
            if (!string.Equals(
                    criterionId,
                    ContributionSkillScoreMetric,
                    StringComparison.Ordinal))
            {
                error = $"No metric provider is registered for criterion '{criterionId}'.";
                return false;
            }
            if (model == null || project == null || contributions == null)
            {
                error = "Evaluation inputs are incomplete.";
                return false;
            }

            try
            {
                decimal weightedTotal = 0m;
                decimal totalWork = 0m;
                foreach (AIModelConsumedContribution item in contributions)
                {
                    if (item?.Contribution == null ||
                        item.ConsumedWork <= 0m ||
                        item.ConsumedWork > item.Contribution.ContributionValue ||
                        !string.Equals(
                            item.Contribution.ModelId,
                            model.ModelId,
                            StringComparison.Ordinal) ||
                        !string.Equals(
                            item.Contribution.TrainingProjectId,
                            project.ProjectId,
                            StringComparison.Ordinal))
                    {
                        error = "Consumed training contribution is invalid or targets another project.";
                        return false;
                    }

                    weightedTotal = checked(
                        weightedTotal +
                        checked(item.Contribution.ContributionValue * item.ConsumedWork));
                    totalWork = checked(totalWork + item.ConsumedWork);
                }

                if (totalWork <= 0m)
                {
                    error = "No consumed contribution work is available for evaluation.";
                    return false;
                }
                metric = weightedTotal / totalWork;
                return true;
            }
            catch (OverflowException)
            {
                error = "Evaluation metric calculation exceeded its supported range.";
                return false;
            }
        }
    }
}
