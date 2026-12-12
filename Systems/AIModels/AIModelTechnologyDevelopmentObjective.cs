using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelTechnologyOperationKind
    {
        Acquire,
        Advance
    }

    public enum AIModelTechnologyObjectiveStatus
    {
        Active,
        Blocked,
        Completed,
        Cancelled,
        Invalidated
    }

    public sealed class AIModelTechnologyDevelopmentObjective
    {
        public string ObjectiveId { get; }
        public string ProjectId { get; }
        public string ModelId { get; }
        public string CampaignId { get; }
        public string OwnerCompanyId { get; }
        public string SpecializationId { get; }
        public int? SourceVersionNumber { get; }
        public string SourceVersionId { get; }
        public string TechnologyId { get; }
        public AIModelTechnologyOperationKind OperationKind { get; }
        public AIModelTechnologyState ExpectedStartingState { get; }
        public int TargetDevelopmentLevel { get; }
        public string ProgressionPolicyId { get; }
        public int ProgressionPolicyVersion { get; }
        public AIModelTechnologyObjectiveStatus Status { get; }
        public AIModelTechnologyObjectiveLifecycleReason LifecycleReason { get; }

        internal AIModelTechnologyDevelopmentObjective(
            string objectiveId,
            string projectId,
            string modelId,
            string campaignId,
            string ownerCompanyId,
            string specializationId,
            int? sourceVersionNumber,
            string sourceVersionId,
            string technologyId,
            AIModelTechnologyOperationKind operationKind,
            AIModelTechnologyState expectedStartingState,
            int targetDevelopmentLevel,
            string progressionPolicyId,
            int progressionPolicyVersion,
            AIModelTechnologyObjectiveStatus status,
            AIModelTechnologyObjectiveLifecycleReason lifecycleReason =
                AIModelTechnologyObjectiveLifecycleReason.None)
        {
            ObjectiveId = objectiveId;
            ProjectId = projectId;
            ModelId = modelId;
            CampaignId = campaignId;
            OwnerCompanyId = ownerCompanyId;
            SpecializationId = specializationId;
            SourceVersionNumber = sourceVersionNumber;
            SourceVersionId = sourceVersionId;
            TechnologyId = technologyId;
            OperationKind = operationKind;
            ExpectedStartingState = expectedStartingState;
            TargetDevelopmentLevel = targetDevelopmentLevel;
            ProgressionPolicyId = progressionPolicyId;
            ProgressionPolicyVersion = progressionPolicyVersion;
            Status = status;
            LifecycleReason = lifecycleReason;
        }

        internal AIModelTechnologyDevelopmentObjective WithStatus(
            AIModelTechnologyObjectiveStatus status,
            AIModelTechnologyObjectiveLifecycleReason lifecycleReason)
        {
            return new AIModelTechnologyDevelopmentObjective(
                ObjectiveId,
                ProjectId,
                ModelId,
                CampaignId,
                OwnerCompanyId,
                SpecializationId,
                SourceVersionNumber,
                SourceVersionId,
                TechnologyId,
                OperationKind,
                ExpectedStartingState,
                TargetDevelopmentLevel,
                ProgressionPolicyId,
                ProgressionPolicyVersion,
                status,
                lifecycleReason);
        }
    }
}
