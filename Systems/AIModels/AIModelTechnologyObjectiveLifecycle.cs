namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelTechnologyObjectiveLifecycleReason
    {
        None,
        ExplicitlyCancelled,
        PolicyUnavailable,
        UnsupportedPolicyVersion,
        BaselineUnavailable,
        ProjectClosed,
        ProjectIdentityChanged,
        ModelIdentityChanged,
        SourceVersionStale
    }
}
