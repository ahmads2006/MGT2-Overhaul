using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Systems.StockMarket;
using MGT2_OverhaulMod.Systems.StockMarket.Models;
using MGT2_OverhaulMod.Systems.StockMarket.Models.Enums;
using MGT2_OverhaulMod.Systems.StockMarket.Valuation;
using MGT2_OverhaulMod.Systems.Storefront.Models;
using static MGT2_OverhaulMod.Tests.TestRunner;

namespace MGT2_OverhaulMod.Tests
{
    /// <summary>
    /// Phase 4 — Step 3: Stock Market Valuation Engine & Pricing Simulation Tests.
    ///
    /// Tests:
    ///  SM-V01: NPC company valuation with verified Firmenwert and neutral reputation
    ///  SM-V02: Digital storefront asset value capitalization (no double-counting)
    ///  SM-V03: Baseline fallback when Firmenwert is missing or <= 0
    ///  SM-V04: Share price calculation (FinalCompanyValue / IssuedShares)
    ///  SM-V05: Division by zero safety: zero issued shares defaults to ParValue
    ///  SM-V06: Non-negativity guarantee on final company valuation
    ///  SM-V07: Price ceiling enforcement ($999,999.99 max)
    ///  SM-V08: Price floor enforcement ($0.01 min)
    ///  SM-V09: Mathematical determinism: identical inputs produce identical valuation results
    ///  SM-V10: Monthly price update cycle via OnMonthPassed
    ///  SM-V11: Maximum reputation (+20% adjustment at 5.0 stars)
    ///  SM-V12: Minimum reputation (-20% penalty at 0.0 stars)
    ///  SM-V13: Storefront with 0 registered users contributes zero asset value
    ///  SM-V14: Inactive storefront excluded from asset valuation
    ///  SM-V15: Multi-tier storefront aggregation
    ///  SM-V16: Delisted companies excluded from monthly price updates
    ///  SM-V17: ValuationResult model properties and validation
    /// </summary>
    public static class StockMarketValuationTests
    {
        public static void Run(TestContext ctx)
        {
            Console.WriteLine("--- Running Stock Market Valuation & Pricing Tests ---");

            Test_SM_V01_NpcCompanyValuation(ctx);
            Test_SM_V02_StorefrontAssetCapitalization(ctx);
            Test_SM_V03_BaselineFallback(ctx);
            Test_SM_V04_SharePriceCalculation(ctx);
            Test_SM_V05_ZeroIssuedSharesParValueFallback(ctx);
            Test_SM_V06_NonNegativityGuarantee(ctx);
            Test_SM_V07_PriceCeilingEnforcement(ctx);
            Test_SM_V08_PriceFloorEnforcement(ctx);
            Test_SM_V09_MathematicalDeterminism(ctx);
            Test_SM_V10_MonthlyPriceUpdateCycle(ctx);
            Test_SM_V11_MaximumReputationBoost(ctx);
            Test_SM_V12_MinimumReputationPenalty(ctx);
            Test_SM_V13_ZeroUsersStorefront(ctx);
            Test_SM_V14_InactiveStorefrontExcluded(ctx);
            Test_SM_V15_MultiTierStorefrontAggregation(ctx);
            Test_SM_V16_DelistedCompaniesExcluded(ctx);
            Test_SM_V17_ValuationResultModel(ctx);
        }

        #region Mock Data Providers

        private sealed class MockCompanyDataProvider : IVanillaCompanyDataProvider
        {
            public Dictionary<int, long> FirmenwertMap { get; } = new Dictionary<int, long>();
            public Dictionary<int, float> ReputationMap { get; } = new Dictionary<int, float>();
            public HashSet<int> PlayerCompanies { get; } = new HashSet<int>();
            public HashSet<int> InactiveCompanies { get; } = new HashSet<int>();

            public long GetFirmenwert(int companyId)
            {
                return FirmenwertMap.TryGetValue(companyId, out var val) ? val : 0L;
            }

            public float GetReputation(int companyId)
            {
                return ReputationMap.TryGetValue(companyId, out var val) ? val : 2.5f;
            }

            public bool IsPlayerCompany(int companyId)
            {
                return PlayerCompanies.Contains(companyId);
            }

            public bool IsCompanyActive(int companyId)
            {
                return !InactiveCompanies.Contains(companyId);
            }
        }

        private sealed class MockStorefrontDataProvider : IStorefrontDataProvider
        {
            public Dictionary<int, List<Storefront>> CompanyStorefronts { get; } = new Dictionary<int, List<Storefront>>();

            public IEnumerable<Storefront> GetStorefrontsForCompany(int companyId)
            {
                if (CompanyStorefronts.TryGetValue(companyId, out var list))
                    return list;
                return Enumerable.Empty<Storefront>();
            }
        }

        #endregion

        #region Tests

        private static void Test_SM_V01_NpcCompanyValuation(TestContext ctx)
        {
            var companyProvider = new MockCompanyDataProvider();
            companyProvider.FirmenwertMap[100] = 50_000_000L;
            companyProvider.ReputationMap[100] = 2.5f; // Neutral -> 0% adj

            var service = new FundamentalValuationService(companyProvider);
            var result = service.CalculateCompanyValuation(100, 2005, 6);

            ctx.Assert(result.CompanyId == 100, "SM-V01a", "CompanyId matches requested ID");
            ctx.Assert(result.BaseCompanyValue == 50_000_000L, "SM-V01b", "BaseCompanyValue matches Firmenwert");
            ctx.Assert(result.StorefrontAssetValue == 0L, "SM-V01c", "StorefrontAssetValue is 0 when no storefront owned");
            ctx.Assert(result.ReputationAdjustment == 0L, "SM-V01d", "Neutral reputation produces 0 adjustment");
            ctx.Assert(result.FinalCompanyValue == 50_000_000L, "SM-V01e", "FinalCompanyValue equals BaseValue for neutral NPC");
            ctx.Assert(result.IsValid, "SM-V01f", "ValuationResult is valid");
        }

        private static void Test_SM_V02_StorefrontAssetCapitalization(TestContext ctx)
        {
            var companyProvider = new MockCompanyDataProvider();
            companyProvider.FirmenwertMap[10] = 40_000_000L;
            companyProvider.ReputationMap[10] = 2.5f;

            var sf = new Storefront
            {
                Id = "sf-1",
                GroupId = "grp-1",
                TierLevel = 2, // Tier 2 multiplier: 2 * $500 = $1,000 / user
                IsActive = true
            };
            sf.RegionalUsers[1] = new StorefrontUserbase
            {
                Region = RegionalMarket.NorthAmerica,
                RegisteredUsers = 10_000L
            };
            sf.RegionalUsers[2] = new StorefrontUserbase
            {
                Region = RegionalMarket.Europe,
                RegisteredUsers = 5_000L
            };
            // Total users: 15,000 * (2 * $500) = $15,000,000

            var sfProvider = new MockStorefrontDataProvider();
            sfProvider.CompanyStorefronts[10] = new List<Storefront> { sf };

            var service = new FundamentalValuationService(companyProvider, sfProvider);
            var result = service.CalculateCompanyValuation(10, 2006, 1);

            ctx.Assert(result.BaseCompanyValue == 40_000_000L, "SM-V02a", "Base company value matches 40M");
            ctx.Assert(result.StorefrontAssetValue == 15_000_000L, "SM-V02b", "Storefront asset value calculated accurately (15,000 * 1,000 = 15M)");
            ctx.Assert(result.FinalCompanyValue == 55_000_000L, "SM-V02c", "Final value aggregates base and storefront equity without double-counting");
        }

        private static void Test_SM_V03_BaselineFallback(TestContext ctx)
        {
            var companyProvider = new MockCompanyDataProvider();
            // Firmenwert not mapped or <= 0
            companyProvider.FirmenwertMap[99] = 0L;
            companyProvider.ReputationMap[99] = 2.5f;

            var service = new FundamentalValuationService(companyProvider);
            var result = service.CalculateCompanyValuation(99, 1985, 3);

            ctx.Assert(result.BaseCompanyValue == FundamentalValuationService.BaselineCompanyValue, "SM-V03a", "Falls back to 30M default baseline");
            ctx.Assert(result.FinalCompanyValue == FundamentalValuationService.BaselineCompanyValue, "SM-V03b", "Final value reflects baseline fallback");
        }

        private static void Test_SM_V04_SharePriceCalculation(TestContext ctx)
        {
            var service = new FundamentalValuationService();

            // 100,000,000 value / 10,000,000 shares = $10.00
            decimal price1 = service.CalculateSharePrice(100_000_000L, 10_000_000L);
            ctx.Assert(price1 == 10.00m, "SM-V04a", "Share price equals CompanyValue / IssuedShares ($10.00)");

            // 50,000,000 value / 2,000,000 shares = $25.00
            decimal price2 = service.CalculateSharePrice(50_000_000L, 2_000_000L);
            ctx.Assert(price2 == 25.00m, "SM-V04b", "Share price equals $25.00");

            // Fractional cents rounding check: $100 / 3 shares = $33.33
            decimal price3 = service.CalculateSharePrice(100L, 3L);
            ctx.Assert(price3 == 33.33m, "SM-V04c", "Fractional prices round to 2 decimal places");
        }

        private static void Test_SM_V05_ZeroIssuedSharesParValueFallback(TestContext ctx)
        {
            var service = new FundamentalValuationService();

            // 0 issued shares -> returns ParValue ($5.00)
            decimal priceZero = service.CalculateSharePrice(50_000_000L, 0L, 5.00m);
            ctx.Assert(priceZero == 5.00m, "SM-V05a", "Zero issued shares safely returns ParValue without division by zero");

            // Negative issued shares -> returns ParValue
            decimal priceNeg = service.CalculateSharePrice(50_000_000L, -500L, 2.50m);
            ctx.Assert(priceNeg == 2.50m, "SM-V05b", "Negative issued shares safely returns ParValue");

            // Default par value fallback ($1.00)
            decimal priceDef = service.CalculateSharePrice(50_000_000L, 0L);
            ctx.Assert(priceDef == 1.00m, "SM-V05c", "Default par value is $1.00");
        }

        private static void Test_SM_V06_NonNegativityGuarantee(TestContext ctx)
        {
            var companyProvider = new MockCompanyDataProvider();
            companyProvider.FirmenwertMap[50] = 10_000L;
            companyProvider.ReputationMap[50] = 0.0f; // -20%

            // Extreme negative financial adjustment
            var service = new FundamentalValuationService(
                companyProvider,
                null,
                financialAdjustmentProvider: _ => -50_000_000L);

            var result = service.CalculateCompanyValuation(50, 2010, 12);
            ctx.Assert(result.FinalCompanyValue == 0L, "SM-V06a", "Company value cannot drop below zero");

            decimal price = service.CalculateSharePrice(result.FinalCompanyValue, 1_000_000L);
            ctx.Assert(price == 0.01m, "SM-V06b", "Distressed company share price hits $0.01 minimum floor");
        }

        private static void Test_SM_V07_PriceCeilingEnforcement(TestContext ctx)
        {
            var service = new FundamentalValuationService();

            // Astronomical company value with tiny share float
            long hugeValue = 1_000_000_000_000L; // $1 Trillion
            long smallFloat = 100L; // 100 shares -> raw price $10,000,000,000

            decimal price = service.CalculateSharePrice(hugeValue, smallFloat);
            ctx.Assert(price == 999_999.99m, "SM-V07a", "Share price ceiling strictly capped at $999,999.99");
        }

        private static void Test_SM_V08_PriceFloorEnforcement(TestContext ctx)
        {
            var service = new FundamentalValuationService();

            // $1 value across 10,000,000,000 shares -> raw price 0.0000001
            decimal price = service.CalculateSharePrice(1L, 10_000_000_000L);
            ctx.Assert(price == 0.01m, "SM-V08a", "Share price floor strictly clamped to $0.01");
        }

        private static void Test_SM_V09_MathematicalDeterminism(TestContext ctx)
        {
            var companyProvider = new MockCompanyDataProvider();
            companyProvider.FirmenwertMap[42] = 77_777_777L;
            companyProvider.ReputationMap[42] = 4.2f;

            var service = new FundamentalValuationService(companyProvider);

            var run1 = service.CalculateCompanyValuation(42, 2008, 4);
            var run2 = service.CalculateCompanyValuation(42, 2008, 4);
            var run3 = service.CalculateCompanyValuation(42, 2008, 4);

            ctx.Assert(run1.FinalCompanyValue == run2.FinalCompanyValue && run2.FinalCompanyValue == run3.FinalCompanyValue, "SM-V09a", "Final values are identical across runs");
            ctx.Assert(run1.ReputationAdjustment == run2.ReputationAdjustment, "SM-V09b", "Reputation adjustments are identical across runs");

            decimal price1 = service.CalculateSharePrice(run1.FinalCompanyValue, 5_000_000L);
            decimal price2 = service.CalculateSharePrice(run2.FinalCompanyValue, 5_000_000L);
            ctx.Assert(price1 == price2, "SM-V09c", "Share price calculation is strictly deterministic");
        }

        private static void Test_SM_V10_MonthlyPriceUpdateCycle(TestContext ctx)
        {
            var companyProvider = new MockCompanyDataProvider();
            companyProvider.FirmenwertMap[1] = 60_000_000L;
            companyProvider.ReputationMap[1] = 2.5f;

            var valuationService = new FundamentalValuationService(companyProvider);
            var manager = new StockMarketManager(valuationService, companyProvider);

            var company = new StockCompany(
                companyId: 1,
                companyName: "Acme Soft",
                tickerSymbol: "ACM",
                totalShares: 10_000_000L,
                sharePrice: 1.00m,
                parValue: 1.00m);

            manager.RegisterCompany(company);
            manager.AllocateInitialShares(1, ownerInvestorId: 0, ownerShares: 6_000_000L, floatShares: 4_000_000L, year: 2000, month: 1);

            // Prior to tick, price is $1.00
            ctx.Assert(company.SharePrice == 1.00m, "SM-V10a", "Initial share price before monthly update is $1.00");

            // Execute monthly tick
            manager.OnMonthPassed(1, 2000);

            // 60,000,000 value / 10,000,000 issued shares = $6.00
            ctx.Assert(company.SharePrice == 6.00m, "SM-V10b", "Share price updated to $6.00 during monthly tick");

            // Advance company Firmenwert in vanilla
            companyProvider.FirmenwertMap[1] = 120_000_000L;
            manager.OnMonthPassed(2, 2000);

            // 120,000,000 value / 10,000,000 issued shares = $12.00
            ctx.Assert(company.SharePrice == 12.00m, "SM-V10c", "Share price dynamically updates to $12.00 in subsequent month");
        }

        private static void Test_SM_V11_MaximumReputationBoost(TestContext ctx)
        {
            var companyProvider = new MockCompanyDataProvider();
            companyProvider.FirmenwertMap[11] = 100_000_000L;
            companyProvider.ReputationMap[11] = 5.0f; // Max stars -> +20% boost

            var service = new FundamentalValuationService(companyProvider);
            var result = service.CalculateCompanyValuation(11, 2004, 8);

            ctx.Assert(result.BaseCompanyValue == 100_000_000L, "SM-V11a", "Base value is 100M");
            ctx.Assert(result.ReputationAdjustment == 20_000_000L, "SM-V11b", "Reputation adjustment is +20M (+20% of 100M)");
            ctx.Assert(result.FinalCompanyValue == 120_000_000L, "SM-V11c", "Final value is 120M (+20% boost)");
        }

        private static void Test_SM_V12_MinimumReputationPenalty(TestContext ctx)
        {
            var companyProvider = new MockCompanyDataProvider();
            companyProvider.FirmenwertMap[12] = 100_000_000L;
            companyProvider.ReputationMap[12] = 0.0f; // Min stars -> -20% penalty

            var service = new FundamentalValuationService(companyProvider);
            var result = service.CalculateCompanyValuation(12, 2004, 8);

            ctx.Assert(result.BaseCompanyValue == 100_000_000L, "SM-V12a", "Base value is 100M");
            ctx.Assert(result.ReputationAdjustment == -20_000_000L, "SM-V12b", "Reputation adjustment is -20M (-20% of 100M)");
            ctx.Assert(result.FinalCompanyValue == 80_000_000L, "SM-V12c", "Final value is 80M (-20% penalty)");
        }

        private static void Test_SM_V13_ZeroUsersStorefront(TestContext ctx)
        {
            var companyProvider = new MockCompanyDataProvider();
            companyProvider.FirmenwertMap[13] = 30_000_000L;

            var sf = new Storefront
            {
                Id = "sf-zero",
                GroupId = "grp-zero",
                TierLevel = 3,
                IsActive = true
            };
            // 0 registered users
            sf.RegionalUsers[1] = new StorefrontUserbase { Region = RegionalMarket.Global, RegisteredUsers = 0L };

            var sfProvider = new MockStorefrontDataProvider();
            sfProvider.CompanyStorefronts[13] = new List<Storefront> { sf };

            var service = new FundamentalValuationService(companyProvider, sfProvider);
            var result = service.CalculateCompanyValuation(13, 2005, 5);

            ctx.Assert(result.StorefrontAssetValue == 0L, "SM-V13a", "Storefront with 0 users contributes 0 asset value");
            ctx.Assert(result.FinalCompanyValue == 30_000_000L, "SM-V13b", "Final value unaffected by empty storefront");
        }

        private static void Test_SM_V14_InactiveStorefrontExcluded(TestContext ctx)
        {
            var companyProvider = new MockCompanyDataProvider();
            companyProvider.FirmenwertMap[14] = 30_000_000L;

            var sf = new Storefront
            {
                Id = "sf-inactive",
                GroupId = "grp-inactive",
                TierLevel = 4,
                IsActive = false // Storefront closed down
            };
            sf.RegionalUsers[1] = new StorefrontUserbase { Region = RegionalMarket.Global, RegisteredUsers = 50_000L };

            var sfProvider = new MockStorefrontDataProvider();
            sfProvider.CompanyStorefronts[14] = new List<Storefront> { sf };

            var service = new FundamentalValuationService(companyProvider, sfProvider);
            var result = service.CalculateCompanyValuation(14, 2005, 5);

            ctx.Assert(result.StorefrontAssetValue == 0L, "SM-V14a", "Inactive storefront contributes 0 asset value regardless of users");
            ctx.Assert(result.FinalCompanyValue == 30_000_000L, "SM-V14b", "Final value excludes inactive storefront assets");
        }

        private static void Test_SM_V15_MultiTierStorefrontAggregation(TestContext ctx)
        {
            var companyProvider = new MockCompanyDataProvider();
            companyProvider.FirmenwertMap[15] = 50_000_000L;

            var sf1 = new Storefront
            {
                Id = "sf-t1",
                TierLevel = 1, // 1 * $500 = $500/user
                IsActive = true
            };
            sf1.RegionalUsers[1] = new StorefrontUserbase { RegisteredUsers = 20_000L }; // $10,000,000

            var sf2 = new Storefront
            {
                Id = "sf-t3",
                TierLevel = 3, // 3 * $500 = $1,500/user
                IsActive = true
            };
            sf2.RegionalUsers[1] = new StorefrontUserbase { RegisteredUsers = 10_000L }; // $15,000,000

            var sfProvider = new MockStorefrontDataProvider();
            sfProvider.CompanyStorefronts[15] = new List<Storefront> { sf1, sf2 };

            var service = new FundamentalValuationService(companyProvider, sfProvider);
            var result = service.CalculateCompanyValuation(15, 2012, 1);

            // Total storefront asset value: 10M + 15M = 25M
            ctx.Assert(result.StorefrontAssetValue == 25_000_000L, "SM-V15a", "Aggregates multiple storefronts across different tiers accurately");
            ctx.Assert(result.FinalCompanyValue == 75_000_000L, "SM-V15b", "Final valuation includes all multi-tier storefront assets");
        }

        private static void Test_SM_V16_DelistedCompaniesExcluded(TestContext ctx)
        {
            var companyProvider = new MockCompanyDataProvider();
            companyProvider.FirmenwertMap[16] = 50_000_000L;

            var valuationService = new FundamentalValuationService(companyProvider);
            var manager = new StockMarketManager(valuationService, companyProvider);

            var company = new StockCompany(
                companyId: 16,
                companyName: "Bankrupt Corp",
                tickerSymbol: "BNK",
                totalShares: 10_000_000L,
                sharePrice: 0.50m,
                parValue: 1.00m,
                listingStatus: StockListingStatus.Delisted);

            manager.RegisterCompany(company);

            // Monthly tick
            manager.OnMonthPassed(3, 2005);

            ctx.Assert(company.SharePrice == 0.50m, "SM-V16a", "Delisted company share price remains unchanged during monthly update");
        }

        private static void Test_SM_V17_ValuationResultModel(TestContext ctx)
        {
            var result = new ValuationResult(
                companyId: 5,
                baseCompanyValue: 40_000_000L,
                storefrontAssetValue: 10_000_000L,
                financialPerformanceAdjustment: 2_000_000L,
                reputationAdjustment: 5_000_000L,
                finalCompanyValue: 57_000_000L,
                calculationYear: 2015,
                calculationMonth: 7);

            ctx.Assert(result.CompanyId == 5, "SM-V17a", "CompanyId getter");
            ctx.Assert(result.BaseCompanyValue == 40_000_000L, "SM-V17b", "BaseCompanyValue getter");
            ctx.Assert(result.StorefrontAssetValue == 10_000_000L, "SM-V17c", "StorefrontAssetValue getter");
            ctx.Assert(result.FinancialPerformanceAdjustment == 2_000_000L, "SM-V17d", "FinancialAdjustment getter");
            ctx.Assert(result.ReputationAdjustment == 5_000_000L, "SM-V17e", "ReputationAdjustment getter");
            ctx.Assert(result.FinalCompanyValue == 57_000_000L, "SM-V17f", "FinalCompanyValue getter");
            ctx.Assert(result.CalculationYear == 2015, "SM-V17g", "CalculationYear getter");
            ctx.Assert(result.CalculationMonth == 7, "SM-V17h", "CalculationMonth getter");
            ctx.Assert(result.IsValid, "SM-V17i", "IsValid is true for positive valuation");
            ctx.Assert(result.ToString().Contains("ValuationResult"), "SM-V17j", "ToString includes ValuationResult description");
        }

        #endregion
    }
}

