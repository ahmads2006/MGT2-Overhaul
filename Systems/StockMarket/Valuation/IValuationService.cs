namespace MGT2_OverhaulMod.Systems.StockMarket.Valuation
{
    /// <summary>
    /// Contract for the deterministic stock market valuation and pricing engine.
    /// </summary>
    public interface IValuationService
    {
        /// <summary>
        /// Calculates the fundamental valuation breakdown for the specified company.
        /// Guaranteed to produce deterministic, non-negative results.
        /// </summary>
        /// <param name="companyId">Unique ID of the target company.</param>
        /// <param name="year">In-game calendar year.</param>
        /// <param name="month">In-game calendar month (1-12).</param>
        /// <returns>A comprehensive <see cref="ValuationResult"/>.</returns>
        ValuationResult CalculateCompanyValuation(int companyId, int year, int month);

        /// <summary>
        /// Computes the fair share execution price based on company valuation and issued shares.
        /// Clamps prices within safe financial bounds: minimum $0.01 and maximum $999,999.99.
        /// Safe against zero or negative issued shares (falls back to nominal par value).
        /// </summary>
        /// <param name="companyValue">Total estimated company valuation in dollars.</param>
        /// <param name="issuedShares">Circulating issued shares (Allocated shares + Float shares).</param>
        /// <param name="parValue">Nominal par value per share to fall back on if issued shares are zero.</param>
        /// <returns>Deterministic share price rounded to two decimal places.</returns>
        decimal CalculateSharePrice(long companyValue, long issuedShares, decimal parValue = 1.00m);
    }
}

