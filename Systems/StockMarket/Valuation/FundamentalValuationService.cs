using System;
using System.Collections.Generic;
using StorefrontInstance = MGT2_OverhaulMod.Systems.Storefront.Models.Storefront;

namespace MGT2_OverhaulMod.Systems.StockMarket.Valuation
{
    /// <summary>
    /// Deterministic fundamental valuation engine for stock market companies.
    ///
    /// Mathematical Principles
    /// -----------------------
    /// 1. Base Valuation:
    ///    Derived from vanilla Firmenwert (Assembly-CSharp publisherScript.GetFirmenwert).
    ///    Incorporates lifetime boxed game sales, active IP valuations, platform ownership, and difficulty.
    ///    Falls back to nominal $30,000,000 baseline if uninitialized or unavailable.
    ///
    /// 2. Digital Platform Asset Value:
    ///    For each active digital storefront owned by the company:
    ///      StorefrontValue = TotalRegisteredUsers * (StorefrontTier * $500)
    ///    Inactive storefronts contribute $0.
    ///    Safeguard: Avoids double-counting game sales by valuing only registered user network equity,
    ///    which is absent from vanilla game sales tracking.
    ///
    /// 3. Reputation Adjustment:
    ///    Maps studio reputation stars [0.0, 5.0] to a bounded adjustment factor [-20%, +20%].
    ///    Neutral midpoint: 2.5 stars (0% adjustment).
    ///    ReputationAdjustment = TangibleAssets * ((stars - 2.5) / 2.5 * 0.20).
    ///
    /// 4. Final Company Value:
    ///    clamped to >= $0.
    ///
    /// 5. Share Price:
    ///    SharePrice = FinalCompanyValue / IssuedShares.
    ///    Bounded to [$0.01, $999,999.99].
    ///    Guaranteed zero-division safety: falls back to ParValue when IssuedShares is zero.
    /// </summary>
    public sealed class FundamentalValuationService : IValuationService
    {
        /// <summary>Baseline valuation for companies with no historical game data ($30,000,000).</summary>
        public const long BaselineCompanyValue = 30_000_000L;

        /// <summary>Capitalized value per registered user per storefront tier level ($500).</summary>
        public const long StorefrontValuePerUserPerTier = 500L;

        /// <summary>Maximum absolute reputation adjustment percentage (20%).</summary>
        public const float MaxReputationAdjustmentFactor = 0.20f;

        /// <summary>Absolute minimum share execution price floor ($0.01).</summary>
        public const decimal MinSharePriceFloor = 0.01m;

        /// <summary>Absolute maximum share execution price ceiling ($999,999.99).</summary>
        public const decimal MaxSharePriceCeiling = 999_999.99m;

        private readonly IVanillaCompanyDataProvider _companyDataProvider;
        private readonly IStorefrontDataProvider _storefrontDataProvider;
        private readonly Func<int, long> _financialAdjustmentProvider;

        public FundamentalValuationService(
            IVanillaCompanyDataProvider companyDataProvider = null,
            IStorefrontDataProvider storefrontDataProvider = null,
            Func<int, long> financialAdjustmentProvider = null)
        {
            _companyDataProvider = companyDataProvider ?? new VanillaCompanyDataProvider();
            _storefrontDataProvider = storefrontDataProvider;
            _financialAdjustmentProvider = financialAdjustmentProvider;
        }

        /// <inheritdoc />
        public ValuationResult CalculateCompanyValuation(int companyId, int year, int month)
        {
            if (companyId < 0)
                throw new ArgumentOutOfRangeException(nameof(companyId), "CompanyId cannot be negative.");
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month), "Month must be between 1 and 12.");

            // 1. Base Company Value (from vanilla Firmenwert or baseline fallback)
            long rawBaseValue = _companyDataProvider.GetFirmenwert(companyId);
            long baseValue = rawBaseValue > 0L ? rawBaseValue : BaselineCompanyValue;

            // 2. Additional Asset Value: Digital Storefronts
            long storefrontAssetValue = CalculateStorefrontAssetValue(companyId);

            // 3. Financial Performance Adjustment
            long financialAdjustment = _financialAdjustmentProvider != null
                ? _financialAdjustmentProvider(companyId)
                : 0L;

            // 4. Reputation Adjustment
            // Neutral reputation is 2.5 stars (range 0.0 - 5.0)
            float stars = _companyDataProvider.GetReputation(companyId);
            stars = Math.Max(0.0f, Math.Min(5.0f, stars));

            float normalizedRep = (stars - 2.5f) / 2.5f; // [-1.0, 1.0]
            float repPercentage = normalizedRep * MaxReputationAdjustmentFactor; // [-0.20, 0.20]

            long tangibleAssets = 0L;
            try
            {
                tangibleAssets = checked(baseValue + storefrontAssetValue);
            }
            catch (OverflowException)
            {
                tangibleAssets = long.MaxValue / 2;
            }

            long reputationAdjustment = (long)Math.Round((double)tangibleAssets * repPercentage);

            // 5. Final Company Value (strictly >= 0)
            long finalValue = 0L;
            try
            {
                finalValue = checked(tangibleAssets + financialAdjustment + reputationAdjustment);
            }
            catch (OverflowException)
            {
                finalValue = long.MaxValue;
            }

            if (finalValue < 0L)
            {
                finalValue = 0L;
            }

            return new ValuationResult(
                companyId,
                baseValue,
                storefrontAssetValue,
                financialAdjustment,
                reputationAdjustment,
                finalValue,
                year,
                month);
        }

        /// <inheritdoc />
        public decimal CalculateSharePrice(long companyValue, long issuedShares, decimal parValue = 1.00m)
        {
            if (parValue < MinSharePriceFloor)
                parValue = MinSharePriceFloor;

            // If no shares are issued or circulating, price defaults safely to par value
            if (issuedShares <= 0L)
            {
                return Math.Round(Math.Min(MaxSharePriceCeiling, parValue), 2);
            }

            // If company is in deep distress (0 value), price hits minimum floor
            if (companyValue <= 0L)
            {
                return MinSharePriceFloor;
            }

            decimal rawPrice = (decimal)companyValue / (decimal)issuedShares;
            decimal clampedPrice = Math.Max(MinSharePriceFloor, Math.Min(MaxSharePriceCeiling, rawPrice));

            return Math.Round(clampedPrice, 2);
        }

        private long CalculateStorefrontAssetValue(int companyId)
        {
            if (_storefrontDataProvider == null)
                return 0L;

            long totalAssetValue = 0L;
            IEnumerable<StorefrontInstance> storefronts = _storefrontDataProvider.GetStorefrontsForCompany(companyId);
            if (storefronts == null)
                return 0L;

            foreach (var sf in storefronts)
            {
                if (sf == null || !sf.IsActive)
                    continue;

                long totalUsers = 0L;
                if (sf.RegionalUsers != null)
                {
                    foreach (var ub in sf.RegionalUsers.Values)
                    {
                        if (ub != null && ub.RegisteredUsers > 0L)
                        {
                            totalUsers = checked(totalUsers + ub.RegisteredUsers);
                        }
                    }
                }

                if (totalUsers > 0L)
                {
                    int tier = Math.Max(1, Math.Min(5, sf.TierLevel));
                    long perUserMultiplier = checked(tier * StorefrontValuePerUserPerTier);
                    long sfValue = checked(totalUsers * perUserMultiplier);

                    totalAssetValue = checked(totalAssetValue + sfValue);
                }
            }

            return totalAssetValue;
        }
    }
}

