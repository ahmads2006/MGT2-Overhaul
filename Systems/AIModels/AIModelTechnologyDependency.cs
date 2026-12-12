using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTechnologyDependency
    {
        public string TechnologyId { get; }
        public int MinimumDevelopmentLevel { get; }

        public AIModelTechnologyDependency(
            string technologyId,
            int minimumDevelopmentLevel = 1)
        {
            if (!AIModelCatalog.IsValidIdentifier(technologyId))
                throw new ArgumentException("Technology dependency ID must be valid.", nameof(technologyId));
            if (minimumDevelopmentLevel <= 0)
                throw new ArgumentOutOfRangeException(nameof(minimumDevelopmentLevel));

            TechnologyId = technologyId;
            MinimumDevelopmentLevel = minimumDevelopmentLevel;
        }
    }
}
