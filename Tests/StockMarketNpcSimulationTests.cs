using System;
using System.Collections.Generic;
using MGT2_OverhaulMod.Systems.StockMarket;
using MGT2_OverhaulMod.Systems.StockMarket.Models;
using MGT2_OverhaulMod.Systems.StockMarket.Models.Enums;
using MGT2_OverhaulMod.Systems.StockMarket.Trading;
using MGT2_OverhaulMod.Systems.StockMarket.Valuation;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Tests
{
    public static class StockMarketNpcSimulationTests
    {
        private const int CompanyId = 810;

        public static void Run(TestRunner.TestContext ctx)
        {
            Console.WriteLine("--- Running Stock Market NPC Simulation Tests ---");
            TestBehaviorProfilesAndPlayerIsolation(ctx);
            TestSellingAndReserveLimits(ctx);
            TestInsufficientFundsAndUnavailableFloat(ctx);
            TestDeterministicCyclesAndPersistence(ctx);
            TestFailureIsolationAndPriceBounds(ctx);
            TestExistingMarketSystemInteractions(ctx);
        }

        private static void TestBehaviorProfilesAndPlayerIsolation(TestRunner.TestContext ctx)
        {
            var provider = new MockCompanyProvider(3.0f);
            var finance = new MockFinancialService();
            var manager = CreateManager(provider, finance);
            manager.OnNewGame();
            manager.RegisterCompany(CreatePublicCompany());

            var conservative = GetInvestor(manager, NpcInvestorBehavior.Conservative);
            var balanced = GetInvestor(manager, NpcInvestorBehavior.Balanced);
            var aggressive = GetInvestor(manager, NpcInvestorBehavior.Aggressive);
            bool executed = manager.SimulateNpcMarket(2000, 1);

            ctx.Assert(executed &&
                GetInvestorShares(manager, conservative.InvestorId) == 0L &&
                GetInvestorShares(manager, balanced.InvestorId) > 0L &&
                GetInvestorShares(manager, aggressive.InvestorId) >
                    GetInvestorShares(manager, balanced.InvestorId),
                "SM-NPC01: Conservative, balanced, and aggressive profiles use distinct deterministic buy thresholds and sizing");
            ctx.Assert(finance.Cash == 1_000_000L && finance.Debits.Count == 0 &&
                manager.Data.Transactions.Count == 2,
                "SM-NPC02: NPC trading changes neither player cash nor player financial records");
        }

        private static void TestSellingAndReserveLimits(TestRunner.TestContext ctx)
        {
            var provider = new MockCompanyProvider(4.5f);
            var manager = CreateManager(provider, new MockFinancialService());
            manager.OnNewGame();
            manager.RegisterCompany(CreatePublicCompany());
            manager.SimulateNpcMarket(2000, 1);

            long ownedBefore = GetTotalNpcShares(manager);
            long floatBefore = manager.Data.Companies[CompanyId].FloatShares;
            long reserveBefore = manager.Data.NpcMarketReserveCash;
            var balanced = GetInvestor(manager, NpcInvestorBehavior.Balanced);
            long balancedSharesBefore = GetInvestorShares(manager, balanced.InvestorId);
            long cashBefore = balanced.CashBalance;
            int transactionsBefore = manager.Data.Transactions.Count;
            manager.Data.NpcMarketReserveCash = 0L;
            var unfundedSale = manager.ExecuteTrade(CompanyId, -1, balanced.InvestorId, 1L, 2000, 2);
            ctx.Assert(!unfundedSale.Success &&
                GetInvestorShares(manager, balanced.InvestorId) == balancedSharesBefore &&
                balanced.CashBalance == cashBefore &&
                manager.Data.Companies[CompanyId].FloatShares == floatBefore &&
                manager.Data.Transactions.Count == transactionsBefore,
                "SM-NPC13: A sale rejected by the finite market reserve leaves cash, shares, and history unchanged");
            manager.Data.NpcMarketReserveCash = reserveBefore;
            provider.SetReputation(1.0f);
            manager.SimulateNpcMarket(2000, 2);

            ctx.Assert(ownedBefore > 0L &&
                GetTotalNpcShares(manager) < ownedBefore &&
                manager.Data.Companies[CompanyId].FloatShares > floatBefore &&
                manager.Data.NpcMarketReserveCash < reserveBefore,
                "SM-NPC03: NPCs sell weak holdings only when the finite public-float reserve can pay them");
            ctx.Assert(manager.Data.Portfolios[GetInvestor(manager, NpcInvestorBehavior.Balanced).InvestorId]
                    .GetShares(CompanyId) >= 0L,
                "SM-NPC04: NPC sales preserve non-negative holdings");
        }

        private static void TestInsufficientFundsAndUnavailableFloat(TestRunner.TestContext ctx)
        {
            var provider = new MockCompanyProvider(4.5f);
            var manager = CreateManager(provider, new MockFinancialService());
            manager.OnNewGame();
            var company = CreatePublicCompany();
            manager.RegisterCompany(company);
            var aggressive = GetInvestor(manager, NpcInvestorBehavior.Aggressive);
            aggressive.CashBalance = 0L;
            long issuedSharesBefore = company.FloatShares + GetTotalAllocated(manager, CompanyId);
            manager.SimulateNpcMarket(2001, 1);

            ctx.Assert(GetInvestorShares(manager, aggressive.InvestorId) == 0L &&
                aggressive.CashBalance == 0L &&
                !manager.Data.Portfolios.ContainsKey(aggressive.InvestorId),
                "SM-NPC05: An underfunded NPC cannot buy shares, create partial portfolio state, or incur a negative balance");
            ctx.Assert(company.FloatShares + GetTotalAllocated(manager, CompanyId) == issuedSharesBefore,
                "SM-NPC06: NPC trades conserve total issued share supply");

            var noFloatManager = CreateManager(new MockCompanyProvider(5f), new MockFinancialService());
            noFloatManager.OnNewGame();
            var noFloatCompany = CreatePublicCompany();
            noFloatCompany.FloatShares = 0L;
            noFloatManager.RegisterCompany(noFloatCompany);
            noFloatManager.AllocateInitialShares(
                CompanyId,
                7,
                noFloatCompany.TotalShares,
                0L,
                2000,
                1);
            noFloatManager.SimulateNpcMarket(2000, 1);

            ctx.Assert(GetTotalNpcShares(noFloatManager) == 0L &&
                noFloatCompany.FloatShares == 0L,
                "SM-NPC07: NPCs cannot purchase unavailable public float");
        }

        private static void TestDeterministicCyclesAndPersistence(TestRunner.TestContext ctx)
        {
            var first = CreateManager(new MockCompanyProvider(4.0f), new MockFinancialService());
            var second = CreateManager(new MockCompanyProvider(4.0f), new MockFinancialService());
            first.OnNewGame();
            second.OnNewGame();
            first.RegisterCompany(CreatePublicCompany());
            second.RegisterCompany(CreatePublicCompany());
            first.SimulateNpcMarket(2002, 4);
            second.SimulateNpcMarket(2002, 4);

            int transactionCount = first.Data.Transactions.Count;
            decimal firstPrice = first.Data.Companies[CompanyId].SharePrice;
            bool duplicateRan = first.SimulateNpcMarket(2002, 4);
            JToken save = first.SaveData();
            var restored = CreateManager(new MockCompanyProvider(4.0f), new MockFinancialService());
            restored.LoadData(save);
            bool replayRan = restored.SimulateNpcMarket(2002, 4);

            ctx.Assert(!duplicateRan && !replayRan &&
                first.Data.Transactions.Count == transactionCount &&
                restored.Data.Transactions.Count == transactionCount &&
                restored.Data.ProcessedNpcMarketCycles.Contains("npc_y2002_m4"),
                "SM-NPC08: A monthly simulation cannot run twice, including after sidecar reload");
            ctx.Assert(firstPrice == second.Data.Companies[CompanyId].SharePrice &&
                first.Data.Transactions.Count == second.Data.Transactions.Count &&
                GetTotalNpcShares(first) == GetTotalNpcShares(second),
                "SM-NPC09: Identical monthly inputs produce identical NPC trades and market prices");
            ctx.Assert(restored.Data.NpcInvestors.Count == 3 &&
                GetTotalNpcShares(restored) == GetTotalNpcShares(first) &&
                restored.Data.NpcMarketReserveCash == first.Data.NpcMarketReserveCash,
                "SM-NPC10: Sidecar persistence recovers NPC portfolios, cash accounts, and reserve");
        }

        private static void TestFailureIsolationAndPriceBounds(TestRunner.TestContext ctx)
        {
            var provider = new MockCompanyProvider(3.0f);
            var manager = CreateManager(provider, new MockFinancialService());
            manager.OnNewGame();
            manager.RegisterCompany(CreatePublicCompany());
            GetInvestor(manager, NpcInvestorBehavior.Conservative).CashBalance = -1L;
            manager.SimulateNpcMarket(2003, 5);

            var balanced = GetInvestor(manager, NpcInvestorBehavior.Balanced);
            var aggressive = GetInvestor(manager, NpcInvestorBehavior.Aggressive);
            ctx.Assert(GetInvestorShares(manager, balanced.InvestorId) > 0L &&
                GetInvestorShares(manager, aggressive.InvestorId) > 0L,
                "SM-NPC11: A failed investor does not stop other investors from completing their cycle");

            var highPriceManager = CreateManager(
                new MockCompanyProvider(5f, 1_000_000_000L),
                new MockFinancialService());
            highPriceManager.OnNewGame();
            highPriceManager.RegisterCompany(CreatePublicCompany(totalShares: 1L, floatShares: 1L));
            highPriceManager.SimulateNpcMarket(2003, 6);
            decimal boundedPrice = highPriceManager.Data.Companies[CompanyId].SharePrice;
            decimal fundamentalPrice = FundamentalValuationService.MaxSharePriceCeiling;
            ctx.Assert(boundedPrice >= FundamentalValuationService.MinSharePriceFloor &&
                boundedPrice <= FundamentalValuationService.MaxSharePriceCeiling &&
                boundedPrice >= fundamentalPrice * 0.98m - 0.01m &&
                boundedPrice <= fundamentalPrice * 1.02m + 0.01m,
                "SM-NPC12: Deterministic prices respect hard bounds and remain within 2% of fundamental value");
        }

        private static void TestExistingMarketSystemInteractions(TestRunner.TestContext ctx)
        {
            var provider = new MockCompanyProvider(4.5f);
            var finance = new MockFinancialService();
            var manager = CreateManager(provider, finance);
            manager.OnNewGame();
            var company = CreatePublicCompany();
            company.TreasuryCash = 1_000_000L;
            manager.RegisterCompany(company);
            manager.SimulateNpcMarket(2004, 1);

            var playerTrade = manager.BuyShares(CompanyId, 0, 100L, 2004, 1);
            long playerCashAfterTrade = finance.Cash;
            var dividend = manager.DistributeDividends(CompanyId, 1m, 2004, 1);

            var ipoCompany = new StockCompany(
                811,
                "New Listing Studio",
                "NLS",
                100_000L,
                100m,
                listingStatus: StockListingStatus.Unlisted);
            provider.SetReputation(811, 5f);
            manager.RegisterCompany(ipoCompany);
            var ipo = manager.LaunchIpo(811, 10_000L, 50m, 2004, 1);
            manager.SimulateNpcMarket(2004, 2);

            ctx.Assert(playerTrade.Success && finance.Debits.Count == 1 &&
                finance.Cash == playerCashAfterTrade + dividend.InvestorPayouts[0] &&
                dividend.Success &&
                manager.Data.Portfolios[GetInvestor(manager, NpcInvestorBehavior.Balanced).InvestorId]
                    .TotalDividendsReceived > 0L,
                "SM-NPC14: Player trading and dividends continue to use existing finance paths while NPC payouts stay in their portfolios");
            ctx.Assert(ipo.Success && manager.Data.Companies[811].ListingStatus == StockListingStatus.PubliclyTraded &&
                manager.Data.Companies[811].FloatShares < 10_000L &&
                !manager.Data.Acquisitions.ContainsKey(CompanyId) &&
                !manager.Data.Acquisitions.ContainsKey(811),
                "SM-NPC15: NPCs can trade newly listed float without causing a false full acquisition");
        }

        private static StockMarketManager CreateManager(MockCompanyProvider provider, MockFinancialService finance)
        {
            return new StockMarketManager(
                valuationService: new FundamentalValuationService(provider),
                companyDataProvider: provider,
                financialService: finance);
        }

        private static StockCompany CreatePublicCompany(long totalShares = 100_000L, long floatShares = 50_000L)
        {
            return new StockCompany(
                CompanyId,
                "NPC Test Studio",
                "NTS",
                totalShares,
                500m,
                listingStatus: StockListingStatus.PubliclyTraded,
                floatShares: floatShares,
                ipoYear: 1995,
                ipoMonth: 1);
        }

        private static NpcInvestorAccount GetInvestor(StockMarketManager manager, NpcInvestorBehavior behavior)
        {
            foreach (var investor in manager.Data.NpcInvestors.Values)
            {
                if (investor.Behavior == behavior)
                    return investor;
            }

            throw new InvalidOperationException($"Missing {behavior} NPC account.");
        }

        private static long GetTotalNpcShares(StockMarketManager manager)
        {
            long total = 0L;
            foreach (var investor in manager.Data.NpcInvestors.Values)
            {
                if (manager.Data.Portfolios.TryGetValue(investor.InvestorId, out var portfolio))
                    total += portfolio.GetShares(CompanyId);
            }
            return total;
        }

        private static long GetInvestorShares(StockMarketManager manager, int investorId)
        {
            return manager.Data.Portfolios.TryGetValue(investorId, out var portfolio)
                ? portfolio.GetShares(CompanyId)
                : 0L;
        }

        private static long GetTotalAllocated(StockMarketManager manager, int companyId)
        {
            long total = 0L;
            foreach (var portfolio in manager.Data.Portfolios.Values)
                total += portfolio.GetShares(companyId);
            return total;
        }

        private sealed class MockCompanyProvider : IVanillaCompanyDataProvider
        {
            private readonly Dictionary<int, float> _reputation = new Dictionary<int, float>();
            private readonly long _companyValue;

            public MockCompanyProvider(float reputation, long companyValue = 50_000_000L)
            {
                _reputation[CompanyId] = reputation;
                _companyValue = companyValue;
            }

            public void SetReputation(float reputation) => SetReputation(CompanyId, reputation);
            public void SetReputation(int companyId, float reputation) => _reputation[companyId] = reputation;
            public long GetFirmenwert(int companyId) => _companyValue;
            public float GetReputation(int companyId) => _reputation.TryGetValue(companyId, out var value) ? value : 2.5f;
            public bool IsPlayerCompany(int companyId) => false;
            public bool IsCompanyActive(int companyId) => true;
        }

        private sealed class MockFinancialService : IStockFinancialService
        {
            public long Cash { get; private set; } = 1_000_000L;
            public List<long> Debits { get; } = new List<long>();

            public long GetPlayerMoney() => Cash;
            public void Pay(long amount, int category)
            {
                Cash -= amount;
                Debits.Add(amount);
            }
            public void Earn(long amount, int category) => Cash += amount;
            public int GetPlayerDeveloperId() => 0;
            public void CreditCompanyCapital(int companyId, long amount, bool isPlayerOwned)
            {
                if (isPlayerOwned)
                    Earn(amount, StockMarketManager.StockSaleIncomeCategory);
            }
        }
    }
}
