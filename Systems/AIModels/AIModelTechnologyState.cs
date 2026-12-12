using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelTechnologyState
    {
        public bool IsAcquired { get; }
        public int DevelopmentLevel { get; }

        public AIModelTechnologyState(bool isAcquired, int developmentLevel)
        {
            if (developmentLevel < 0)
                throw new ArgumentOutOfRangeException(nameof(developmentLevel));
            if (!isAcquired && developmentLevel != 0)
                throw new ArgumentException(
                    "Unacquired technology cannot have a development level.",
                    nameof(developmentLevel));
            if (isAcquired && developmentLevel == 0)
                throw new ArgumentException(
                    "Acquired technology must have a positive development level.",
                    nameof(developmentLevel));

            IsAcquired = isAcquired;
            DevelopmentLevel = developmentLevel;
        }

        public AIModelTechnologyState(
            AIModelTechnologyDefinition definition,
            bool isAcquired,
            int developmentLevel)
            : this(isAcquired, developmentLevel)
        {
            if (definition == null)
                throw new ArgumentNullException(nameof(definition));
            if (!IsValidFor(definition))
                throw new ArgumentException(
                    $"State is invalid for technology '{definition.Id}'.",
                    nameof(developmentLevel));
        }

        public bool IsValidFor(AIModelTechnologyDefinition definition)
        {
            if (definition == null)
                return false;
            if (!IsAcquired)
                return DevelopmentLevel == 0;
            if (DevelopmentLevel < 1 ||
                DevelopmentLevel > definition.MaximumDevelopmentLevel)
                return false;
            return definition.ProgressionType == AIModelTechnologyProgressionType.Progressive ||
                DevelopmentLevel == 1;
        }
    }
}
