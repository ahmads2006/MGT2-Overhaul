using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public enum AIModelTechnologyRequirementKind
    {
        ResearchNodeCompleted,
        TechnologyAcquired,
        TechnologyDevelopmentLevel
    }

    public sealed class AIModelTechnologyRequirement
    {
        public string Id { get; }
        public AIModelTechnologyRequirementKind Kind { get; }
        public string ReferenceId { get; }
        public int MinimumDevelopmentLevel { get; }

        public AIModelTechnologyRequirement(
            string id,
            AIModelTechnologyRequirementKind kind,
            string referenceId,
            int minimumDevelopmentLevel = 1)
        {
            if (!AIModelCatalog.IsValidIdentifier(id))
                throw new ArgumentException("Requirement ID must be valid.", nameof(id));
            if (!AIModelCatalog.IsValidIdentifier(referenceId))
                throw new ArgumentException("Requirement reference ID must be valid.", nameof(referenceId));
            if (minimumDevelopmentLevel <= 0)
                throw new ArgumentOutOfRangeException(nameof(minimumDevelopmentLevel));
            if ((kind == AIModelTechnologyRequirementKind.ResearchNodeCompleted ||
                 kind == AIModelTechnologyRequirementKind.TechnologyAcquired) &&
                minimumDevelopmentLevel != 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(minimumDevelopmentLevel),
                    "Research and acquisition requirements use canonical minimum level 1.");
            }

            Id = id;
            Kind = kind;
            ReferenceId = referenceId;
            MinimumDevelopmentLevel = minimumDevelopmentLevel;
        }
    }
}
