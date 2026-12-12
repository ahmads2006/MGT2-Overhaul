namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelEvaluationStatus
    {
        EvaluatedPassed,
        EvaluatedFailed,
        AlreadyEvaluated,
        Released,
        InvalidProject,
        ContextUnavailable,
        OwnershipMismatch,
        InvalidTrainingRecord,
        InvalidSpecialization,
        InvalidSourceVersion,
        ReleaseConflict,
        InternalFailure
    }

    public sealed class AIModelEvaluationOutcome
    {
        public AIModelEvaluationStatus Status { get; }
        public ModelEvaluationResult Evaluation { get; }
        public AIModelVersion Version { get; }
        public string Error { get; }
        public bool Succeeded => Status == AIModelEvaluationStatus.EvaluatedPassed ||
            Status == AIModelEvaluationStatus.EvaluatedFailed ||
            Status == AIModelEvaluationStatus.AlreadyEvaluated ||
            Status == AIModelEvaluationStatus.Released;

        internal AIModelEvaluationOutcome(
            AIModelEvaluationStatus status,
            ModelEvaluationResult evaluation,
            AIModelVersion version,
            string error)
        {
            Status = status;
            Evaluation = evaluation;
            Version = version;
            Error = error;
        }
    }
}
