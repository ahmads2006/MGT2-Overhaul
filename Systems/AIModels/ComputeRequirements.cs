using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class ComputeRequirements
    {
        public decimal UnitsPerWeek { get; }

        public ComputeRequirements(decimal unitsPerWeek)
        {
            if (unitsPerWeek <= 0m)
                throw new ArgumentOutOfRangeException(nameof(unitsPerWeek), "Compute requirement must be positive.");

            UnitsPerWeek = unitsPerWeek;
        }
    }
}
