using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTechnologyEvidence
    {
        public AIModelTrainingContribution Contribution { get; }
        public decimal ConsumedWorkAvailable { get; }

        private AIModelTechnologyEvidence(
            AIModelTrainingContribution contribution,
            decimal consumedWorkAvailable)
        {
            Contribution = contribution;
            ConsumedWorkAvailable = consumedWorkAvailable;
        }

        internal static bool TryCreateFromConsumedContribution(
            AIModelTrainingContribution contribution,
            decimal consumedWorkAvailable,
            out AIModelTechnologyEvidence evidence,
            out string error)
        {
            evidence = null;
            if (contribution == null)
            {
                error = "Accepted contribution evidence is required.";
                return false;
            }
            if (consumedWorkAvailable <= 0m ||
                consumedWorkAvailable > contribution.ContributionValue)
            {
                error = "Consumed evidence must be positive and cannot exceed its accepted contribution.";
                return false;
            }

            evidence = new AIModelTechnologyEvidence(contribution, consumedWorkAvailable);
            error = null;
            return true;
        }
    }
}
