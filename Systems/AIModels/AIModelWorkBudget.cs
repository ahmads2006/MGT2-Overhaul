using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelWorkBudgetEntry
    {
        public Guid ContributionId { get; }
        public string CampaignId { get; }
        public string OwnerCompanyId { get; }
        public string ModelId { get; }
        public string TrainingProjectId { get; }
        public string SpecializationId { get; }
        public int? SourceVersionNumber { get; }
        public string SourceVersionId { get; }
        public decimal ContributionValue { get; }
        public decimal AvailableWork { get; }
        public decimal ReservedWork { get; }
        public decimal ConsumedTrainingWork { get; }

        internal AIModelWorkBudgetEntry(
            AIModelTrainingContribution contribution,
            string sourceVersionId,
            decimal availableWork,
            decimal reservedWork,
            decimal consumedTrainingWork)
        {
            if (contribution == null)
                throw new ArgumentNullException(nameof(contribution));
            if (availableWork < 0m ||
                reservedWork < 0m ||
                consumedTrainingWork < 0m ||
                checked(availableWork + reservedWork + consumedTrainingWork) !=
                    contribution.ContributionValue)
                throw new ArgumentOutOfRangeException(
                    nameof(availableWork),
                    "Available, reserved, and consumed work must exactly reconcile to the accepted contribution value.");

            ContributionId = contribution.ContributionId;
            CampaignId = contribution.CampaignId;
            OwnerCompanyId = contribution.OwnerCompanyId;
            ModelId = contribution.ModelId;
            TrainingProjectId = contribution.TrainingProjectId;
            SpecializationId = contribution.SpecializationId;
            SourceVersionNumber = contribution.SourceVersionNumber;
            SourceVersionId = sourceVersionId;
            ContributionValue = contribution.ContributionValue;
            AvailableWork = availableWork;
            ReservedWork = reservedWork;
            ConsumedTrainingWork = consumedTrainingWork;
        }
    }

    public sealed class AIModelWorkBudgetSnapshot
    {
        private readonly ReadOnlyCollection<AIModelWorkBudgetEntry> _entries;

        public AIModelTrainingWeekIdentity WeekIdentity { get; }
        public long ConsumptionLedgerRevision { get; }
        public long AllocationLedgerRevision { get; }
        public IReadOnlyList<AIModelWorkBudgetEntry> Entries => _entries;

        internal AIModelWorkBudgetSnapshot(
            AIModelTrainingWeekIdentity weekIdentity,
            long consumptionLedgerRevision,
            long allocationLedgerRevision,
            IEnumerable<AIModelWorkBudgetEntry> entries)
        {
            if (consumptionLedgerRevision < 0)
                throw new ArgumentOutOfRangeException(nameof(consumptionLedgerRevision));
            if (allocationLedgerRevision < 0)
                throw new ArgumentOutOfRangeException(nameof(allocationLedgerRevision));

            WeekIdentity = weekIdentity;
            ConsumptionLedgerRevision = consumptionLedgerRevision;
            AllocationLedgerRevision = allocationLedgerRevision;
            _entries = Array.AsReadOnly((entries ??
                throw new ArgumentNullException(nameof(entries)))
                .OrderBy(entry => entry.ContributionId)
                .ToArray());
            if (_entries.Select(entry => entry.ContributionId).Distinct().Count() !=
                _entries.Count)
                throw new ArgumentException(
                    "Work budget cannot contain duplicate contribution IDs.",
                    nameof(entries));
        }
    }
}
