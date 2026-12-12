namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTechnologyStateTransitionResult
    {
        public AIModelTechnologyStateTransitionStatus Status { get; }
        public bool Succeeded =>
            Status == AIModelTechnologyStateTransitionStatus.Succeeded;
        public AIModelTechnologyState OriginalState { get; }
        public AIModelTechnologyState State { get; }
        public string Error { get; }

        internal AIModelTechnologyStateTransitionResult(
            AIModelTechnologyStateTransitionStatus status,
            AIModelTechnologyState originalState,
            AIModelTechnologyState state,
            string error)
        {
            Status = status;
            OriginalState = originalState;
            State = state;
            Error = error;
        }
    }
}
