using System;
using System.Collections.Generic;
using MGT2_OverhaulMod.Systems.StockMarket;
using MGT2_OverhaulMod.Systems.StockMarket.Models;
using MGT2_OverhaulMod.Systems.StockMarket.Models.Enums;
using MGT2_OverhaulMod.Systems.StockMarket.Trading;
using MGT2_OverhaulMod.Systems.StockMarket.Valuation;
using Newtonsoft.Json.Linq;
using static MGT2_OverhaulMod.Tests.TestRunner;

namespace MGT2_OverhaulMod.Tests
{
    /// <summary>
    /// Phase 4 — Step 5: IPO & Capital Raising Tests.
    ///
    /// Tests:
    ///  SM-IPO01: Successful IPO for an unlisted company with auto-calculated fair offering price
    ///  SM-IPO02: Successful IPO with explicit valid target offering price
    ///  SM-IPO03: Rejection of already publicly traded company (duplicate IPO prevention)
    ///  SM-IPO04: Rejection of delisted or suspended company
    ///  SM-IPO05: Rejection of unregistered company ID
    ///  SM-IPO06: Rejection when offered shares exceed available unallocated treasury shares
    ///  SM-IPO07: Rejection of zero or negative offered shares
    ///  SM-IPO08: Rejection of out-of-bounds target offering price
    ///  SM-IPO09: Rejection of invalid calendar dates
    ///  SM-IPO10: Atomic failure guarantee: zero state or financial changes on rejection
    ///  SM-IPO11: Share supply conservation invariant across IPO
    ///  SM-IPO12: Capital raising and corporate treasury credit
    ///  SM-IPO13: Player-owned company financial integration (CreditCompanyCapital called with isPlayer = true)
    ///  SM-IPO14: NPC-owned company IPO leaves human player cash untouched
    ///  SM-IPO15: Underwriting fee calculation (proportional rate and minimum fee floor)
    ///  SM-IPO16: IpoQuote pre-flight validation and calculations
    ///  SM-IPO17: Persistence round-trip and duplicate IPO prevention after reload
    /// </summary>
    public static class StockMarketIpoTests
    {
        public static void Run(TestContext ctx)
        {
            Console.WriteLine("--- Running Stock Market IPO & Capital Raising Tests ---");

            Test_SM_IPO01_SuccessfulIpoAutoPrice(ctx);
            Test_SM_IPO02_SuccessfulIpoCustomPrice(ctx);
            Test_SM_IPO03_AlreadyPublicRejection(ctx);
            Test_SM_IPO04_DelistedOrSuspendedRejection(ctx);
            Test_SM_IPO05_UnregisteredCompanyRejection(ctx);
            Test_SM_IPO06_ExceedingTreasurySharesRejection(ctx);
            Test_SM_IPO07_InvalidShareQuantityRejection(ctx);
            Test_SM_IPO08_OutOfBoundsOfferingPrice(ctx);
            Test_SM_IPO09_InvalidDateRejection(ctx);
            Test_SM_IPO10_AtomicFailureGuarantee(ctx);
            Test_SM_IPO11_ShareSupplyConservation(ctx);
            Test_SM_IPO12_CapitalRaisingAndTreasuryCredit(ctx);
            Test_SM_IPO13_PlayerCompanyFinancialIntegration(ctx);
            Test_SM_IPO14_NpcCompanyIpoNoPlayerCash(ctx);
            Test_SM_IPO15_UnderwritingFeeCalculations(ctx);
            Test_SM_IPO16_IpoQuotePreFlight(ctx);
            Test_SM_IPO17_PersistenceAndDuplicatePrevention(ctx);
        }

        #region Mock Data Providers

        private sealed class MockIpoFinancialService : IStockFinancialService
        {
            public long Cash { get; set; } = 500_000L;
            public int PlayerId { get; set; } = 0;
            public List<(int CompanyId, long Amount, bool IsPlayer)> CapitalCredits { get; } = new List<(int, long, bool)>();
            public List<(long Amount, int Category)> Debits { get; } = new List<(long, int)>();
            public List<(long Amount, int Category)> Credits { get; } = new List<(long, int)>();

            public long GetPlayerMoney() => Cash;

            public void Pay(long amount, int category)
            {
                Cash -= amount;
                Debits.Add((amount, category));
            }

            public void Earn(long amount, int category)
            {
                Cash += amount;
                Credits.Add((amount, category));
            }

            public int GetPlayerDeveloperId() => PlayerId;

            public void CreditCompanyCapital(int companyId, long amount, bool isPlayerOwned)
            {
                CapitalCredits.Add((companyId, amount, isPlayerOwned));
                if (isPlayerOwned)
                {
                    Earn(amount, StockMarketManager.StockSaleIncomeCategory);
                }
            }
        }

        private sealed class MockIpoCompanyDataProvider : IVanillaCompanyDataProvider
        {
            public Dictionary<int, long> FirmenwertMap { get; } = new Dictionary<int, long>();
            public Dictionary<int, float> ReputationMap { get; } = new Dictionary<int, float>();
            public HashSet<int> PlayerCompanies { get; } = new HashSet<int>();

            public long GetFirmenwert(int companyId) =>
                FirmenwertMap.TryGetValue(companyId, out var val) ? val : 50_000_000L;

            public float GetReputation(int companyId) =>
                ReputationMap.TryGetValue(companyId, out var val) ? val : 2.5f;

            public bool IsPlayerCompany(int companyId) => PlayerCompanies.Contains(companyId);
            public bool IsCompanyActive(int companyId) => true;
        }

        private static StockCompany CreateUnlistedCompany(
            int companyId = 100,
            string name = "Pinnacle Interactive",
            string ticker = "PIN",
            long totalShares = 10_000_000L,
            decimal parValue = 1.00m)
        {
            return new StockCompany(
                companyId: companyId,
                companyName: name,
                tickerSymbol: ticker,
                totalShares: totalShares,
                sharePrice: parValue,
                parValue: parValue,
                listingStatus: StockListingStatus.Unlisted,
                floatShares: 0L,
                ipoYear: null,
                ipoMonth: null);
        }

        #endregion

        #region Tests

        private static void Test_SM_IPO01_SuccessfulIpoAutoPrice(TestContext ctx)
        {
            var companyProvider = new MockIpoCompanyDataProvider();
            companyProvider.FirmenwertMap[100] = 50_000_000L;
            var valuationService = new FundamentalValuationService(companyProvider);
            var finance = new MockIpoFinancialService();
            var manager = new StockMarketManager(valuationService, companyProvider, finance);

            var company = CreateUnlistedCompany(100, "Pinnacle Interactive", "PIN", totalShares: 10_000_000L);
            manager.RegisterCompany(company);

            // Founders own 6,000,000 shares (4,000,000 unallocated treasury shares remain)
            manager.AllocateInitialShares(100, ownerInvestorId: 10, ownerShares: 6_000_000L, floatShares: 0L, year: 1995, month: 1);

            // Launch IPO offering 2,000,000 treasury shares (passing targetOfferingPrice = 0 for auto-calculation)
            var result = manager.LaunchIpo(100, offeredShares: 2_000_000L, targetOfferingPrice: 0m, year: 2000, month: 6);

            ctx.Assert(result.Success, "SM-IPO01a", "LaunchIpo succeeds with auto-calculated pricing");
            ctx.Assert(company.ListingStatus == StockListingStatus.PubliclyTraded, "SM-IPO01b", "Listing status transitions to PubliclyTraded");
            ctx.Assert(company.IpoYear == 2000 && company.IpoMonth == 6, "SM-IPO01c", "IPO year and month recorded");
            ctx.Assert(company.FloatShares == 2_000_000L, "SM-IPO01d", "Float shares increased to 2,000,000");

            // Total circulating: 6,000,000 founder + 2,000,000 float = 8,000,000 shares.
            // 50,000,000 value / 8,000,000 shares = $6.25 per share.
            ctx.Assert(company.SharePrice == 6.25m, "SM-IPO01e", "Share price set to auto-calculated fair offering price ($6.25)");

            // Transaction recorded
            var tx = manager.Data.Transactions[manager.Data.Transactions.Count - 1];
            ctx.Assert(tx.TransactionType == StockTransactionType.IpoIssuance, "SM-IPO01f", "Transaction type is IpoIssuance");
            ctx.Assert(tx.ShareQuantity == 2_000_000L, "SM-IPO01g", "Transaction quantity is 2,000,000");
            ctx.Assert(tx.ExecutionPrice == 6.25m, "SM-IPO01h", "Transaction execution price matches offering price");
        }

        private static void Test_SM_IPO02_SuccessfulIpoCustomPrice(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var company = CreateUnlistedCompany(101, "Atlas Games", "ATL", totalShares: 5_000_000L);
            manager.RegisterCompany(company);

            manager.AllocateInitialShares(101, ownerInvestorId: 5, ownerShares: 3_000_000L, floatShares: 0L, year: 1998, month: 1);

            // Launch IPO with custom offering price $12.50
            var result = manager.LaunchIpo(101, offeredShares: 1_000_000L, targetOfferingPrice: 12.50m, year: 2002, month: 3);

            ctx.Assert(result.Success, "SM-IPO02a", "LaunchIpo succeeds with explicit target price");
            ctx.Assert(company.SharePrice == 12.50m, "SM-IPO02b", "Share price set to explicit offering price ($12.50)");
            ctx.Assert(company.FloatShares == 1_000_000L, "SM-IPO02c", "Float shares set to 1,000,000");
        }

        private static void Test_SM_IPO03_AlreadyPublicRejection(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var company = new StockCompany(103, "Public Corp", "PUB", 10_000_000L, 10.00m, listingStatus: StockListingStatus.PubliclyTraded, floatShares: 2_000_000L, ipoYear: 1999, ipoMonth: 5);
            manager.RegisterCompany(company);

            var result = manager.LaunchIpo(103, 1_000_000L, 10.00m, 2005, 1);
            ctx.Assert(!result.Success, "SM-IPO03a", "Cannot launch IPO for already publicly traded company");
            ctx.Assert(result.ErrorMessage.Contains("PubliclyTraded") || result.ErrorMessage.Contains("already completed"), "SM-IPO03b", "Error explains company is already public");
        }

        private static void Test_SM_IPO04_DelistedOrSuspendedRejection(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var delisted = new StockCompany(104, "Defunct Soft", "DEF", 5_000_000L, 0.50m, listingStatus: StockListingStatus.Delisted);
            manager.RegisterCompany(delisted);

            var resDelisted = manager.LaunchIpo(104, 500_000L, 1.00m, 2005, 1);
            ctx.Assert(!resDelisted.Success, "SM-IPO04a", "Cannot launch IPO for delisted company");

            var suspended = new StockCompany(105, "Suspended Soft", "SUS", 5_000_000L, 2.00m, listingStatus: StockListingStatus.Suspended);
            manager.RegisterCompany(suspended);

            var resSuspended = manager.LaunchIpo(105, 500_000L, 2.00m, 2005, 1);
            ctx.Assert(!resSuspended.Success, "SM-IPO04b", "Cannot launch IPO for suspended company");
        }

        private static void Test_SM_IPO05_UnregisteredCompanyRejection(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var result = manager.LaunchIpo(999, 100_000L, 5.00m, 2000, 1);
            ctx.Assert(!result.Success, "SM-IPO05a", "Cannot launch IPO for unregistered company ID");
            ctx.Assert(result.ErrorMessage.Contains("not registered"), "SM-IPO05b", "Error indicates company not registered");
        }

        private static void Test_SM_IPO06_ExceedingTreasurySharesRejection(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var company = CreateUnlistedCompany(106, "Tight Equity", "TEQ", totalShares: 1_000_000L);
            manager.RegisterCompany(company);

            // Founders own 900,000 shares; only 100,000 unallocated treasury shares remain
            manager.AllocateInitialShares(106, ownerInvestorId: 1, ownerShares: 900_000L, floatShares: 0L, year: 1990, month: 1);

            // Attempt to offer 200,000 shares
            var result = manager.LaunchIpo(106, offeredShares: 200_000L, targetOfferingPrice: 5.00m, year: 2000, month: 1);
            ctx.Assert(!result.Success, "SM-IPO06a", "Cannot offer more shares than available unissued treasury shares");
            ctx.Assert(result.ErrorMessage.Contains("exceeds available unallocated"), "SM-IPO06b", "Error details share shortage");
        }

        private static void Test_SM_IPO07_InvalidShareQuantityRejection(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var company = CreateUnlistedCompany(107, "Zero Offer", "ZOF", totalShares: 1_000_000L);
            manager.RegisterCompany(company);

            var resZero = manager.LaunchIpo(107, 0L, 5.00m, 2000, 1);
            ctx.Assert(!resZero.Success, "SM-IPO07a", "Zero offered shares rejected");

            var resNeg = manager.LaunchIpo(107, -500L, 5.00m, 2000, 1);
            ctx.Assert(!resNeg.Success, "SM-IPO07b", "Negative offered shares rejected");
        }

        private static void Test_SM_IPO08_OutOfBoundsOfferingPrice(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var company = CreateUnlistedCompany(108, "Penny Tech", "PEN", totalShares: 1_000_000L);
            manager.RegisterCompany(company);

            // Price < $0.01 (e.g. 0.005)
            var resTooLow = manager.LaunchIpo(108, 100_000L, 0.001m, 2000, 1);
            ctx.Assert(!resTooLow.Success, "SM-IPO08a", "Offering price below $0.01 rejected");

            // Price > $999,999.99
            var resTooHigh = manager.LaunchIpo(108, 100_000L, 1_000_000.00m, 2000, 1);
            ctx.Assert(!resTooHigh.Success, "SM-IPO08b", "Offering price above $999,999.99 rejected");
        }

        private static void Test_SM_IPO09_InvalidDateRejection(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var company = CreateUnlistedCompany(109, "Time Warp", "TMW", totalShares: 1_000_000L);
            manager.RegisterCompany(company);

            var resYear = manager.LaunchIpo(109, 100_000L, 5.00m, 1970, 1);
            ctx.Assert(!resYear.Success, "SM-IPO09a", "Year prior to 1976 rejected");

            var resMonth = manager.LaunchIpo(109, 100_000L, 5.00m, 2000, 13);
            ctx.Assert(!resMonth.Success, "SM-IPO09b", "Month > 12 rejected");
        }

        private static void Test_SM_IPO10_AtomicFailureGuarantee(TestContext ctx)
        {
            var finance = new MockIpoFinancialService();
            var manager = new StockMarketManager(financialService: finance);

            var company = CreateUnlistedCompany(110, "Atomic Shield", "ATS", totalShares: 2_000_000L);
            manager.RegisterCompany(company);
            manager.AllocateInitialShares(110, ownerInvestorId: 1, ownerShares: 1_000_000L, floatShares: 0L, year: 1995, month: 1);

            int txCountBefore = manager.Data.Transactions.Count;
            long cashBefore = finance.Cash;

            // Attempt invalid IPO (exceeding shares)
            var failResult = manager.LaunchIpo(110, offeredShares: 1_500_000L, targetOfferingPrice: 10.00m, year: 2000, month: 1);

            ctx.Assert(!failResult.Success, "SM-IPO10a", "Invalid IPO fails");
            ctx.Assert(company.ListingStatus == StockListingStatus.Unlisted, "SM-IPO10b", "Status remains Unlisted on failure");
            ctx.Assert(company.FloatShares == 0L, "SM-IPO10c", "Float shares remain 0 on failure");
            ctx.Assert(company.IpoYear == null, "SM-IPO10d", "IpoYear remains null on failure");
            ctx.Assert(company.TreasuryCash == 0L, "SM-IPO10e", "Treasury cash remains 0 on failure");
            ctx.Assert(finance.Cash == cashBefore, "SM-IPO10f", "Financial cash untouched on failure");
            ctx.Assert(manager.Data.Transactions.Count == txCountBefore, "SM-IPO10g", "Zero transactions logged on failure");
        }

        private static void Test_SM_IPO11_ShareSupplyConservation(TestContext ctx)
        {
            var manager = new StockMarketManager();
            long totalShares = 10_000_000L;
            long founderShares = 6_000_000L;
            long offeredShares = 2_500_000L;

            var company = CreateUnlistedCompany(111, "Conserve Equity", "CEQ", totalShares: totalShares);
            manager.RegisterCompany(company);
            manager.AllocateInitialShares(111, ownerInvestorId: 10, ownerShares: founderShares, floatShares: 0L, year: 1998, month: 1);

            // Pre-IPO supply check
            var distPre = manager.GetShareDistribution(111);
            long unallocatedPre = totalShares - distPre.AllocatedInvestorShares - distPre.FloatShares;
            ctx.Assert(distPre.AllocatedInvestorShares + distPre.FloatShares + unallocatedPre == totalShares, "SM-IPO11a", "Pre-IPO share supply matches total authorized shares");
            ctx.Assert(unallocatedPre == 4_000_000L, "SM-IPO11b", "Pre-IPO treasury is 4,000,000");

            // Execute IPO
            manager.LaunchIpo(111, offeredShares, 10.00m, 2002, 4);

            // Post-IPO supply check
            var distPost = manager.GetShareDistribution(111);
            long unallocatedPost = totalShares - distPost.AllocatedInvestorShares - distPost.FloatShares;
            ctx.Assert(distPost.FloatShares == 2_500_000L, "SM-IPO11c", "Float shares increased by 2,500,000");
            ctx.Assert(distPost.AllocatedInvestorShares == founderShares, "SM-IPO11d", "Founder allocated shares unchanged");
            ctx.Assert(unallocatedPost == 1_500_000L, "SM-IPO11e", "Unallocated treasury reduced by 2,500,000 to 1,500,000");
            ctx.Assert(distPost.AllocatedInvestorShares + distPost.FloatShares + unallocatedPost == totalShares, "SM-IPO11f", "Total authorized shares strictly conserved post-IPO");
        }

        private static void Test_SM_IPO12_CapitalRaisingAndTreasuryCredit(TestContext ctx)
        {
            var manager = new StockMarketManager();
            manager.IpoUnderwritingFeeRate = 0.05m; // 5% fee
            manager.MinIpoFee = 10_000m;

            var company = CreateUnlistedCompany(112, "Capital Corp", "CAP", totalShares: 5_000_000L);
            manager.RegisterCompany(company);
            manager.AllocateInitialShares(112, ownerInvestorId: 2, ownerShares: 2_000_000L, floatShares: 0L, year: 1999, month: 1);

            // Offer 1,000,000 shares @ $10.00 = $10,000,000 Gross.
            // 5% Underwriting fee = $500,000. Net Proceeds = $9,500,000.
            var result = manager.LaunchIpo(112, 1_000_000L, 10.00m, 2003, 5);

            ctx.Assert(result.Success, "SM-IPO12a", "IPO succeeds");
            ctx.Assert(company.TreasuryCash == 9_500_000L, "SM-IPO12b", "Company treasury cash credited $9,500,000 net capital");
        }

        private static void Test_SM_IPO13_PlayerCompanyFinancialIntegration(TestContext ctx)
        {
            var companyProvider = new MockIpoCompanyDataProvider();
            companyProvider.PlayerCompanies.Add(113); // Company 113 is player-owned

            var finance = new MockIpoFinancialService { Cash = 100_000L };
            var manager = new StockMarketManager(null, companyProvider, finance);
            manager.IpoUnderwritingFeeRate = 0.05m;

            var company = CreateUnlistedCompany(113, "Player Studio", "PLY", totalShares: 2_000_000L);
            manager.RegisterCompany(company);
            manager.AllocateInitialShares(113, ownerInvestorId: 0, ownerShares: 1_000_000L, floatShares: 0L, year: 1995, month: 1);

            // Offer 500,000 shares @ $20.00 = $10,000,000 gross. Net = $9,500,000.
            var result = manager.LaunchIpo(113, 500_000L, 20.00m, 2001, 8);

            ctx.Assert(result.Success, "SM-IPO13a", "Player studio IPO succeeds");
            ctx.Assert(finance.CapitalCredits.Count == 1, "SM-IPO13b", "CreditCompanyCapital called exactly once");
            ctx.Assert(finance.CapitalCredits[0].IsPlayer, "SM-IPO13c", "Flagged as player-owned company");
            ctx.Assert(finance.CapitalCredits[0].Amount == 9_500_000L, "SM-IPO13d", "Net capital credited to player studio ($9,500,000)");
            ctx.Assert(finance.Cash == 9_600_000L, "SM-IPO13e", "Player studio cash increased from $100k to $9.6M");
        }

        private static void Test_SM_IPO14_NpcCompanyIpoNoPlayerCash(TestContext ctx)
        {
            var companyProvider = new MockIpoCompanyDataProvider();
            // Company 114 is an NPC company (NOT in PlayerCompanies)

            var finance = new MockIpoFinancialService { Cash = 50_000L };
            var manager = new StockMarketManager(null, companyProvider, finance);

            var company = CreateUnlistedCompany(114, "NPC Soft", "NPC", totalShares: 2_000_000L);
            manager.RegisterCompany(company);
            manager.AllocateInitialShares(114, ownerInvestorId: 99, ownerShares: 1_000_000L, floatShares: 0L, year: 1995, month: 1);

            // Offer 500,000 shares @ $10.00
            var result = manager.LaunchIpo(114, 500_000L, 10.00m, 2001, 8);

            ctx.Assert(result.Success, "SM-IPO14a", "NPC IPO succeeds");
            ctx.Assert(finance.Cash == 50_000L, "SM-IPO14b", "Human player cash completely untouched during NPC IPO");
            ctx.Assert(finance.Credits.Count == 0, "SM-IPO14c", "Zero player credits recorded");
            ctx.Assert(company.TreasuryCash > 0L, "SM-IPO14d", "NPC company treasury cash credited internally");
        }

        private static void Test_SM_IPO15_UnderwritingFeeCalculations(TestContext ctx)
        {
            var manager = new StockMarketManager();
            manager.IpoUnderwritingFeeRate = 0.05m; // 5%
            manager.MinIpoFee = 10_000m;           // $10,000 min

            var company = CreateUnlistedCompany(115, "Fee Test", "FEE", totalShares: 1_000_000L);
            manager.RegisterCompany(company);

            // 1. Proportional fee: 100,000 shares * $10 = $1,000,000 gross. 5% fee = $50,000 > $10,000.
            var qLarge = manager.GetIpoQuote(115, 100_000L, 10.00m);
            ctx.Assert(qLarge.UnderwritingFee == 50_000.00m, "SM-IPO15a", "Proportional 5% fee applied ($50,000)");
            ctx.Assert(qLarge.NetProceeds == 950_000.00m, "SM-IPO15b", "Net proceeds are $950,000");

            // 2. Minimum fee floor: 10,000 shares * $10 = $100,000 gross. 5% = $5,000 < $10,000 min floor -> fee = $10,000.
            var qSmall = manager.GetIpoQuote(115, 10_000L, 10.00m);
            ctx.Assert(qSmall.UnderwritingFee == 10_000.00m, "SM-IPO15c", "Minimum fee floor applied ($10,000)");
            ctx.Assert(qSmall.NetProceeds == 90_000.00m, "SM-IPO15d", "Net proceeds after min fee floor are $90,000");
        }

        private static void Test_SM_IPO16_IpoQuotePreFlight(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var company = CreateUnlistedCompany(116, "Quote Corp", "QTE", totalShares: 2_000_000L);
            manager.RegisterCompany(company);
            manager.AllocateInitialShares(116, ownerInvestorId: 1, ownerShares: 1_500_000L, floatShares: 0L, year: 1990, month: 1);

            // Valid quote
            var qValid = manager.GetIpoQuote(116, 400_000L, 8.00m);
            ctx.Assert(qValid.CanLaunch, "SM-IPO16a", "Quote is eligible to launch");
            ctx.Assert(qValid.UnallocatedShares == 500_000L, "SM-IPO16b", "Unallocated shares reported accurately (500k)");
            ctx.Assert(qValid.GrossProceeds == 3_200_000.00m, "SM-IPO16c", "Gross proceeds is $3.2M");

            // Quote exceeding unallocated treasury
            var qOver = manager.GetIpoQuote(116, 600_000L, 8.00m);
            ctx.Assert(!qOver.CanLaunch, "SM-IPO16d", "Quote exceeding treasury shares cannot launch");
            ctx.Assert(qOver.ReasonCannotLaunch.Contains("exceeds available unallocated"), "SM-IPO16e", "Reason specifies treasury shortage");
        }

        private static void Test_SM_IPO17_PersistenceAndDuplicatePrevention(TestContext ctx)
        {
            var manager1 = new StockMarketManager();
            var company = CreateUnlistedCompany(117, "Persistent Games", "PER", totalShares: 5_000_000L);
            manager1.RegisterCompany(company);
            manager1.AllocateInitialShares(117, ownerInvestorId: 3, ownerShares: 3_000_000L, floatShares: 0L, year: 1999, month: 1);

            manager1.LaunchIpo(117, offeredShares: 1_000_000L, targetOfferingPrice: 15.00m, year: 2004, month: 9);

            // Serialize
            JToken serialized = manager1.SaveData();

            // Rehydrate
            var manager2 = new StockMarketManager();
            manager2.LoadData(serialized);

            var rehydrated = manager2.GetCompany(117);
            ctx.Assert(rehydrated != null, "SM-IPO17a", "Company rehydrated successfully");
            ctx.Assert(rehydrated.ListingStatus == StockListingStatus.PubliclyTraded, "SM-IPO17b", "PubliclyTraded status preserved");
            ctx.Assert(rehydrated.IpoYear == 2004 && rehydrated.IpoMonth == 9, "SM-IPO17c", "IPO date preserved (2004/09)");
            ctx.Assert(rehydrated.FloatShares == 1_000_000L, "SM-IPO17d", "Float shares preserved (1,000,000)");
            ctx.Assert(rehydrated.TreasuryCash > 0L, "SM-IPO17e", "Treasury cash preserved across serialization");

            // Attempt duplicate IPO on rehydrated company
            var duplicateResult = manager2.LaunchIpo(117, 500_000L, 15.00m, 2005, 1);
            ctx.Assert(!duplicateResult.Success, "SM-IPO17f", "Duplicate IPO rejected after rehydration");
            ctx.Assert(duplicateResult.ErrorMessage.Contains("Duplicate IPOs are prevented"), "SM-IPO17g", "Error message flags duplicate IPO");
        }

        #endregion
    }
}

