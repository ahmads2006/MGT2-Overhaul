using System.Collections.Generic;
using MGT2_OverhaulMod.Systems.StockMarket.Acquisitions;
using MGT2_OverhaulMod.Systems.StockMarket.Dividends;
using MGT2_OverhaulMod.Systems.StockMarket.Models;
using MGT2_OverhaulMod.Systems.StockMarket.Models.Enums;
using MGT2_OverhaulMod.Systems.StockMarket.Trading;

namespace MGT2_OverhaulMod.Systems.StockMarket
{
    /// <summary>
    /// Service contract for the Stock Market system.
    /// Manages company listings, share allocation, portfolio ledger records, and ownership queries.
    /// </summary>
    public interface IStockMarketService
    {
        /// <summary>
        /// Registers a company on the stock market ledger.
        /// </summary>
        /// <param name="company">The company model to register.</param>
        /// <returns>Result indicating success or reason for failure.</returns>
        StockMarketOperationResult RegisterCompany(StockCompany company);

        /// <summary>
        /// Allocates initial shares of a registered company between an existing owner/founder and the public float.
        /// </summary>
        /// <param name="companyId">Identifier of the target company.</param>
        /// <param name="ownerInvestorId">Identifier of the founding owner/investor.</param>
        /// <param name="ownerShares">Number of shares assigned to the founding owner.</param>
        /// <param name="floatShares">Number of shares designated for the public float.</param>
        /// <param name="year">Calendar year of allocation.</param>
        /// <param name="month">Calendar month of allocation.</param>
        /// <returns>Result indicating success or reason for failure.</returns>
        StockMarketOperationResult AllocateInitialShares(int companyId, int ownerInvestorId, long ownerShares, long floatShares, int year, int month);

        /// <summary>
        /// Queries the complete share distribution and shareholder breakdown for a company.
        /// </summary>
        /// <param name="companyId">Identifier of the company.</param>
        /// <returns>A detailed breakdown of all shareholders, float, and unallocated shares, or null if company is not registered.</returns>
        ShareDistribution GetShareDistribution(int companyId);

        /// <summary>
        /// Queries an investor's portfolio containing all their stock holdings.
        /// </summary>
        /// <param name="investorId">Identifier of the investor.</param>
        /// <returns>The investor's portfolio, or an empty portfolio if the investor holds no shares.</returns>
        SharePortfolio GetPortfolio(int investorId);

        /// <summary>
        /// Calculates the percentage of total issued shares owned by an investor in a specific company (0.0 to 100.0).
        /// </summary>
        /// <param name="companyId">Identifier of the company.</param>
        /// <param name="investorId">Identifier of the investor.</param>
        /// <returns>Calculated ownership percentage from 0.0 to 100.0.</returns>
        decimal CalculateOwnershipPercentage(int companyId, int investorId);

        /// <summary>
        /// Determines the calculated shareholder tier (<see cref="ShareholderTier"/>) of an investor in a company.
        /// </summary>
        /// <param name="companyId">Identifier of the company.</param>
        /// <param name="investorId">Identifier of the investor.</param>
        /// <returns>The calculated governance tier (Minority, Significant, Controlling, or FullOwnership).</returns>
        ShareholderTier GetOwnershipTier(int companyId, int investorId);

        /// <summary>
        /// Validates whether allocating a specified quantity of shares to an investor is legal and within limits.
        /// Checks that the company exists, share count is valid, and total issued shares will not be exceeded.
        /// </summary>
        /// <param name="companyId">Identifier of the target company.</param>
        /// <param name="investorId">Identifier of the recipient investor.</param>
        /// <param name="shareQuantity">Number of shares to allocate.</param>
        /// <returns>Result indicating whether the allocation is valid, or the reason why it is invalid.</returns>
        StockMarketOperationResult ValidateShareAllocation(int companyId, int investorId, long shareQuantity);

        /// <summary>
        /// Checks whether a company is registered on the stock market ledger.
        /// </summary>
        bool IsCompanyRegistered(int companyId);

        /// <summary>
        /// Retrieves a registered company by its ID, or null if not registered.
        /// </summary>
        StockCompany GetCompany(int companyId);

        /// <summary>
        /// Retrieves all registered companies on the stock market.
        /// </summary>
        IReadOnlyCollection<StockCompany> GetAllCompanies();

        /// <summary>
        /// Generates a trade quote estimating the costs and validity of purchasing shares from the public float.
        /// </summary>
        /// <param name="companyId">Target company ID.</param>
        /// <param name="shareQuantity">Number of shares to purchase.</param>
        /// <returns>A comprehensive trade quote breakdown.</returns>
        StockTradeQuote GetBuyQuote(int companyId, long shareQuantity);

        /// <summary>
        /// Generates a trade quote estimating the proceeds and validity of selling shares to the public float.
        /// </summary>
        /// <param name="companyId">Target company ID.</param>
        /// <param name="sellerInvestorId">Selling investor ID.</param>
        /// <param name="shareQuantity">Number of shares to sell.</param>
        /// <returns>A comprehensive trade quote breakdown.</returns>
        StockTradeQuote GetSellQuote(int companyId, int sellerInvestorId, long shareQuantity);

        /// <summary>
        /// Executes a purchase of shares from the public float on behalf of an investor.
        /// Atomically transfers shares, updates float, records transaction, and settles player funds.
        /// </summary>
        StockMarketOperationResult BuyShares(int companyId, int buyerInvestorId, long shareQuantity, int year, int month);

        /// <summary>
        /// Executes a sale of shares to the public float on behalf of an investor.
        /// Atomically transfers shares, updates float, records transaction, and credits player funds.
        /// </summary>
        StockMarketOperationResult SellShares(int companyId, int sellerInvestorId, long shareQuantity, int year, int month);

        /// <summary>
        /// Core trade execution engine. Executes a bilateral or public float trade atomically.
        /// </summary>
        StockMarketOperationResult ExecuteTrade(int companyId, int buyerInvestorId, int sellerInvestorId, long shareQuantity, int year, int month);

        /// <summary>
        /// Generates an IPO quote estimating the capital raised, underwriting fees, and eligibility
        /// to launch an Initial Public Offering (IPO).
        /// </summary>
        /// <param name="companyId">Target company ID.</param>
        /// <param name="offeredShares">Number of authorized unissued shares to offer to the public.</param>
        /// <param name="targetOfferingPrice">Optional target offering price (0 to calculate fair valuation automatically).</param>
        /// <returns>A comprehensive IPO quote breakdown.</returns>
        IpoQuote GetIpoQuote(int companyId, long offeredShares, decimal targetOfferingPrice = 0m);

        /// <summary>
        /// Executes an Initial Public Offering (IPO) for an unlisted company.
        /// Issues offered shares into the public float, transitions listing status to PubliclyTraded,
        /// records the immutable IPO transaction, and credits capital raised to the issuing company.
        /// </summary>
        /// <param name="companyId">Target company ID.</param>
        /// <param name="offeredShares">Number of authorized unissued shares to offer to the public.</param>
        /// <param name="targetOfferingPrice">Target offering price per share (0 to use fair valuation automatically).</param>
        /// <param name="year">Calendar year of the IPO.</param>
        /// <param name="month">Calendar month (1-12) of the IPO.</param>
        /// <returns>Operation result indicating success or reason for failure.</returns>
        StockMarketOperationResult LaunchIpo(int companyId, long offeredShares, decimal targetOfferingPrice, int year, int month);

        /// <summary>
        /// Generates a dividend quote estimating the required treasury capital and shareholder payouts
        /// for a proposed dividend distribution per share.
        /// </summary>
        /// <param name="companyId">Target company ID.</param>
        /// <param name="dividendPerShare">Dividend payout per share in USD.</param>
        /// <returns>A comprehensive dividend quote breakdown.</returns>
        DividendQuote GetDividendQuote(int companyId, decimal dividendPerShare);

        /// <summary>
        /// Executes a corporate dividend distribution paying a fixed dividend amount per share to all registered shareholders.
        /// Deducts capital from company treasury, credits shareholders, records dividend transactions,
        /// and guarantees idempotency against duplicate distribution within the same calendar period.
        /// </summary>
        /// <param name="companyId">Target company ID.</param>
        /// <param name="dividendPerShare">Dividend payout per qualifying share in USD.</param>
        /// <param name="year">Calendar year of the distribution.</param>
        /// <param name="month">Calendar month (1-12) of the distribution.</param>
        /// <returns>Detailed distribution result.</returns>
        DividendDistributionResult DistributeDividends(int companyId, decimal dividendPerShare, int year, int month);

        /// <summary>
        /// Executes a corporate dividend distribution from a declared total dividend capital pool.
        /// Pro-rates the total capital proportionally across all registered shareholders with deterministic floor rounding.
        /// </summary>
        /// <param name="companyId">Target company ID.</param>
        /// <param name="totalDividendPool">Total capital in USD declared for dividend payout.</param>
        /// <param name="year">Calendar year of the distribution.</param>
        /// <param name="month">Calendar month (1-12) of the distribution.</param>
        /// <returns>Detailed distribution result.</returns>
        DividendDistributionResult DistributeDividendPool(int companyId, long totalDividendPool, int year, int month);

        /// <summary>
        /// Reports current ownership, remaining shares, and issuance constraints for a full acquisition.
        /// </summary>
        TakeoverQuote GetTakeoverQuote(int companyId, int investorId);

        /// <summary>
        /// Validates whether an investor currently owns every issued share and may complete an acquisition.
        /// </summary>
        StockMarketOperationResult ValidateTakeover(int companyId, int investorId);

        /// <summary>
        /// Records a completed 100% acquisition without charging for shares a second time.
        /// Share consideration must already have been settled through stock trading.
        /// </summary>
        AcquisitionResult ProcessAcquisition(int companyId, int acquirerInvestorId, int year, int month);
    }
}
