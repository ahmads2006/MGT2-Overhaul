using System;
using System.Collections.Generic;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelComputeCapacityService
    {
        private readonly IAIModelComputeCapacityModifier[] _modifiers;

        public AIModelComputeCapacityService(
            IEnumerable<IAIModelComputeCapacityModifier> modifiers = null)
        {
            _modifiers = (modifiers ?? Enumerable.Empty<IAIModelComputeCapacityModifier>())
                .OrderBy(modifier => modifier?.Id, StringComparer.Ordinal)
                .ToArray();

            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (IAIModelComputeCapacityModifier modifier in _modifiers)
            {
                if (modifier == null ||
                    !AIModelCatalog.IsValidIdentifier(modifier.Id) ||
                    !ids.Add(modifier.Id))
                {
                    throw new ArgumentException(
                        "Compute capacity modifiers must have unique, valid IDs.",
                        nameof(modifiers));
                }
            }
        }

        public bool TryCalculateCapacity(
            decimal baseCapacity,
            PlayerCompanyContextResult context,
            out decimal capacity,
            out string error)
        {
            capacity = 0m;
            error = null;
            if (baseCapacity <= 0m)
            {
                error = "Base compute capacity must be positive.";
                return false;
            }
            if (context == null || !context.IsAvailable ||
                !context.CampaignId.HasValue || context.CampaignId.Value == Guid.Empty ||
                !context.CompanyId.HasValue || context.CompanyId.Value <= 0)
            {
                error = "Player-company context is unavailable for compute allocation.";
                return false;
            }

            try
            {
                decimal total = baseCapacity;
                foreach (IAIModelComputeCapacityModifier modifier in _modifiers)
                    total = checked(total + modifier.GetCapacityDelta(context));
                if (total < 0m)
                {
                    error = "Compute capacity modifiers produce negative capacity.";
                    return false;
                }

                capacity = total;
                return true;
            }
            catch (Exception ex)
            {
                error = $"Compute capacity could not be calculated: {ex.Message}";
                return false;
            }
        }
    }
}
