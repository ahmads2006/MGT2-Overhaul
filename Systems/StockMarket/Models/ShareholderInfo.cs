using MGT2_OverhaulMod.Systems.StockMarket.Models.Enums;

namespace MGT2_OverhaulMod.Systems.StockMarket.Models
{
    /// <summary>
    /// Summary of an individual investor's holding in a specific company's share distribution report.
    /// Pure C# model with zero external dependencies.
    /// </summary>
    public sealed class ShareholderInfo
    {
        /// <summary>
        /// Unique numeric identifier of the shareholder (0 for player, or company ID for NPC).
        /// </summary>
        public int InvestorId { get; set; }

        /// <summary>
        /// Display name of the investor.
        /// </summary>
        public string InvestorName { get; set; } = string.Empty;

        /// <summary>
        /// Absolute number of shares owned by this investor.
        /// </summary>
        public long SharesOwned { get; set; }

        /// <summary>
        /// Calculated percentage of the company's total issued shares owned by this investor (0.0 to 100.0).
        /// </summary>
        public decimal OwnershipPercentage { get; set; }

        /// <summary>
        /// Calculated governance/ownership tier based on ownership percentage.
        /// </summary>
        public ShareholderTier Tier { get; set; }

        public ShareholderInfo()
        {
        }

        public ShareholderInfo(int investorId, string investorName, long sharesOwned, decimal ownershipPercentage, ShareholderTier tier)
        {
            InvestorId = investorId;
            InvestorName = investorName ?? string.Empty;
            SharesOwned = sharesOwned;
            OwnershipPercentage = ownershipPercentage;
            Tier = tier;
        }

        public override string ToString()
        {
            return $"ShareholderInfo [Investor: {InvestorId} '{InvestorName}', Shares: {SharesOwned:N0} ({OwnershipPercentage:F2}%), Tier: {Tier}]";
        }
    }
}

