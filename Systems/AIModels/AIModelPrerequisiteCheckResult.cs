using System;
using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelPrerequisiteCheckResult
    {
        private readonly string[] _unmetResearchNodeIds;

        public bool IsEligible { get; }
        public bool ProviderAvailable { get; }
        public IReadOnlyList<string> UnmetResearchNodeIds =>
            Array.AsReadOnly(_unmetResearchNodeIds);

        internal AIModelPrerequisiteCheckResult(
            bool isEligible,
            bool providerAvailable,
            IEnumerable<string> unmetResearchNodeIds)
        {
            IsEligible = isEligible;
            ProviderAvailable = providerAvailable;
            _unmetResearchNodeIds = unmetResearchNodeIds == null
                ? Array.Empty<string>()
                : new List<string>(unmetResearchNodeIds).ToArray();
        }
    }
}
