using System;
using System.Collections.Generic;
using System.Linq;

namespace MGT2_OverhaulMod.Systems.Storefront.Models
{
    /// <summary>
    /// Aggregates the server infrastructure owned by a <see cref="StorefrontGroup"/>.
    /// A group has exactly one ServerInfrastructure, which may contain any mix of
    /// owned physical servers and active cloud-hosting contracts.
    ///
    /// Bandwidth is measured in Mbps; monthly data transfer in GB.
    /// </summary>
    public sealed class ServerInfrastructure
    {
        // ------------------------------------------------------------------ //
        // Persisted properties
        // ------------------------------------------------------------------ //

        /// <summary>Stable unique identifier (UUID string).</summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>The <see cref="StorefrontGroup"/> this infrastructure belongs to.</summary>
        public string GroupId { get; set; } = string.Empty;

        /// <summary>
        /// Target headroom above expected peak traffic, expressed as a percentage
        /// of total capacity (e.g. 0.20 = maintain 20 % spare headroom).
        /// Used by the manager to trigger capacity alerts.
        /// Must be in [0, 1].
        /// </summary>
        public float TargetBandwidthMarginPercent { get; set; } = 0.20f;

        /// <summary>All physical server units currently owned by this group.</summary>
        public List<ServerInstance> OwnedServers { get; set; } = new List<ServerInstance>();

        /// <summary>Active rented cloud-hosting contracts for this group.</summary>
        public List<HostingContract> ActiveHostingContracts { get; set; } = new List<HostingContract>();

        // ------------------------------------------------------------------ //
        // Derived capacity helpers
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Total effective bandwidth from owned servers in Mbps (after health degradation).
        /// </summary>
        public float TotalOwnedServerBandwidthMbps =>
            OwnedServers?.Sum(s => s.EffectiveBandwidthMbps) ?? 0f;

        /// <summary>
        /// Total committed bandwidth from active hosting contracts in Mbps.
        /// </summary>
        public float TotalHostedBandwidthMbps =>
            ActiveHostingContracts?.Sum(c => c.BandwidthCommitment) ?? 0f;

        /// <summary>
        /// Combined total bandwidth available from all sources in Mbps.
        /// </summary>
        public float TotalAvailableBandwidthMbps =>
            TotalOwnedServerBandwidthMbps + TotalHostedBandwidthMbps;

        /// <summary>
        /// Total included monthly data transfer from all hosting contracts in GB.
        /// Owned servers are assumed to have uncapped local throughput and do not
        /// contribute to this allowance total (their costs are expressed in
        /// <see cref="ServerInstance.MonthlyPowerAndMaintenanceCost"/>).
        /// </summary>
        public float TotalMonthlyTransferAllowanceGb =>
            ActiveHostingContracts?.Sum(c => c.MonthlyTransferAllowanceGb) ?? 0f;

        // ------------------------------------------------------------------ //
        // Validation
        // ------------------------------------------------------------------ //

        /// <summary>Returns a list of human-readable validation errors; empty if valid.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            string ctx = $"ServerInfrastructure({Id ?? "<null>"})";

            if (string.IsNullOrWhiteSpace(Id))
                errors.Add($"{ctx}: Id must not be null or empty.");

            if (string.IsNullOrWhiteSpace(GroupId))
                errors.Add($"{ctx}: GroupId must not be null or empty.");

            if (TargetBandwidthMarginPercent < 0f || TargetBandwidthMarginPercent > 1f)
                errors.Add($"{ctx}: TargetBandwidthMarginPercent must be in [0, 1]; got {TargetBandwidthMarginPercent}.");

            if (OwnedServers == null)
                errors.Add($"{ctx}: OwnedServers must not be null.");
            else
                foreach (var s in OwnedServers)
                    errors.AddRange(s.Validate());

            if (ActiveHostingContracts == null)
                errors.Add($"{ctx}: ActiveHostingContracts must not be null.");
            else
                foreach (var c in ActiveHostingContracts)
                    errors.AddRange(c.Validate());

            return errors;
        }

        /// <inheritdoc />
        public override string ToString() =>
            $"ServerInfrastructure(Id={Id}, GroupId={GroupId}, TotalMbps={TotalAvailableBandwidthMbps:F1})";
    }
}

