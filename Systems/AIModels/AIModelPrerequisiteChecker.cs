using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelPrerequisiteChecker
    {
        private readonly IAIResearchPrerequisiteProvider _provider;

        public AIModelPrerequisiteChecker(IAIResearchPrerequisiteProvider provider)
        {
            _provider = provider;
        }

        public AIModelPrerequisiteCheckResult Check(AIModelDefinition definition)
        {
            return CheckSpecialization(definition);
        }

        public AIModelPrerequisiteCheckResult CheckSpecialization(IAIModelSpecialization definition)
        {
            if (definition == null)
                return new AIModelPrerequisiteCheckResult(false, _provider?.IsAvailable == true, null);

            bool providerAvailable = _provider?.IsAvailable == true;
            var unmet = new List<string>();
            foreach (string nodeId in definition.RequiredResearchNodeIds)
            {
                if (!providerAvailable ||
                    _provider.GetNodeStatus(nodeId) != AIResearchPrerequisiteStatus.Completed)
                {
                    unmet.Add(nodeId);
                }
            }

            return new AIModelPrerequisiteCheckResult(
                providerAvailable && unmet.Count == 0,
                providerAvailable,
                unmet);
        }
    }
}
