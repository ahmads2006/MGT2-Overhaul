using System;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch.Models;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIResearchPrerequisiteAdapter : IAIResearchPrerequisiteProvider
    {
        private readonly IAIResearchService _research;

        public AIResearchPrerequisiteAdapter(IAIResearchService research)
        {
            _research = research;
        }

        public bool IsAvailable => _research != null;

        public AIResearchPrerequisiteStatus GetNodeStatus(string researchNodeId)
        {
            if (string.IsNullOrWhiteSpace(researchNodeId))
                return AIResearchPrerequisiteStatus.UnknownNode;

            if (_research == null)
                return AIResearchPrerequisiteStatus.Unavailable;

            try
            {
                if (_research.Definitions == null ||
                    !_research.Definitions.Any(definition =>
                        definition != null &&
                        string.Equals(definition.Id, researchNodeId, StringComparison.Ordinal)))
                {
                    return AIResearchPrerequisiteStatus.UnknownNode;
                }

                ResearchNodeState state = _research.GetNodeState(researchNodeId);
                if (state?.Definition == null ||
                    !string.Equals(state.Definition.Id, researchNodeId, StringComparison.Ordinal))
                {
                    return AIResearchPrerequisiteStatus.Unavailable;
                }

                return state.Status == ResearchNodeStatus.Completed
                    ? AIResearchPrerequisiteStatus.Completed
                    : AIResearchPrerequisiteStatus.NotCompleted;
            }
            catch
            {
                return AIResearchPrerequisiteStatus.Unavailable;
            }
        }
    }
}
