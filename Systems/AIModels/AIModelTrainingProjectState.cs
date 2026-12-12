namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelTrainingProjectState
    {
        Created,
        Prepared,
        Training,
        TrainingCompleted,
        EvaluatedPassed,
        EvaluationFailed,
        Released,
        Cancelled
    }
}
