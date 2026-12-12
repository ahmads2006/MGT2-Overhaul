namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIStudioRestorationStatus
    {
        Succeeded,
        MalformedPayload,
        IdentityMismatch,
        ProjectUnavailable,
        ProjectNotEligible,
        ModelUnavailable,
        VersionUnavailable,
        UnsupportedWorkflow,
        DuplicateIdentity,
        ManagerUnavailable
    }

    public sealed class AIStudioRestorationResult
    {
        public AIStudioRestorationStatus Status { get; }
        public bool Succeeded => Status == AIStudioRestorationStatus.Succeeded;
        public string Error { get; }

        private AIStudioRestorationResult(
            AIStudioRestorationStatus status,
            string error)
        {
            Status = status;
            Error = error;
        }

        internal static AIStudioRestorationResult Success()
        {
            return new AIStudioRestorationResult(
                AIStudioRestorationStatus.Succeeded,
                null);
        }

        internal static AIStudioRestorationResult Failure(
            AIStudioRestorationStatus status,
            string error)
        {
            return new AIStudioRestorationResult(status, error);
        }
    }
}
