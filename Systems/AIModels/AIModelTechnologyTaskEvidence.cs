using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTechnologyTaskEvidence
    {
        public AIModelTechnologyTaskContribution Contribution { get; }
        public decimal CommittedWork { get; }
        public string ObjectiveId => Contribution.TechnologyDestination.ObjectiveId;
        public string TechnologyId => Contribution.TechnologyDestination.TechnologyId;

        private AIModelTechnologyTaskEvidence(
            AIModelTechnologyTaskContribution contribution,
            decimal committedWork)
        {
            Contribution = contribution;
            CommittedWork = committedWork;
        }

        public static bool TryCreateFromTechnologyContribution(
            AIModelTechnologyTaskContribution contribution,
            decimal committedWork,
            out AIModelTechnologyTaskEvidence evidence,
            out string error)
        {
            evidence = null;
            if (contribution == null)
            {
                error = "Technology contribution is required.";
                return false;
            }
            if (contribution.IsLegacyUnbound)
            {
                error = "Legacy unbound contributions cannot be used as technology task evidence.";
                return false;
            }
            if (committedWork <= 0m || committedWork > contribution.ContributionValue)
            {
                error = "Committed work must be positive and cannot exceed the contribution value.";
                return false;
            }

            evidence = new AIModelTechnologyTaskEvidence(contribution, committedWork);
            error = null;
            return true;
        }
    }
}

