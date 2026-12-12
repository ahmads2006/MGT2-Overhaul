namespace MGT2_OverhaulMod.Systems.StockMarket.Models.Enums
{
    /// <summary>
    /// Calculated equity ownership tier based on the percentage of total shares owned.
    /// </summary>
    public enum ShareholderTier
    {
        /// <summary>
        /// 0% equity holding.
        /// </summary>
        None = 0,

        /// <summary>
        /// Greater than 0% but strictly below 25% of total issued shares.
        /// Represents a standard portfolio investment without governance influence.
        /// </summary>
        Minority = 1,

        /// <summary>
        /// Between 25.00% and 49.999% of total issued shares.
        /// Represents a significant strategic stake with blocking rights and major influence.
        /// </summary>
        Significant = 2,

        /// <summary>
        /// Between 50.00% and 99.999% of total issued shares.
        /// Represents majority controlling interest in the corporation.
        /// </summary>
        Controlling = 3,

        /// <summary>
        /// Exactly 100.00% of total issued shares.
        /// Represents complete sole ownership of the corporation.
        /// </summary>
        FullOwnership = 4
    }

    /// <summary>
    /// Calculation helper for mapping equity percentages to <see cref="ShareholderTier"/>.
    /// </summary>
    public static class ShareholderTierCalculator
    {
        /// <summary>
        /// Determines the appropriate <see cref="ShareholderTier"/> for a given ownership percentage (0 to 100).
        /// </summary>
        /// <param name="percentage">Ownership percentage from 0.0 to 100.0.</param>
        /// <returns>The calculated shareholder tier.</returns>
        public static ShareholderTier CalculateTier(decimal percentage)
        {
            if (percentage <= 0m)
                return ShareholderTier.None;
            if (percentage < 25m)
                return ShareholderTier.Minority;
            if (percentage < 50m)
                return ShareholderTier.Significant;
            if (percentage < 100m)
                return ShareholderTier.Controlling;
            return ShareholderTier.FullOwnership;
        }
    }
}

