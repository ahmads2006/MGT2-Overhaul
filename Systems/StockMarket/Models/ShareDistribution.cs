using System;
using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.StockMarket.Models
{
    /// <summary>
    /// Comprehensive report describing the ownership breakdown, public float, and unallocated shares of a stock company.
    /// Pure C# model with zero external dependencies.
    /// </summary>
    public sealed class ShareDistribution
    {
        /// <summary>
        /// Identifier of the queried company.
        /// </summary>
        public int CompanyId { get; set; }

        /// <summary>
        /// Corporate name of the company.
        /// </summary>
        public string CompanyName { get; set; } = string.Empty;

        /// <summary>
        /// Total authorized and issued common shares.
        /// </summary>
        public long TotalShares { get; set; }

        /// <summary>
        /// Available shares held in the public float for market trading.
        /// </summary>
        public long FloatShares { get; set; }

        /// <summary>
        /// Percentage of total shares in the public float (0.0 to 100.0).
        /// </summary>
        public decimal FloatPercentage => TotalShares > 0L ? (decimal)FloatShares / TotalShares * 100m : 0m;

        /// <summary>
        /// Total shares allocated to named investors/shareholders (excluding float).
        /// </summary>
        public long AllocatedInvestorShares { get; set; }

        /// <summary>
        /// Percentage of total shares allocated to named investors.
        /// </summary>
        public decimal AllocatedInvestorPercentage => TotalShares > 0L ? (decimal)AllocatedInvestorShares / TotalShares * 100m : 0m;

        /// <summary>
        /// Remaining shares retained in company treasury or unassigned (TotalShares - FloatShares - AllocatedInvestorShares).
        /// </summary>
        public long UnallocatedShares => Math.Max(0L, TotalShares - FloatShares - AllocatedInvestorShares);

        /// <summary>
        /// Percentage of total shares unallocated or in treasury.
        /// </summary>
        public decimal UnallocatedPercentage => TotalShares > 0L ? (decimal)UnallocatedShares / TotalShares * 100m : 0m;

        /// <summary>
        /// Detailed list of all identified shareholders and their positions, ordered by ownership percentage descending.
        /// </summary>
        public List<ShareholderInfo> Shareholders { get; set; } = new List<ShareholderInfo>();

        public ShareDistribution()
        {
        }

        public ShareDistribution(int companyId, string companyName, long totalShares, long floatShares, long allocatedInvestorShares, List<ShareholderInfo> shareholders)
        {
            CompanyId = companyId;
            CompanyName = companyName ?? string.Empty;
            TotalShares = totalShares;
            FloatShares = floatShares;
            AllocatedInvestorShares = allocatedInvestorShares;
            Shareholders = shareholders ?? new List<ShareholderInfo>();
        }

        public override string ToString()
        {
            return $"ShareDistribution [Company: {CompanyId} '{CompanyName}', Total: {TotalShares:N0}, Float: {FloatShares:N0} ({FloatPercentage:F1}%), Allocated: {AllocatedInvestorShares:N0} ({AllocatedInvestorPercentage:F1}%), Unallocated: {UnallocatedShares:N0}, Shareholders: {Shareholders.Count}]";
        }
    }
}

