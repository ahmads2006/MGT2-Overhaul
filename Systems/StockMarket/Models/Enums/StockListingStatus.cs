namespace MGT2_OverhaulMod.Systems.StockMarket.Models.Enums
{
    /// <summary>
    /// Represents the public exchange listing status of a stock company.
    /// </summary>
    public enum StockListingStatus
    {
        /// <summary>
        /// Privately held corporation. Shares exist and are distributed to owners, but are not traded publicly.
        /// </summary>
        Unlisted = 0,

        /// <summary>
        /// Publicly traded corporation on the stock exchange with shares traded in the public float.
        /// </summary>
        PubliclyTraded = 1,

        /// <summary>
        /// Delisted company due to bankruptcy, closure, or 100% privatization buyout.
        /// </summary>
        Delisted = 2,

        /// <summary>
        /// Trading temporarily halted due to regulatory action, volatility, or pending corporate action.
        /// </summary>
        Suspended = 3
    }
}

