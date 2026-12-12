namespace MGT2_OverhaulMod.Systems.AIModels
{
    public interface IAIModelComputeCapacityModifier
    {
        string Id { get; }
        decimal GetCapacityDelta(PlayerCompanyContextResult context);
    }
}
