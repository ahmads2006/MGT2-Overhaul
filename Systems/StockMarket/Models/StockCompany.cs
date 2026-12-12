using System;
using MGT2_OverhaulMod.Systems.StockMarket.Models.Enums;

namespace MGT2_OverhaulMod.Systems.StockMarket.Models
{
    /// <summary>
    /// Represents a corporate entity registered on the stock market ledger.
    /// Pure C# model with zero external dependencies.
    /// </summary>
    public sealed class StockCompany
    {
        /// <summary>
        /// Unique numeric identifier of the company (matches in-game company ID).
        /// </summary>
        public int CompanyId { get; set; }

        /// <summary>
        /// Full corporate name of the company.
        /// </summary>
        public string CompanyName { get; set; } = string.Empty;

        /// <summary>
        /// Stock market ticker symbol (e.g. "MGT", "EGG", "NIN").
        /// </summary>
        public string TickerSymbol { get; set; } = string.Empty;

        /// <summary>
        /// Total number of authorized and issued shares of common stock.
        /// Must always be strictly positive (> 0).
        /// </summary>
        public long TotalShares { get; set; }

        /// <summary>
        /// Available shares held in the public float for open market trading.
        /// Must be non-negative and cannot exceed <see cref="TotalShares"/>.
        /// </summary>
        public long FloatShares { get; set; }

        /// <summary>
        /// Current market execution price per share in dollars.
        /// </summary>
        public decimal SharePrice { get; set; }

        /// <summary>
        /// Nominal par (face) value per share at founding in dollars.
        /// </summary>
        public decimal ParValue { get; set; }

        /// <summary>
        /// Current public exchange listing status.
        /// </summary>
        public StockListingStatus ListingStatus { get; set; } = StockListingStatus.Unlisted;

        /// <summary>
        /// Calendar year when the company completed its Initial Public Offering (IPO), or null if unlisted.
        /// </summary>
        public int? IpoYear { get; set; }

        /// <summary>
        /// Calendar month (1-12) when the company completed its Initial Public Offering (IPO), or null if unlisted.
        /// </summary>
        public int? IpoMonth { get; set; }

        /// <summary>
        /// Corporate treasury cash balance raised from share offerings and equity financing.
        /// </summary>
        public long TreasuryCash { get; set; } = 0L;

        /// <summary>
        /// Parameterless constructor for serialization.
        /// </summary>
        public StockCompany()
        {
        }

        /// <summary>
        /// Creates a new stock company specification.
        /// </summary>
        public StockCompany(
            int companyId,
            string companyName,
            string tickerSymbol,
            long totalShares,
            decimal sharePrice,
            decimal parValue = 1.00m,
            StockListingStatus listingStatus = StockListingStatus.Unlisted,
            long floatShares = 0L,
            int? ipoYear = null,
            int? ipoMonth = null,
            long treasuryCash = 0L)
        {
            if (companyId < 0)
                throw new ArgumentOutOfRangeException(nameof(companyId), "CompanyId cannot be negative.");
            if (totalShares <= 0)
                throw new ArgumentOutOfRangeException(nameof(totalShares), "TotalShares must be strictly positive.");
            if (floatShares < 0 || floatShares > totalShares)
                throw new ArgumentOutOfRangeException(nameof(floatShares), "FloatShares must be between 0 and TotalShares.");
            if (sharePrice < 0m)
                throw new ArgumentOutOfRangeException(nameof(sharePrice), "SharePrice cannot be negative.");
            if (treasuryCash < 0L)
                throw new ArgumentOutOfRangeException(nameof(treasuryCash), "TreasuryCash cannot be negative.");

            CompanyId = companyId;
            CompanyName = companyName ?? string.Empty;
            TickerSymbol = tickerSymbol ?? string.Empty;
            TotalShares = totalShares;
            FloatShares = floatShares;
            SharePrice = sharePrice;
            ParValue = Math.Max(0.01m, parValue);
            ListingStatus = listingStatus;
            IpoYear = ipoYear;
            IpoMonth = ipoMonth;
            TreasuryCash = treasuryCash;
        }

        /// <summary>
        /// Calculated total market capitalization of the company (TotalShares * SharePrice).
        /// </summary>
        public decimal MarketCapitalization => TotalShares * SharePrice;

        /// <summary>
        /// Validates that company invariants are satisfied.
        /// </summary>
        public bool IsValid(out string errorReason)
        {
            if (CompanyId < 0)
            {
                errorReason = $"Invalid CompanyId: {CompanyId} cannot be negative.";
                return false;
            }

            if (TotalShares <= 0L)
            {
                errorReason = $"TotalShares must be greater than zero, got {TotalShares}.";
                return false;
            }

            if (FloatShares < 0L)
            {
                errorReason = $"FloatShares cannot be negative, got {FloatShares}.";
                return false;
            }

            if (FloatShares > TotalShares)
            {
                errorReason = $"FloatShares ({FloatShares}) cannot exceed TotalShares ({TotalShares}).";
                return false;
            }

            if (SharePrice < 0m)
            {
                errorReason = $"SharePrice cannot be negative, got {SharePrice}.";
                return false;
            }

            if (ParValue < 0m)
            {
                errorReason = $"ParValue cannot be negative, got {ParValue}.";
                return false;
            }

            if (TreasuryCash < 0L)
            {
                errorReason = $"TreasuryCash cannot be negative, got {TreasuryCash}.";
                return false;
            }

            if (ListingStatus == StockListingStatus.PubliclyTraded)
            {
                if (IpoMonth.HasValue && (IpoMonth.Value < 1 || IpoMonth.Value > 12))
                {
                    errorReason = $"Invalid IpoMonth: {IpoMonth.Value} must be between 1 and 12.";
                    return false;
                }
            }

            errorReason = null;
            return true;
        }

        public override string ToString()
        {
            return $"StockCompany [Id: {CompanyId}, Ticker: '{TickerSymbol}', Shares: {TotalShares:N0}, Float: {FloatShares:N0}, Price: ${SharePrice:F2}, Status: {ListingStatus}]";
        }
    }
}

