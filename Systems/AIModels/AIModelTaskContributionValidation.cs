using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelTaskContributionValidationStatus
    {
        Accepted,
        UnknownRoom,
        NonAiRoom,
        EmployeeRoomMismatch,
        MissingActiveTask,
        PausedTask,
        CompletedTask,
        InvalidatedTask,
        TaskIdMismatch,
        TaskRevisionMismatch,
        DestinationTypeMismatch,
        DestinationIdentityMismatch,
        OwnershipMismatch,
        CampaignUnavailable,
        DuplicateSourceEvent,
        DuplicateContributionId,
        InvalidContributionValue,
        InvalidSkills,
        LegacyUnboundRejected,
        InternalFailure
    }

    public sealed class AIModelTaskContributionValidationResult
    {
        public AIModelTaskContributionValidationStatus Status { get; }
        public string Message { get; }
        public AIModelTaskContribution Contribution { get; }
        public AIModelContributionSettlement Settlement { get; }
        public bool IsAccepted => Status == AIModelTaskContributionValidationStatus.Accepted;

        internal AIModelTaskContributionValidationResult(
            AIModelTaskContributionValidationStatus status,
            string message,
            AIModelTaskContribution contribution = null,
            AIModelContributionSettlement settlement = null)
        {
            Status = status;
            Message = message;
            Contribution = contribution;
            Settlement = settlement;
        }

        public static AIModelTaskContributionValidationResult Accepted(
            AIModelTaskContribution contribution,
            AIModelContributionSettlement settlement)
        {
            if (contribution == null)
                throw new ArgumentNullException(nameof(contribution));
            if (settlement == null)
                throw new ArgumentNullException(nameof(settlement));

            return new AIModelTaskContributionValidationResult(
                AIModelTaskContributionValidationStatus.Accepted,
                "Task contribution accepted.",
                contribution,
                settlement);
        }

        public static AIModelTaskContributionValidationResult Reject(
            AIModelTaskContributionValidationStatus status,
            string message,
            AIModelTaskContribution contribution = null)
        {
            return new AIModelTaskContributionValidationResult(status, message, contribution);
        }
    }
}

