namespace MGT2_OverhaulMod.Systems.StockMarket.Acquisitions
{
    /// <summary>
    /// Outcome of recording a completed full-ownership acquisition.
    /// Vanilla synchronization failure does not undo ledger ownership or settled share trades.
    /// </summary>
    public sealed class AcquisitionResult
    {
        public bool Success { get; }
        public int CompanyId { get; }
        public int AcquirerInvestorId { get; }
        public bool VanillaSynchronized { get; }
        public bool VanillaSyncPending { get; }
        public string ErrorMessage { get; }

        private AcquisitionResult(
            bool success,
            int companyId,
            int acquirerInvestorId,
            bool vanillaSynchronized,
            bool vanillaSyncPending,
            string errorMessage)
        {
            Success = success;
            CompanyId = companyId;
            AcquirerInvestorId = acquirerInvestorId;
            VanillaSynchronized = vanillaSynchronized;
            VanillaSyncPending = vanillaSyncPending;
            ErrorMessage = errorMessage ?? string.Empty;
        }

        public static AcquisitionResult Acquired(
            int companyId,
            int acquirerInvestorId,
            bool vanillaSynchronized,
            bool vanillaSyncPending,
            string errorMessage = "")
        {
            return new AcquisitionResult(
                true,
                companyId,
                acquirerInvestorId,
                vanillaSynchronized,
                vanillaSyncPending,
                errorMessage);
        }

        public static AcquisitionResult Failed(int companyId, int acquirerInvestorId, string errorMessage)
        {
            return new AcquisitionResult(false, companyId, acquirerInvestorId, false, false, errorMessage);
        }
    }
}
