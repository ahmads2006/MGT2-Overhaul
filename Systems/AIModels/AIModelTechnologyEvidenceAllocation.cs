using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTechnologyEvidenceAllocation
    {
        public Guid AllocationId { get; }
        public string ObjectiveId { get; }
        public Guid ContributionId { get; }
        public decimal AllocatedAmount { get; }
        public AIModelTrainingContribution Contribution { get; }

        internal AIModelTechnologyEvidenceAllocation(
            Guid allocationId,
            string objectiveId,
            AIModelTechnologyEvidence evidence,
            decimal allocatedAmount)
        {
            AllocationId = allocationId;
            ObjectiveId = objectiveId;
            ContributionId = evidence.Contribution.ContributionId;
            AllocatedAmount = allocatedAmount;
            Contribution = evidence.Contribution;
        }
    }
}
