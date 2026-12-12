using System;

namespace MGT2_OverhaulMod.Systems.StockMarket.Valuation
{
    /// <summary>
    /// Immutable valuation snapshot detailing the mathematical decomposition of a company's
    /// estimated fundamental market value.
    ///
    /// Mathematical Formulation
    /// -------------------------
    /// FinalCompanyValue = clamp_min(0, BaseCompanyValue + StorefrontAssetValue + FinancialPerformanceAdjustment + ReputationAdjustment)
    ///
    /// Safeguards
    /// ----------
    /// 1. Double-counting prevention:
    ///    Vanilla Firmenwert (publisherScript.GetFirmenwert) encapsulates historical boxed game unit sales
    ///    and owned intellectual properties. It does NOT track digital platform infrastructure or digital storefront user networks.
    ///    StorefrontAssetValue accounts strictly for digital distribution userbase capitalization, avoiding revenue duplication.
    /// 2. Bounded reputation impact:
    ///    Studio reputation (0 to 5 stars) adjusts tangible equity within a strict [-20%, +20%] corridor.
    /// 3. Non-negativity guarantee:
    ///    Final company value is strictly non-negative (>= 0), preventing invalid or negative equity.
    /// </summary>
    public sealed class ValuationResult
    {
        /// <summary>
        /// Unique numeric identifier of the company.
        /// </summary>
        public int CompanyId { get; }

        /// <summary>
        /// Baseline valuation derived from verified vanilla Firmenwert calculation or baseline constant ($30M).
        /// </summary>
        public long BaseCompanyValue { get; }

        /// <summary>
        /// Capitalized market value of digital storefront platforms owned by the company, based on registered users and tier levels.
        /// Zero if the company owns no active digital storefronts.
        /// </summary>
        public long StorefrontAssetValue { get; }

        /// <summary>
        /// Financial performance adjustment representing recent operational earnings trends or digital commission surplus.
        /// </summary>
        public long FinancialPerformanceAdjustment { get; }

        /// <summary>
        /// Valuation adjustment resulting from studio reputation (stars 0.0 - 5.0) applied as a bounded percentage of tangible assets.
        /// </summary>
        public long ReputationAdjustment { get; }

        /// <summary>
        /// Total estimated market valuation of the company (Base + Storefront + Financial + Reputation, clamped >= 0).
        /// </summary>
        public long FinalCompanyValue { get; }

        /// <summary>
        /// Calendar year of the valuation calculation.
        /// </summary>
        public int CalculationYear { get; }

        /// <summary>
        /// Calendar month (1-12) of the valuation calculation.
        /// </summary>
        public int CalculationMonth { get; }

        /// <summary>
        /// Returns true if the company holds positive market value (> 0).
        /// </summary>
        public bool IsValid => FinalCompanyValue > 0L;

        public ValuationResult(
            int companyId,
            long baseCompanyValue,
            long storefrontAssetValue,
            long financialPerformanceAdjustment,
            long reputationAdjustment,
            long finalCompanyValue,
            int calculationYear,
            int calculationMonth)
        {
            if (companyId < 0)
                throw new ArgumentOutOfRangeException(nameof(companyId), "CompanyId cannot be negative.");
            if (calculationMonth < 1 || calculationMonth > 12)
                throw new ArgumentOutOfRangeException(nameof(calculationMonth), "CalculationMonth must be between 1 and 12.");

            CompanyId = companyId;
            BaseCompanyValue = baseCompanyValue;
            StorefrontAssetValue = storefrontAssetValue;
            FinancialPerformanceAdjustment = financialPerformanceAdjustment;
            ReputationAdjustment = reputationAdjustment;
            FinalCompanyValue = Math.Max(0L, finalCompanyValue);
            CalculationYear = calculationYear;
            CalculationMonth = calculationMonth;
        }

        public override string ToString()
        {
            return $"ValuationResult [Company: {CompanyId}, Base: ${BaseCompanyValue:N0}, Storefront: ${StorefrontAssetValue:N0}, FinAdj: ${FinancialPerformanceAdjustment:N0}, RepAdj: ${ReputationAdjustment:N0}, Final: ${FinalCompanyValue:N0} ({CalculationYear}/{CalculationMonth:D2})]";
        }
    }
}

