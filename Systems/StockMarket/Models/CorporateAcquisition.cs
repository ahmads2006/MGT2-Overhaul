namespace MGT2_OverhaulMod.Systems.StockMarket.Models
{
    /// <summary>
    /// Persisted record that a named investor acquired all issued company shares.
    /// </summary>
    public sealed class CorporateAcquisition
    {
        public int CompanyId { get; set; }
        public int AcquirerInvestorId { get; set; }
        public long TotalShares { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public bool VanillaSynchronized { get; set; }
        public bool VanillaSyncPending { get; set; }
        public string VanillaSyncError { get; set; } = string.Empty;
    }
}
