using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTrainingEvidenceReceipt
    {
        internal Guid AuthorityEpoch { get; }
        internal long LedgerRevision { get; }
        internal AIModelTrainingContribution AcceptedContribution { get; }

        public Guid ContributionId { get; }
        public string CampaignId { get; }
        public string OwnerCompanyId { get; }
        public string ModelId { get; }
        public string TrainingProjectId { get; }
        public string SpecializationId { get; }
        public int? SourceVersionNumber { get; }
        public string SourceVersionId { get; }
        public decimal ConsumedWorkAmount { get; }

        internal AIModelTrainingEvidenceReceipt(
            Guid authorityEpoch,
            long ledgerRevision,
            AIModelTrainingContribution contribution,
            string sourceVersionId,
            decimal consumedWorkAmount)
        {
            AuthorityEpoch = authorityEpoch;
            LedgerRevision = ledgerRevision;
            AcceptedContribution = contribution ??
                throw new ArgumentNullException(nameof(contribution));
            ContributionId = contribution.ContributionId;
            CampaignId = contribution.CampaignId;
            OwnerCompanyId = contribution.OwnerCompanyId;
            ModelId = contribution.ModelId;
            TrainingProjectId = contribution.TrainingProjectId;
            SpecializationId = contribution.SpecializationId;
            SourceVersionNumber = contribution.SourceVersionNumber;
            SourceVersionId = sourceVersionId;
            ConsumedWorkAmount = consumedWorkAmount;
        }
    }
}
