namespace MGT2_OverhaulMod.Systems.AIModels
{
    public interface IAIResearchPrerequisiteProvider
    {
        bool IsAvailable { get; }
        AIResearchPrerequisiteStatus GetNodeStatus(string researchNodeId);
    }
}
