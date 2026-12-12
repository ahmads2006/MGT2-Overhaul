using System;
using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.Storefront.Models
{
    /// <summary>
    /// A single player-owned physical server unit installed at the group's data center.
    /// Bandwidth capacity is measured in Mbps; costs are in USD.
    /// </summary>
    public sealed class ServerInstance
    {
        // ------------------------------------------------------------------ //
        // Persisted properties
        // ------------------------------------------------------------------ //

        /// <summary>Stable unique identifier (UUID string).</summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>Hardware tier that determines baseline capacity and cost.</summary>
        public ServerTier Tier { get; set; } = ServerTier.RackUnit;

        /// <summary>The region this server primarily serves.</summary>
        public RegionalMarket AssignedRegion { get; set; } = RegionalMarket.Global;

        /// <summary>In-game year the server was purchased. Must be >= 1976.</summary>
        public int PurchaseYear { get; set; } = 1976;

        /// <summary>In-game month the server was purchased (1–12).</summary>
        public int PurchaseMonth { get; set; } = 1;

        /// <summary>One-time purchase cost in USD. Must be >= 0.</summary>
        public decimal PurchaseCost { get; set; } = 0m;

        /// <summary>Monthly power and maintenance cost in USD. Must be >= 0.</summary>
        public decimal MonthlyPowerAndMaintenanceCost { get; set; } = 0m;

        /// <summary>
        /// Maximum simultaneous bandwidth capacity in Mbps.
        /// Must be > 0.
        /// </summary>
        public float MaxConcurrentBandwidthCapacity { get; set; } = 0f;

        /// <summary>
        /// Hardware health factor in [0, 1].
        /// 1.0 = brand new; 0.0 = decommissioned / failed.
        /// Effective capacity = MaxConcurrentBandwidthCapacity * Health.
        /// </summary>
        public float Health { get; set; } = 1.0f;

        // ------------------------------------------------------------------ //
        // Derived helpers
        // ------------------------------------------------------------------ //

        /// <summary>Effective bandwidth in Mbps after applying <see cref="Health"/> degradation.</summary>
        public float EffectiveBandwidthMbps => MaxConcurrentBandwidthCapacity * Math.Max(0f, Health);

        // ------------------------------------------------------------------ //
        // Validation
        // ------------------------------------------------------------------ //

        /// <summary>Returns a list of human-readable validation errors; empty if valid.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            string ctx = $"ServerInstance({Id ?? "<null>"})";

            if (string.IsNullOrWhiteSpace(Id))
                errors.Add($"{ctx}: Id must not be null or empty.");

            if (PurchaseYear < 1976)
                errors.Add($"{ctx}: PurchaseYear must be >= 1976; got {PurchaseYear}.");

            if (PurchaseMonth < 1 || PurchaseMonth > 12)
                errors.Add($"{ctx}: PurchaseMonth must be in [1, 12]; got {PurchaseMonth}.");

            if (PurchaseCost < 0m)
                errors.Add($"{ctx}: PurchaseCost must be >= 0.");

            if (MonthlyPowerAndMaintenanceCost < 0m)
                errors.Add($"{ctx}: MonthlyPowerAndMaintenanceCost must be >= 0.");

            if (MaxConcurrentBandwidthCapacity <= 0f)
                errors.Add($"{ctx}: MaxConcurrentBandwidthCapacity must be > 0; got {MaxConcurrentBandwidthCapacity}.");

            if (Health < 0f || Health > 1f)
                errors.Add($"{ctx}: Health must be in [0, 1]; got {Health}.");

            return errors;
        }

        /// <inheritdoc />
        public override string ToString() =>
            $"ServerInstance(Id={Id}, Tier={Tier}, EffectiveMbps={EffectiveBandwidthMbps:F1}, Health={Health:F2})";
    }
}

