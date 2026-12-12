namespace MGT2_OverhaulMod.Systems.StockMarket.Models.Enums
{
    /// <summary>
    /// Type of stock market transaction recorded in the ledger.
    /// </summary>
    public enum StockTransactionType
    {
        /// <summary>
        /// Initial founding issuance of shares to founders/owners.
        /// </summary>
        InitialIssuance = 1,

        /// <summary>
        /// Allocation of shares into the public float for market trading.
        /// </summary>
        FloatAllocation = 2,

        /// <summary>
        /// Direct off-market transfer of shares between two specific parties.
        /// </summary>
        DirectTransfer = 3,

        /// <summary>
        /// Market purchase of shares from public float or another shareholder.
        /// </summary>
        Buy = 4,

        /// <summary>
        /// Market sale of shares into the public float.
        /// </summary>
        Sell = 5,

        /// <summary>
        /// Initial Public Offering (IPO) share issuance to the open market.
        /// </summary>
        IpoIssuance = 6,

        /// <summary>
        /// Complete privatization buyout of remaining shares.
        /// </summary>
        PrivatizationBuyout = 7,

        /// <summary>
        /// Corporate dividend distribution payment to shareholders.
        /// </summary>
        DividendPayout = 8,

        /// <summary>
        /// Marker recording that an investor acquired all issued shares of a company.
        /// </summary>
        CorporateAcquisition = 9
    }
}
