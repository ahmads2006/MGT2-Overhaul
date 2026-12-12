namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelTechnologyStateTransitionStatus
    {
        Succeeded,
        UnknownTechnology,
        InvalidCurrentState,
        AlreadyAcquired,
        NotAcquired,
        BinaryTechnologyCannotDevelop,
        InvalidExpectedLevel,
        StaleExpectedLevel,
        MaximumLevelReached
    }
}
