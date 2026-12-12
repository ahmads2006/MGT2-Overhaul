using System.Collections.Generic;
using MGT2_OverhaulMod.Systems.AIResearch.Models;

namespace MGT2_OverhaulMod.Systems.AIResearch
{
    public interface IAIResearchService
    {
        IReadOnlyList<ResearchNodeDefinition> Definitions { get; }
        IReadOnlyList<ResearchNodeState> GetNodeStates();
        ResearchNodeState GetNodeState(string nodeId);
        AIResearchOperationResult ApplyResearchWork(string nodeId, decimal workAmount, int departmentId);
        IReadOnlyCollection<string> GetCompletedUnlockEffectIds();
    }
}
