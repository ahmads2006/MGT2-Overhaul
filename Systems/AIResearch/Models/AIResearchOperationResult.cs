namespace MGT2_OverhaulMod.Systems.AIResearch.Models
{
    public enum AIResearchOperationStatus
    {
        Success,
        UnknownNode,
        AlreadyCompleted,
        ResearchAlreadyActive,
        NodeNotAvailable,
        NoActiveResearch,
        InvalidWorkAmount
    }

    public sealed class AIResearchOperationResult
    {
        public AIResearchOperationStatus Status { get; }
        public string Message { get; }
        public bool IsSuccess => Status == AIResearchOperationStatus.Success;

        private AIResearchOperationResult(AIResearchOperationStatus status, string message)
        {
            Status = status;
            Message = message ?? string.Empty;
        }

        public static AIResearchOperationResult Success(string message = "")
        {
            return new AIResearchOperationResult(AIResearchOperationStatus.Success, message);
        }

        public static AIResearchOperationResult Failure(AIResearchOperationStatus status, string message)
        {
            return new AIResearchOperationResult(status, message);
        }
    }
}
