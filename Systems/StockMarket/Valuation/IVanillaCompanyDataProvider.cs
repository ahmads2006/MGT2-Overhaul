using System;

namespace MGT2_OverhaulMod.Systems.StockMarket.Valuation
{
    /// <summary>
    /// Abstraction for querying company financial and performance metrics from the vanilla game.
    /// Decouples the stock valuation engine from Unity engine MonoBehaviours and game binaries,
    /// enabling complete headless testability.
    /// </summary>
    public interface IVanillaCompanyDataProvider
    {
        /// <summary>
        /// Retrieves the vanilla Firmenwert (company baseline valuation) in dollars.
        /// Corresponds to publisherScript.GetFirmenwert().
        /// Returns a safe fallback value if unavailable.
        /// </summary>
        long GetFirmenwert(int companyId);

        /// <summary>
        /// Retrieves the studio reputation (stars) in [0.0, 5.0].
        /// Corresponds to publisherScript.stars.
        /// </summary>
        float GetReputation(int companyId);

        /// <summary>
        /// Determines whether the specified company ID represents the human player.
        /// Corresponds to publisherScript.isPlayer.
        /// </summary>
        bool IsPlayerCompany(int companyId);

        /// <summary>
        /// Determines whether the company is currently active in the market.
        /// </summary>
        bool IsCompanyActive(int companyId);
    }
}

