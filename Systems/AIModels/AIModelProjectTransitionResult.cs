namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelProjectTransitionStatus
    {
        Succeeded,
        InvalidTransition,
        InvalidEvaluation
    }

    public sealed class AIModelProjectTransitionResult
    {
        public AIModelProjectTransitionStatus Status { get; }
        public bool Succeeded => Status == AIModelProjectTransitionStatus.Succeeded;
        public AIModelTrainingProject Project { get; }
        public string Error { get; }

        private AIModelProjectTransitionResult(
            AIModelProjectTransitionStatus status,
            AIModelTrainingProject project,
            string error)
        {
            Status = status;
            Project = project;
            Error = error;
        }

        internal static AIModelProjectTransitionResult Success(AIModelTrainingProject project)
        {
            return new AIModelProjectTransitionResult(
                AIModelProjectTransitionStatus.Succeeded,
                project,
                null);
        }

        internal static AIModelProjectTransitionResult Failure(
            AIModelProjectTransitionStatus status,
            AIModelTrainingProject unchangedProject,
            string error)
        {
            return new AIModelProjectTransitionResult(status, unchangedProject, error);
        }
    }
}
