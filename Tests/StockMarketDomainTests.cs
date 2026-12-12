using System;
using System.Collections.Generic;
using MGT2_OverhaulMod.Systems.StockMarket;
using MGT2_OverhaulMod.Systems.StockMarket.Models;
using MGT2_OverhaulMod.Systems.StockMarket.Models.Enums;
using Newtonsoft.Json.Linq;
using static MGT2_OverhaulMod.Tests.TestRunner;

namespace MGT2_OverhaulMod.Tests
{
    /// <summary>
    /// Phase 4 — Step 2: Stock Market Domain Models & Share Ledger Tests.
    ///
    /// Tests:
    ///  SM-01: Company Model Validation invariants
    ///  SM-02: Company Registration in ledger
    ///  SM-03: StockHolding & SharePortfolio validation and duplicate prevention
    ///  SM-04: Initial Share Allocation between owner and public float
    ///  SM-05: Excessive & Invalid Allocation Checks (bounds enforcement)
    ///  SM-06: Share Distribution Query (float, allocated, unallocated, sorted holders)
    ///  SM-07: Ownership Percentage Calculation precision
    ///  SM-08: Ownership Tier Calculations (None, Minority, Significant, Controlling, FullOwnership)
    ///  SM-09: Multiple Shareholders Ledger integrity
    ///  SM-10: Multi-Company Portfolio management
    ///  SM-11: ValidateShareAllocation operation
    ///  SM-12: Empty Portfolio and Unlisted Company graceful query handling
    ///  SM-13: SaveData Serialization & Deserialization round-trip
    ///  SM-14: SaveData Referential Integrity Validation (detects orphaned holdings and share overflows)
    ///  SM-15: ModSystem & SaveData Lifecycle integration
    /// </summary>
    public static class StockMarketDomainTests
    {
        public static void Run(TestContext ctx)
        {
            Console.WriteLine("--- Running Stock Market Domain & Ledger Tests ---");

            TestCompanyModelValidation(ctx);
            TestCompanyRegistration(ctx);
            TestHoldingAndPortfolio(ctx);
            TestInitialShareAllocation(ctx);
            TestExcessiveAndInvalidAllocation(ctx);
            TestShareDistributionQuery(ctx);
            TestOwnershipPercentageCalculation(ctx);
            TestOwnershipTierCalculations(ctx);
            TestMultipleShareholders(ctx);
            TestMultiCompanyPortfolio(ctx);
            TestValidateShareAllocation(ctx);
            TestEmptyPortfolioAndUnlistedQueries(ctx);
            TestSaveDataRoundTrip(ctx);
            TestReferentialIntegrityValidation(ctx);
            TestLifecycleAndModSystem(ctx);
            TestPortfolioEncapsulation(ctx);
        }

        private static void TestCompanyModelValidation(TestContext ctx)
        {
            // Valid company
            var valid = new StockCompany(1, "Valve Software", "VLV", 10_000_000L, 50.0m, 1.0m, StockListingStatus.PubliclyTraded, 2_000_000L, 2004, 11);
            Assert(valid.IsValid(out var err1), "SM-01a: Valid company passes validation");
            Assert(err1 == null, "SM-01b: Error is null on valid company");
            Assert(valid.MarketCapitalization == 500_000_000m, "SM-01c: Market cap is TotalShares * SharePrice");

            // Negative CompanyId rejected by constructor
            bool threwNegId = false;
            try { new StockCompany(-1, "Bad", "BAD", 1000L, 10m); } catch (ArgumentOutOfRangeException) { threwNegId = true; }
            Assert(threwNegId, "SM-01d: Constructor rejects negative CompanyId");

            // Zero TotalShares rejected by constructor
            bool threwZeroShares = false;
            try { new StockCompany(2, "Zero", "ZER", 0L, 10m); } catch (ArgumentOutOfRangeException) { threwZeroShares = true; }
            Assert(threwZeroShares, "SM-01e: Constructor rejects zero TotalShares");

            // FloatShares > TotalShares rejected by constructor
            bool threwExcessFloat = false;
            try { new StockCompany(3, "Excess", "EXC", 1000L, 10m, floatShares: 1500L); } catch (ArgumentOutOfRangeException) { threwExcessFloat = true; }
            Assert(threwExcessFloat, "SM-01f: Constructor rejects FloatShares exceeding TotalShares");

            // Negative SharePrice rejected by constructor
            bool threwNegPrice = false;
            try { new StockCompany(4, "NegPrice", "NEG", 1000L, -5m); } catch (ArgumentOutOfRangeException) { threwNegPrice = true; }
            Assert(threwNegPrice, "SM-01g: Constructor rejects negative SharePrice");
        }

        private static void TestCompanyRegistration(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var comp = new StockCompany(101, "Nintendo", "NTD", 100_000_000L, 65.50m, 10.0m, StockListingStatus.PubliclyTraded, 30_000_000L, 1983, 7);

            var regRes = manager.RegisterCompany(comp);
            Assert(regRes.Success, "SM-02a: RegisterCompany succeeds for valid company");
            Assert(manager.IsCompanyRegistered(101), "SM-02b: IsCompanyRegistered returns true");

            var fetched = manager.GetCompany(101);
            Assert(fetched != null && fetched.CompanyName == "Nintendo", "SM-02c: GetCompany returns registered model");

            // Duplicate registration fails
            var dupRes = manager.RegisterCompany(comp);
            Assert(!dupRes.Success, "SM-02d: Duplicate company registration is rejected");
            Assert(dupRes.ErrorMessage.Contains("already registered"), "SM-02e: Error message notes duplicate registration");

            // Null company fails
            var nullRes = manager.RegisterCompany(null);
            Assert(!nullRes.Success, "SM-02f: Null company registration is rejected");
        }

        private static void TestHoldingAndPortfolio(TestContext ctx)
        {
            var portfolio = new SharePortfolio(0, "Player Studio");
            Assert(portfolio.InvestorId == 0, "SM-03a: InvestorId is preserved");
            Assert(portfolio.GetShares(101) == 0L, "SM-03b: Initial shares for company is 0");
            Assert(!portfolio.HasHolding(101), "SM-03c: HasHolding is false when 0 shares");

            // Set shares
            portfolio.SetShares(101, 500_000L, 10.0m);
            Assert(portfolio.GetShares(101) == 500_000L, "SM-03d: SetShares updates share count");
            Assert(portfolio.HasHolding(101), "SM-03e: HasHolding is true after SetShares");
            Assert(portfolio.Holdings.Count == 1, "SM-03f: Exactly one holding entry exists");

            // Setting shares again updates existing holding (prevents duplicate holdings)
            portfolio.SetShares(101, 750_000L, 12.0m);
            Assert(portfolio.GetShares(101) == 750_000L, "SM-03g: SetShares updates existing holding without duplicate");
            Assert(portfolio.Holdings.Count == 1, "SM-03h: Still exactly 1 holding entry (no duplicate)");

            // Add shares
            portfolio.AddShares(101, 250_000L);
            Assert(portfolio.GetShares(101) == 1_000_000L, "SM-03i: AddShares increments share count");

            // Remove partial shares
            portfolio.RemoveShares(101, 400_000L);
            Assert(portfolio.GetShares(101) == 600_000L, "SM-03j: RemoveShares decrements share count");

            // Remove all remaining shares removes holding entry
            portfolio.RemoveShares(101, 600_000L);
            Assert(portfolio.GetShares(101) == 0L, "SM-03k: Shares is 0 after full removal");
            Assert(!portfolio.HasHolding(101), "SM-03l: HasHolding is false after full removal");
            Assert(portfolio.Holdings.Count == 0, "SM-03m: Holding removed from dictionary when empty");

            // Removing more shares than held throws
            portfolio.SetShares(102, 100L);
            bool threwOverRemove = false;
            try { portfolio.RemoveShares(102, 200L); } catch (InvalidOperationException) { threwOverRemove = true; }
            Assert(threwOverRemove, "SM-03n: RemoveShares throws when removing more than owned");
        }

        private static void TestInitialShareAllocation(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var company = new StockCompany(201, "Sega Enterprises", "SEG", 10_000_000L, 25.0m, 5.0m);
            manager.RegisterCompany(company);

            // Allocate 8,000,000 to founder (investor 10) and 2,000,000 to public float
            var allocRes = manager.AllocateInitialShares(201, 10, 8_000_000L, 2_000_000L, 1985, 3);
            Assert(allocRes.Success, "SM-04a: AllocateInitialShares succeeds");

            var updatedCompany = manager.GetCompany(201);
            Assert(updatedCompany.FloatShares == 2_000_000L, "SM-04b: Company FloatShares set to 2,000,000");

            var portfolio = manager.GetPortfolio(10);
            Assert(portfolio.GetShares(201) == 8_000_000L, "SM-04c: Founder portfolio has 8,000,000 shares");

            // Check transactions generated
            Assert(manager.Data.Transactions.Count == 2, "SM-04d: Exactly 2 initial transactions recorded");
            var tx1 = manager.Data.Transactions[0];
            Assert(tx1.TransactionType == StockTransactionType.InitialIssuance, "SM-04e: Tx 1 is InitialIssuance");
            Assert(tx1.BuyerId == 10 && tx1.ShareQuantity == 8_000_000L, "SM-04f: Tx 1 details match owner allocation");

            var tx2 = manager.Data.Transactions[1];
            Assert(tx2.TransactionType == StockTransactionType.FloatAllocation, "SM-04g: Tx 2 is FloatAllocation");
            Assert(tx2.ShareQuantity == 2_000_000L, "SM-04h: Tx 2 details match float allocation");
        }

        private static void TestExcessiveAndInvalidAllocation(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var company = new StockCompany(301, "Capcom", "CAP", 1_000_000L, 20.0m);
            manager.RegisterCompany(company);

            // Allocation exceeding TotalShares
            var excessRes = manager.AllocateInitialShares(301, 1, 800_000L, 300_000L, 1990, 1); // 1.1M > 1.0M
            Assert(!excessRes.Success, "SM-05a: Allocation exceeding TotalShares is rejected");
            Assert(excessRes.ErrorMessage.Contains("exceeds total authorized shares"), "SM-05b: Error mentions exceeding authorized shares");

            // Negative owner shares
            var negOwnerRes = manager.AllocateInitialShares(301, 1, -100L, 100_000L, 1990, 1);
            Assert(!negOwnerRes.Success, "SM-05c: Negative owner shares rejected");

            // Negative float shares
            var negFloatRes = manager.AllocateInitialShares(301, 1, 100_000L, -500L, 1990, 1);
            Assert(!negFloatRes.Success, "SM-05d: Negative float shares rejected");

            // Unregistered company
            var unregRes = manager.AllocateInitialShares(999, 1, 500_000L, 100_000L, 1990, 1);
            Assert(!unregRes.Success, "SM-05e: Unregistered company allocation rejected");

            // Invalid month
            var badMonthRes = manager.AllocateInitialShares(301, 1, 500_000L, 100_000L, 1990, 13);
            Assert(!badMonthRes.Success, "SM-05f: Invalid month rejected");
        }

        private static void TestShareDistributionQuery(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var company = new StockCompany(401, "Square Enix", "SQE", 10_000_000L, 40.0m);
            manager.RegisterCompany(company);

            // Initially before allocation
            var initialDist = manager.GetShareDistribution(401);
            Assert(initialDist != null, "SM-06a: Distribution exists for registered company");
            Assert(initialDist.TotalShares == 10_000_000L, "SM-06b: Total shares matches");
            Assert(initialDist.FloatShares == 0L, "SM-06c: Initial float is 0");
            Assert(initialDist.AllocatedInvestorShares == 0L, "SM-06d: Initial allocated shares is 0");
            Assert(initialDist.UnallocatedShares == 10_000_000L, "SM-06e: All shares initially unallocated");
            Assert(initialDist.Shareholders.Count == 0, "SM-06f: Zero initial shareholders");

            // Unregistered company returns null
            Assert(manager.GetShareDistribution(999) == null, "SM-06g: Unregistered company returns null distribution");

            // Allocate 6M to founder, 2M to float, 2M remaining in treasury
            manager.AllocateInitialShares(401, 100, 6_000_000L, 2_000_000L, 1992, 5);

            var postDist = manager.GetShareDistribution(401);
            Assert(postDist.FloatShares == 2_000_000L, "SM-06h: Float shares is 2,000,000");
            Assert(postDist.FloatPercentage == 20.0m, "SM-06i: Float percentage is 20.0%");
            Assert(postDist.AllocatedInvestorShares == 6_000_000L, "SM-06j: Allocated investor shares is 6,000,000");
            Assert(postDist.AllocatedInvestorPercentage == 60.0m, "SM-06k: Allocated investor percentage is 60.0%");
            Assert(postDist.UnallocatedShares == 2_000_000L, "SM-06l: Unallocated shares is 2,000,000");
            Assert(postDist.UnallocatedPercentage == 20.0m, "SM-06m: Unallocated percentage is 20.0%");
            Assert(postDist.Shareholders.Count == 1, "SM-06n: 1 shareholder registered");
            Assert(postDist.Shareholders[0].InvestorId == 100, "SM-06o: Shareholder is investor 100");
            Assert(postDist.Shareholders[0].OwnershipPercentage == 60.0m, "SM-06p: Shareholder has 60.0% ownership");
            Assert(postDist.Shareholders[0].Tier == ShareholderTier.Controlling, "SM-06q: 60% ownership is Controlling tier");
        }

        private static void TestOwnershipPercentageCalculation(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var company = new StockCompany(501, "Konami", "KNM", 4_000_000L, 15.0m);
            manager.RegisterCompany(company);
            manager.AllocateInitialShares(501, 1, 1_000_000L, 1_000_000L, 1980, 1);

            // 1,000,000 / 4,000,000 = 25.0%
            decimal pct = manager.CalculateOwnershipPercentage(501, 1);
            Assert(pct == 25.0m, "SM-07a: Exactly 25.0% calculated");

            // Non-shareholder has 0%
            decimal zeroPct = manager.CalculateOwnershipPercentage(501, 999);
            Assert(zeroPct == 0.0m, "SM-07b: Non-shareholder has 0.0%");

            // Unlisted company returns 0%
            decimal unlistedPct = manager.CalculateOwnershipPercentage(999, 1);
            Assert(unlistedPct == 0.0m, "SM-07c: Unregistered company returns 0.0%");
        }

        private static void TestOwnershipTierCalculations(TestContext ctx)
        {
            // 0% -> None
            Assert(ShareholderTierCalculator.CalculateTier(0m) == ShareholderTier.None, "SM-08a: 0% is None");
            Assert(ShareholderTierCalculator.CalculateTier(-5m) == ShareholderTier.None, "SM-08b: Negative is None");

            // Below 25% -> Minority
            Assert(ShareholderTierCalculator.CalculateTier(0.01m) == ShareholderTier.Minority, "SM-08c: 0.01% is Minority");
            Assert(ShareholderTierCalculator.CalculateTier(15.5m) == ShareholderTier.Minority, "SM-08d: 15.5% is Minority");
            Assert(ShareholderTierCalculator.CalculateTier(24.999m) == ShareholderTier.Minority, "SM-08e: 24.999% is Minority");

            // 25% to 49.999% -> Significant
            Assert(ShareholderTierCalculator.CalculateTier(25.0m) == ShareholderTier.Significant, "SM-08f: 25.0% is Significant");
            Assert(ShareholderTierCalculator.CalculateTier(35.0m) == ShareholderTier.Significant, "SM-08g: 35.0% is Significant");
            Assert(ShareholderTierCalculator.CalculateTier(49.999m) == ShareholderTier.Significant, "SM-08h: 49.999% is Significant");

            // 50% to 99.999% -> Controlling
            Assert(ShareholderTierCalculator.CalculateTier(50.0m) == ShareholderTier.Controlling, "SM-08i: 50.0% is Controlling");
            Assert(ShareholderTierCalculator.CalculateTier(75.0m) == ShareholderTier.Controlling, "SM-08j: 75.0% is Controlling");
            Assert(ShareholderTierCalculator.CalculateTier(99.999m) == ShareholderTier.Controlling, "SM-08k: 99.999% is Controlling");

            // 100% -> FullOwnership
            Assert(ShareholderTierCalculator.CalculateTier(100.0m) == ShareholderTier.FullOwnership, "SM-08l: 100.0% is FullOwnership");
        }

        private static void TestMultipleShareholders(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var company = new StockCompany(601, "Atari Corp", "ATR", 1_000_000L, 10.0m);
            manager.RegisterCompany(company);

            // Investor 1: 400,000 (40% - Significant)
            manager.AllocateInitialShares(601, 1, 400_000L, 200_000L, 1978, 6);

            // Investor 2: 300,000 (30% - Significant)
            var p2 = manager.GetPortfolio(2);
            p2.SetShares(601, 300_000L);
            manager.Data.Portfolios[2] = p2;

            // Investor 3: 100,000 (10% - Minority)
            var p3 = manager.GetPortfolio(3);
            p3.SetShares(601, 100_000L);
            manager.Data.Portfolios[3] = p3;

            var dist = manager.GetShareDistribution(601);
            Assert(dist.Shareholders.Count == 3, "SM-09a: Exactly 3 shareholders in distribution");
            Assert(dist.AllocatedInvestorShares == 800_000L, "SM-09b: 800,000 investor shares allocated");
            Assert(dist.FloatShares == 200_000L, "SM-09c: 200,000 float shares");
            Assert(dist.UnallocatedShares == 0L, "SM-09d: 0 unallocated shares");

            // Verification of sorting: order must be Investor 1 (40%), Investor 2 (30%), Investor 3 (10%)
            Assert(dist.Shareholders[0].InvestorId == 1 && dist.Shareholders[0].OwnershipPercentage == 40.0m, "SM-09e: First holder is Investor 1 (40%)");
            Assert(dist.Shareholders[0].Tier == ShareholderTier.Significant, "SM-09f: Investor 1 is Significant tier");

            Assert(dist.Shareholders[1].InvestorId == 2 && dist.Shareholders[1].OwnershipPercentage == 30.0m, "SM-09g: Second holder is Investor 2 (30%)");
            Assert(dist.Shareholders[1].Tier == ShareholderTier.Significant, "SM-09h: Investor 2 is Significant tier");

            Assert(dist.Shareholders[2].InvestorId == 3 && dist.Shareholders[2].OwnershipPercentage == 10.0m, "SM-09i: Third holder is Investor 3 (10%)");
            Assert(dist.Shareholders[2].Tier == ShareholderTier.Minority, "SM-09j: Investor 3 is Minority tier");
        }

        private static void TestMultiCompanyPortfolio(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var compA = new StockCompany(701, "Studio Alpha", "ALP", 1_000_000L, 10m);
            var compB = new StockCompany(702, "Studio Beta", "BET", 2_000_000L, 20m);
            var compC = new StockCompany(703, "Studio Gamma", "GAM", 3_000_000L, 30m);

            manager.RegisterCompany(compA);
            manager.RegisterCompany(compB);
            manager.RegisterCompany(compC);

            int playerInvestorId = 0;
            var portfolio = manager.GetPortfolio(playerInvestorId);
            portfolio.SetShares(701, 100_000L);
            portfolio.SetShares(702, 200_000L);
            portfolio.SetShares(703, 300_000L);
            manager.Data.Portfolios[playerInvestorId] = portfolio;

            var fetched = manager.GetPortfolio(playerInvestorId);
            Assert(fetched.Holdings.Count == 3, "SM-10a: Portfolio has 3 distinct company holdings");
            Assert(fetched.GetShares(701) == 100_000L, "SM-10b: 100,000 shares in Alpha");
            Assert(fetched.GetShares(702) == 200_000L, "SM-10c: 200,000 shares in Beta");
            Assert(fetched.GetShares(703) == 300_000L, "SM-10d: 300,000 shares in Gamma");
            Assert(fetched.GetShares(999) == 0L, "SM-10e: 0 shares in unheld company");
        }

        private static void TestValidateShareAllocation(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var company = new StockCompany(801, "Bandai", "BAN", 1_000_000L, 15m, floatShares: 200_000L);
            manager.RegisterCompany(company);

            // Valid allocation: 500,000 shares (500k + 200k float = 700k <= 1M)
            var validRes = manager.ValidateShareAllocation(801, 1, 500_000L);
            Assert(validRes.Success, "SM-11a: 500,000 shares allocation validates successfully");

            // Excessive allocation: 900,000 shares (900k + 200k float = 1.1M > 1M)
            var invalidRes = manager.ValidateShareAllocation(801, 1, 900_000L);
            Assert(!invalidRes.Success, "SM-11b: 900,000 shares allocation is rejected by validation");
            Assert(invalidRes.ErrorMessage.Contains("exceed"), "SM-11c: Error message explains share limit exceeded");

            // Zero share quantity rejected
            var zeroRes = manager.ValidateShareAllocation(801, 1, 0L);
            Assert(!zeroRes.Success, "SM-11d: Zero share quantity is rejected");

            // Negative share quantity rejected
            var negRes = manager.ValidateShareAllocation(801, 1, -50L);
            Assert(!negRes.Success, "SM-11e: Negative share quantity is rejected");

            // Unregistered company rejected
            var unregRes = manager.ValidateShareAllocation(999, 1, 100L);
            Assert(!unregRes.Success, "SM-11f: Unregistered company is rejected");
        }

        private static void TestEmptyPortfolioAndUnlistedQueries(TestContext ctx)
        {
            var manager = new StockMarketManager();

            // Querying a portfolio that was never populated returns a safe empty portfolio
            var emptyPortfolio = manager.GetPortfolio(42);
            Assert(emptyPortfolio != null, "SM-12a: GetPortfolio returns non-null for empty portfolio");
            Assert(emptyPortfolio.Holdings.Count == 0, "SM-12b: Empty portfolio has 0 holdings");
            Assert(emptyPortfolio.GetShares(1) == 0L, "SM-12c: GetShares on empty portfolio returns 0");
            Assert(!emptyPortfolio.HasHolding(1), "SM-12d: HasHolding on empty portfolio returns false");

            // Querying distribution for unregistered company returns null
            Assert(manager.GetShareDistribution(777) == null, "SM-12e: GetShareDistribution returns null for unregistered company");
            Assert(manager.GetCompany(777) == null, "SM-12f: GetCompany returns null for unregistered company");
            Assert(!manager.IsCompanyRegistered(777), "SM-12g: IsCompanyRegistered is false for unregistered company");
        }

        private static void TestSaveDataRoundTrip(TestContext ctx)
        {
            var manager1 = new StockMarketManager();
            var comp = new StockCompany(901, "Electronic Arts", "EA", 50_000_000L, 35.0m, 1.0m, StockListingStatus.PubliclyTraded, 15_000_000L, 1982, 5);
            manager1.RegisterCompany(comp);
            manager1.AllocateInitialShares(901, 0, 25_000_000L, 15_000_000L, 1982, 5);

            // Serialize to JToken
            JToken token = manager1.SaveData();
            Assert(token != null, "SM-13a: SaveData produces non-null JToken");

            // Rehydrate in fresh manager
            var manager2 = new StockMarketManager();
            manager2.LoadData(token);

            Assert(manager2.IsCompanyRegistered(901), "SM-13b: Company 901 restored in rehydrated manager");
            var restoredComp = manager2.GetCompany(901);
            Assert(restoredComp.CompanyName == "Electronic Arts", "SM-13c: Company name preserved");
            Assert(restoredComp.TotalShares == 50_000_000L, "SM-13d: Total shares preserved");
            Assert(restoredComp.FloatShares == 15_000_000L, "SM-13e: Float shares preserved");
            Assert(restoredComp.ListingStatus == StockListingStatus.PubliclyTraded, "SM-13f: Listing status preserved");
            Assert(restoredComp.IpoYear == 1982 && restoredComp.IpoMonth == 5, "SM-13g: IPO date preserved");

            var restoredPortfolio = manager2.GetPortfolio(0);
            Assert(restoredPortfolio.GetShares(901) == 25_000_000L, "SM-13h: Investor 0 shares preserved (25,000,000)");

            decimal restoredPct = manager2.CalculateOwnershipPercentage(901, 0);
            Assert(restoredPct == 50.0m, "SM-13i: Restored ownership percentage is 50.0%");
            Assert(manager2.GetOwnershipTier(901, 0) == ShareholderTier.Controlling, "SM-013j: Restored tier is Controlling");

            Assert(manager2.Data.Transactions.Count == 2, "SM-13k: Transaction history restored");
            Assert(manager2.Data.NextTransactionId == 3L, "SM-13l: NextTransactionId counter preserved");
        }

        private static void TestReferentialIntegrityValidation(TestContext ctx)
        {
            var data = StockMarketSaveData.CreateDefault();
            var comp = new StockCompany(1001, "Ubisoft", "UBI", 10_000_000L, 22.0m, floatShares: 2_000_000L);
            data.Companies[1001] = comp;

            var portfolio = new SharePortfolio(1, "Founder");
            portfolio.SetShares(1001, 8_000_000L);
            data.Portfolios[1] = portfolio;

            // Clean state passes validation
            var cleanErrors = data.Validate();
            Assert(cleanErrors.Count == 0, "SM-14a: Clean save data has 0 validation errors");

            // Introduce orphaned holding (references non-existent company 9999)
            portfolio.SetShares(9999, 1000L);
            var orphanErrors = data.Validate();
            Assert(orphanErrors.Count == 1, "SM-14b: Exactly 1 error detected for orphaned holding");
            Assert(orphanErrors[0].Contains("unlisted/unregistered"), "SM-14c: Error describes unregistered company");

            // Remove orphan, introduce share overflow (allocated 9M + float 2M = 11M > 10M total)
            portfolio.SetShares(9999, 0L);
            portfolio.SetShares(1001, 9_000_000L);
            var overflowErrors = data.Validate();
            Assert(overflowErrors.Count == 1, "SM-14d: Exactly 1 error detected for share limit overflow");
            Assert(overflowErrors[0].Contains("exceeds total authorized shares"), "SM-14e: Error describes share overflow");
        }

        private static void TestLifecycleAndModSystem(TestContext ctx)
        {
            var manager = new StockMarketManager();
            Assert(manager.Id == "StockMarket.Manager", "SM-15a: Id matches contract");
            Assert(manager.Name == "Stock Market Manager", "SM-15b: Name matches contract");
            Assert(manager.SaveKey == "StockMarket", "SM-15c: SaveKey matches persistence key");
            Assert(!manager.IsInitialized, "SM-15d: IsInitialized false before Initialize()");

            manager.Initialize();
            Assert(manager.IsInitialized, "SM-15e: IsInitialized true after Initialize()");

            // Register some data, then test OnNewGame resets state
            manager.RegisterCompany(new StockCompany(1, "Test", "TST", 1000L, 10m));
            Assert(manager.IsCompanyRegistered(1), "SM-15f: Company registered");

            manager.OnNewGame();
            Assert(!manager.IsCompanyRegistered(1), "SM-15g: OnNewGame resets state (company cleared)");
            Assert(manager.Data.Portfolios.Count == 0, "SM-15h: Portfolios cleared on new game");

            manager.OnShutdown();
            Assert(!manager.IsInitialized, "SM-15i: IsInitialized false after OnShutdown()");
        }

        private static void TestPortfolioEncapsulation(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var comp = new StockCompany(500, "Secure Games", "SEC", 1_000_000L, 50m, parValue: 5m);
            manager.RegisterCompany(comp);
            manager.AllocateInitialShares(500, 1, 400_000L, 100_000L, 1990, 1);

            // Verify baseline
            var initial = manager.GetPortfolio(1);
            Assert(initial.GetShares(500) == 400_000L, "SM-16a: Baseline shares verified");

            // 1. Modifying returned portfolio shares does not affect internal holdings
            initial.SetShares(500, 999_999L);
            var check1 = manager.GetPortfolio(1);
            Assert(check1.GetShares(500) == 400_000L, "SM-16b: Mutating shares on returned portfolio does not affect internal state");

            // 2. Adding shares to returned portfolio does not affect internal state
            initial.AddShares(500, 200_000L);
            var check2 = manager.GetPortfolio(1);
            Assert(check2.GetShares(500) == 400_000L, "SM-16c: AddShares on returned portfolio does not affect internal state");

            // 3. Adding a new company holding to returned portfolio does not affect internal state
            initial.SetShares(999, 50_000L);
            var check3 = manager.GetPortfolio(1);
            Assert(!check3.HasHolding(999), "SM-16d: Adding new company holding to returned portfolio does not affect internal state");
            Assert(check3.GetShares(999) == 0L, "SM-16e: New company shares remain 0 internally");

            // 4. Removing a holding from returned portfolio does not affect internal state
            initial.RemoveShares(500, 400_000L);
            var check4 = manager.GetPortfolio(1);
            Assert(check4.HasHolding(500), "SM-16f: Removing holding from returned portfolio does not affect internal state");
            Assert(check4.GetShares(500) == 400_000L, "SM-16g: Internal shares remain intact at 400,000");

            // 5. Modifying returned StockHolding object directly does not affect internal object
            var holding = check4.GetHolding(500);
            holding.Shares = 1L;
            holding.AverageCostBasis = 9999m;
            var check5 = manager.GetPortfolio(1);
            Assert(check5.GetHolding(500).Shares == 400_000L, "SM-16h: Modifying StockHolding.Shares does not mutate internal holding");
            Assert(check5.GetHolding(500).AverageCostBasis == 5m, "SM-16i: Modifying StockHolding.AverageCostBasis does not mutate internal holding");

            // 6. Repeated calls return independent copies
            var copy1 = manager.GetPortfolio(1);
            var copy2 = manager.GetPortfolio(1);
            Assert(!ReferenceEquals(copy1, copy2), "SM-16j: Repeated GetPortfolio calls return distinct instance copies");
            Assert(!ReferenceEquals(copy1.GetHolding(500), copy2.GetHolding(500)), "SM-16k: Repeated GetPortfolio calls return distinct StockHolding instance copies");

            // 7. Missing investors receive a new empty portfolio
            var missing = manager.GetPortfolio(404);
            Assert(missing != null, "SM-16l: Missing investor receives non-null portfolio");
            Assert(missing.InvestorId == 404, "SM-16m: Missing investor portfolio has requested InvestorId");
            Assert(missing.Holdings.Count == 0, "SM-16n: Missing investor portfolio has 0 holdings");
            missing.SetShares(500, 100L);
            var missingCheck = manager.GetPortfolio(404);
            Assert(missingCheck.Holdings.Count == 0, "SM-16o: Mutating missing investor portfolio does not alter manager");
        }
    }
}

