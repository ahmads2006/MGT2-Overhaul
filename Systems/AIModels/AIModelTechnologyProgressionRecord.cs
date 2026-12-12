using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTechnologyProgressionRecord
    {
        private readonly ReadOnlyCollection<Guid> _allocationIds;
        private readonly ReadOnlyCollection<Guid> _contributionIds;

        public Guid OperationId { get; }
        public string ObjectiveId { get; }
        public string ProjectId { get; }
        public string ModelId { get; }
        public string CampaignId { get; }
        public string OwnerCompanyId { get; }
        public string SpecializationId { get; }
        public string TechnologyId { get; }
        public string SourceVersionId { get; }
        public AIModelTechnologyState PreviousState { get; }
        public AIModelTechnologyState ResultingState { get; }
        public IReadOnlyList<Guid> AllocationIds => _allocationIds;
        public IReadOnlyList<Guid> ContributionIds => _contributionIds;
        public string ProgressionPolicyId { get; }
        public int ProgressionPolicyVersion { get; }
        public AIModelGameDate OperationDate { get; }

        internal AIModelTechnologyProgressionRecord(
            Guid operationId,
            AIModelTechnologyDevelopmentObjective objective,
            AIModelTechnologyState previousState,
            AIModelTechnologyState resultingState,
            IEnumerable<AIModelTechnologyEvidenceAllocation> evidence,
            AIModelGameDate operationDate)
        {
            OperationId = operationId;
            ObjectiveId = objective.ObjectiveId;
            ProjectId = objective.ProjectId;
            ModelId = objective.ModelId;
            CampaignId = objective.CampaignId;
            OwnerCompanyId = objective.OwnerCompanyId;
            SpecializationId = objective.SpecializationId;
            TechnologyId = objective.TechnologyId;
            SourceVersionId = objective.SourceVersionId;
            PreviousState = previousState;
            ResultingState = resultingState;
            AIModelTechnologyEvidenceAllocation[] allocations = evidence
                .OrderBy(item => item.AllocationId)
                .ToArray();
            _allocationIds = Array.AsReadOnly(
                allocations.Select(item => item.AllocationId).ToArray());
            _contributionIds = Array.AsReadOnly(
                allocations.Select(item => item.ContributionId)
                    .Distinct()
                    .OrderBy(id => id)
                    .ToArray());
            ProgressionPolicyId = objective.ProgressionPolicyId;
            ProgressionPolicyVersion = objective.ProgressionPolicyVersion;
            OperationDate = operationDate;
        }
    }
}
