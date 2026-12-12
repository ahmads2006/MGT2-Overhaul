using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class TrainingResourceRequirements
    {
        public decimal RequiredWork { get; }
        public int MinimumWeeks { get; }

        public TrainingResourceRequirements(decimal requiredWork, int minimumWeeks)
        {
            if (requiredWork <= 0m)
                throw new ArgumentOutOfRangeException(nameof(requiredWork), "Required work must be positive.");
            if (minimumWeeks <= 0)
                throw new ArgumentOutOfRangeException(nameof(minimumWeeks), "Minimum training weeks must be positive.");

            RequiredWork = requiredWork;
            MinimumWeeks = minimumWeeks;
        }
    }
}
