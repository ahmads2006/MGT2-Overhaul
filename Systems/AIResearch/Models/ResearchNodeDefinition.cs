using System;
using System.Collections.Generic;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIResearch.Models
{
    public sealed class ResearchNodeDefinition
    {
        private readonly string[] _prerequisiteIds;
        private readonly int[] _vanillaPrerequisiteUnlockIds;
        private readonly string[] _unlockEffectIds;

        public string Id { get; }
        public string Name { get; }
        public AIResearchCategory Category { get; }
        public IReadOnlyList<string> PrerequisiteIds => Array.AsReadOnly(_prerequisiteIds);
        public IReadOnlyList<int> VanillaPrerequisiteUnlockIds => Array.AsReadOnly(_vanillaPrerequisiteUnlockIds);
        public decimal WorkCost { get; }
        public int MinimumDurationWeeks { get; }
        public ResearchDate? AvailableFrom { get; }
        public IReadOnlyList<string> UnlockEffectIds => Array.AsReadOnly(_unlockEffectIds);

        public ResearchNodeDefinition(
            string id,
            string name,
            AIResearchCategory category,
            IEnumerable<string> prerequisiteIds,
            IEnumerable<int> vanillaPrerequisiteUnlockIds,
            decimal workCost,
            int minimumDurationWeeks,
            ResearchDate? availableFrom,
            IEnumerable<string> unlockEffectIds)
        {
            Id = id;
            Name = name;
            Category = category;
            _prerequisiteIds = (prerequisiteIds ?? Enumerable.Empty<string>()).ToArray();
            _vanillaPrerequisiteUnlockIds = (vanillaPrerequisiteUnlockIds ?? Enumerable.Empty<int>()).ToArray();
            WorkCost = workCost;
            MinimumDurationWeeks = minimumDurationWeeks;
            AvailableFrom = availableFrom;
            _unlockEffectIds = (unlockEffectIds ?? Enumerable.Empty<string>()).ToArray();
        }
    }
}
