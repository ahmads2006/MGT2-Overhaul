using MGT2_OverhaulMod.Systems.StockMarket.Models.Enums;

namespace MGT2_OverhaulMod.Systems.StockMarket.Acquisitions
{
    /// <summary>
    /// Current ownership and share availability for a proposed full acquisition.
    /// </summary>
    public sealed class TakeoverQuote
    {
        public int CompanyId { get; set; }
        public int InvestorId { get; set; }
        public long TotalShares { get; set; }
        public long InvestorShares { get; set; }
        public decimal OwnershipPercentage { get; set; }
        public ShareholderTier OwnershipTier { get; set; }
        public long RemainingSharesForFullOwnership { get; set; }
        public long PublicFloatShares { get; set; }
        public long OtherInvestorShares { get; set; }
        public long UnissuedShares { get; set; }
        public bool AlreadyAcquired { get; set; }
        public bool CanCompleteAcquisition { get; set; }
        public bool VanillaSynchronizationPending { get; set; }
        public string ReasonCannotComplete { get; set; } = string.Empty;
    }
}
