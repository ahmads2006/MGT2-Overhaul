namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelProjectTechnologyResult
    {
        public AIModelProjectTechnologyStatus Status { get; }
        public bool Succeeded => Status == AIModelProjectTechnologyStatus.Succeeded;
        public AIModelProjectTechnologyState State { get; }
        public AIModelTechnologyDevelopmentObjective Objective { get; }
        public AIModelTechnologyEvidenceAllocation Allocation { get; }
        public AIModelTechnologyProgressionRecord ProgressionRecord { get; }
        public AIModelTechnologyObjectiveLifecycleReason LifecycleReason { get; }
        public string Error { get; }

        internal AIModelProjectTechnologyResult(
            AIModelProjectTechnologyStatus status,
            AIModelProjectTechnologyState state,
            AIModelTechnologyDevelopmentObjective objective,
            AIModelTechnologyEvidenceAllocation allocation,
            AIModelTechnologyProgressionRecord progressionRecord,
            string error,
            AIModelTechnologyObjectiveLifecycleReason lifecycleReason =
                AIModelTechnologyObjectiveLifecycleReason.None)
        {
            Status = status;
            State = state;
            Objective = objective;
            Allocation = allocation;
            ProgressionRecord = progressionRecord;
            Error = error;
            LifecycleReason = lifecycleReason;
        }
    }
}
