namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIStudioOperationStatus
    {
        Succeeded,
        InvalidInput,
        ContextUnavailable,
        IdentityMismatch,
        ProjectUnavailable,
        ProjectNotEligible,
        ModelUnavailable,
        VersionUnavailable,
        UnsupportedWorkflow,
        BindingMissing,
        DuplicateBinding,
        AssignmentConflict,
        AssignmentMissing,
        AssignmentUnchanged,
        AssignmentIdentityExhausted
    }

    public sealed class AIStudioOperationResult<T>
    {
        public AIStudioOperationStatus Status { get; }
        public bool Succeeded => Status == AIStudioOperationStatus.Succeeded;
        public T Value { get; }
        public string Error { get; }

        private AIStudioOperationResult(
            AIStudioOperationStatus status,
            T value,
            string error)
        {
            Status = status;
            Value = value;
            Error = error;
        }

        internal static AIStudioOperationResult<T> Success(T value)
        {
            return new AIStudioOperationResult<T>(
                AIStudioOperationStatus.Succeeded,
                value,
                null);
        }

        internal static AIStudioOperationResult<T> Failure(
            AIStudioOperationStatus status,
            string error)
        {
            return new AIStudioOperationResult<T>(status, default(T), error);
        }
    }
}
