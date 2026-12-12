using System;
using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.Storefront.Models
{
    /// <summary>
    /// A rented cloud-hosting contract providing committed bandwidth capacity
    /// and a defined monthly-transfer volume, with per-GB overage billing.
    /// Bandwidth in Mbps; monthly transfer in GB; costs in USD.
    /// </summary>
    public sealed class HostingContract
    {
        // ------------------------------------------------------------------ //
        // Persisted properties
        // ------------------------------------------------------------------ //

        /// <summary>Stable unique identifier (UUID string).</summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>The cloud provider tier for this contract.</summary>
        public HostingProviderTier ProviderTier { get; set; } = HostingProviderTier.BudgetCloud;

        /// <summary>The region covered by this hosting contract.</summary>
        public RegionalMarket Region { get; set; } = RegionalMarket.Global;

        /// <summary>Committed burst bandwidth in Mbps. Must be > 0.</summary>
        public float BandwidthCommitment { get; set; } = 0f;

        /// <summary>
        /// Included monthly data transfer allowance in GB.
        /// Must be >= 0.  Transfer beyond this threshold triggers overage billing.
        /// </summary>
        public float MonthlyTransferAllowanceGb { get; set; } = 0f;

        /// <summary>Fixed monthly fee in USD regardless of actual usage. Must be >= 0.</summary>
        public decimal BaseMonthlyFee { get; set; } = 0m;

        /// <summary>
        /// Per-GB overage cost in USD applied to transfer beyond
        /// <see cref="MonthlyTransferAllowanceGb"/>. Must be >= 0.
        /// </summary>
        public decimal OverageCostPerGigabyte { get; set; } = 0m;

        /// <summary>In-game year the contract started. Must be >= 1976.</summary>
        public int StartYear { get; set; } = 1976;

        /// <summary>In-game month the contract started (1–12).</summary>
        public int StartMonth { get; set; } = 1;

        /// <summary>Contract duration in in-game months. Must be >= 1.</summary>
        public int DurationMonths { get; set; } = 1;

        // ------------------------------------------------------------------ //
        // Derived helpers
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Calculates the overage fee for a given month's actual transfer volume.
        /// Returns 0 if <paramref name="actualTransferGb"/> is within allowance.
        /// </summary>
        public decimal CalculateOverageFee(float actualTransferGb)
        {
            float overage = actualTransferGb - MonthlyTransferAllowanceGb;
            if (overage <= 0f) return 0m;
            return (decimal)overage * OverageCostPerGigabyte;
        }

        // ------------------------------------------------------------------ //
        // Validation
        // ------------------------------------------------------------------ //

        /// <summary>Returns a list of human-readable validation errors; empty if valid.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            string ctx = $"HostingContract({Id ?? "<null>"})";

            if (string.IsNullOrWhiteSpace(Id))
                errors.Add($"{ctx}: Id must not be null or empty.");

            if (BandwidthCommitment <= 0f)
                errors.Add($"{ctx}: BandwidthCommitment must be > 0; got {BandwidthCommitment}.");

            if (MonthlyTransferAllowanceGb < 0f)
                errors.Add($"{ctx}: MonthlyTransferAllowanceGb must be >= 0; got {MonthlyTransferAllowanceGb}.");

            if (BaseMonthlyFee < 0m)
                errors.Add($"{ctx}: BaseMonthlyFee must be >= 0.");

            if (OverageCostPerGigabyte < 0m)
                errors.Add($"{ctx}: OverageCostPerGigabyte must be >= 0.");

            if (StartYear < 1976)
                errors.Add($"{ctx}: StartYear must be >= 1976; got {StartYear}.");

            if (StartMonth < 1 || StartMonth > 12)
                errors.Add($"{ctx}: StartMonth must be in [1, 12]; got {StartMonth}.");

            if (DurationMonths < 1)
                errors.Add($"{ctx}: DurationMonths must be >= 1; got {DurationMonths}.");

            return errors;
        }

        /// <inheritdoc />
        public override string ToString() =>
            $"HostingContract(Id={Id}, Provider={ProviderTier}, BandwidthMbps={BandwidthCommitment}, AllowanceGb={MonthlyTransferAllowanceGb})";
    }
}

