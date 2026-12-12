using System;
using System.Collections.Generic;
using System.Reflection;
using MGT2_OverhaulMod.Systems.StockMarket;
using MGT2_OverhaulMod.Systems.StockMarket.Models;
using MGT2_OverhaulMod.Systems.StockMarket.Models.Enums;
using MGT2_OverhaulMod.Systems.StockMarket.Trading;
using MGT2_OverhaulMod.Tests;

namespace MGT2_OverhaulMod.Tests
{
    public static class StockMarketDividendTests
    {
        public static void Run(TestRunner.TestContext ctx)
        {
            Console.WriteLine("--- Running Stock Market Dividend Tests ---");
            TestFixedRateDistributionAndPlayerCredit(ctx);
            TestPoolRemainderAndNpcTracking(ctx);
            TestInvalidAndUnderfundedDistributions(ctx);
            TestCreditFailureIsAtomic(ctx);
            TestDividendPersistenceAndDuplicatePrevention(ctx);
            TestHistoryImmutability(ctx);
        }

        private static void TestFixedRateDistributionAndPlayerCredit(TestRunner.TestContext ctx)
        {
            var finance = new MockFinancialService(100, 1);
            var manager = CreateManager(finance, treasury: 1_000);

            var quote = manager.GetDividendQuote(42, 10m);
            var result = manager.DistributeDividends(42, 10m, 2000, 1);

            ctx.Assert(quote.CanDistribute && quote.TotalRequiredCapital == 60 &&
                quote.EstimatedInvestorPayouts[1] == 10 && quote.EstimatedInvestorPayouts[2] == 20 &&
                quote.EstimatedInvestorPayouts[3] == 30,
                "SM-DIV01: Quote calculates fixed-rate shareholder payouts");
            ctx.Assert(result.Success && result.TotalDistributed == 60 && result.RemainingTreasuryCash == 940,
                "SM-DIV02: Fixed-rate dividend deducts exact treasury amount");
            ctx.Assert(finance.Cash == 110 && finance.Credits.Count == 1 &&
                finance.Credits[0].Amount == 10 && finance.Credits[0].Category == StockMarketManager.StockSaleIncomeCategory,
                "SM-DIV03: Player dividend credited through financial service");
            ctx.Assert(manager.Data.Portfolios[1].TotalDividendsReceived == 10 &&
                manager.Data.Portfolios[2].TotalDividendsReceived == 20 &&
                manager.Data.Portfolios[3].TotalDividendsReceived == 30,
                "SM-DIV04: Dividend totals tracked for player and NPCs");
        }

        private static void TestPoolRemainderAndNpcTracking(TestRunner.TestContext ctx)
        {
            var finance = new MockFinancialService(100, 1);
            var manager = CreateManager(finance, treasury: 100);

            var first = manager.DistributeDividendPool(42, 5, 2000, 2);

            ctx.Assert(first.Success && first.TotalDistributed == 5 &&
                first.InvestorPayouts[1] == 1 && first.InvestorPayouts[2] == 2 &&
                first.InvestorPayouts[3] == 2,
                "SM-DIV05: Pool uses proportional allocation and investor-ID remainder tie-break");
            ctx.Assert(finance.Cash == 101 && manager.Data.Portfolios[2].TotalDividendsReceived == 2 &&
                manager.Data.Portfolios[3].TotalDividendsReceived == 2,
                "SM-DIV06: NPC payouts are tracked without changing player cash");
        }

        private static void TestInvalidAndUnderfundedDistributions(TestRunner.TestContext ctx)
        {
            var finance = new MockFinancialService(100, 1);
            var manager = CreateManager(finance, treasury: 5);

            var invalidRate = manager.DistributeDividends(42, 0m, 2000, 3);
            var invalidPeriod = manager.DistributeDividendPool(42, 10, 2000, 13);
            var insufficient = manager.DistributeDividendPool(42, 6, 2000, 3);

            ctx.Assert(!invalidRate.Success && !invalidPeriod.Success && !insufficient.Success,
                "SM-DIV07: Invalid rate, period, and insufficient treasury are rejected");
            ctx.Assert(manager.Data.Companies[42].TreasuryCash == 5 &&
                manager.Data.Transactions.Count == 0 &&
                manager.Data.ProcessedDividendCycles.Count == 0 &&
                finance.Cash == 100,
                "SM-DIV08: Validation failures leave distribution state unchanged");

            var noShareholders = new StockMarketManager(financialService: finance);
            noShareholders.RegisterCompany(new StockCompany(
                43, "No Shareholders", "NONE", 100, 1m,
                listingStatus: StockListingStatus.PubliclyTraded,
                treasuryCash: 100));
            var noSharesQuote = noShareholders.GetDividendQuote(43, 1m);
            var delistedCompany = CreateManager(finance, treasury: 100);
            delistedCompany.Data.Companies[42].ListingStatus = StockListingStatus.Delisted;
            var delistedResult = delistedCompany.DistributeDividends(42, 1m, 2000, 3);

            ctx.Assert(!noSharesQuote.CanDistribute && !delistedResult.Success,
                "SM-DIV14: No-shareholder and delisted companies are ineligible");
        }

        private static void TestCreditFailureIsAtomic(TestRunner.TestContext ctx)
        {
            var finance = new MockFinancialService(100, 1) { ThrowOnEarn = true };
            var manager = CreateManager(finance, treasury: 100);
            long nextTransactionId = manager.Data.NextTransactionId;

            var result = manager.DistributeDividends(42, 10m, 2000, 4);

            ctx.Assert(!result.Success && result.ErrorMessage.Contains("credit failed"),
                "SM-DIV09: Financial credit failure is reported");
            ctx.Assert(manager.Data.Companies[42].TreasuryCash == 100 &&
                manager.Data.Portfolios[1].TotalDividendsReceived == 0 &&
                manager.Data.Transactions.Count == 0 &&
                manager.Data.NextTransactionId == nextTransactionId &&
                manager.Data.ProcessedDividendCycles.Count == 0 &&
                finance.Cash == 100,
                "SM-DIV10: Failed player credit leaves all market state unchanged");
        }

        private static void TestDividendPersistenceAndDuplicatePrevention(TestRunner.TestContext ctx)
        {
            var manager = CreateManager(new MockFinancialService(100, 1), treasury: 100);
            var result = manager.DistributeDividendPool(42, 6, 2000, 5);
            var saved = manager.SaveData();
            var restored = new StockMarketManager(financialService: new MockFinancialService(100, 1));
            restored.LoadData(saved);
            int transactionCount = restored.Data.Transactions.Count;

            var duplicate = restored.DistributeDividendPool(42, 6, 2000, 5);

            ctx.Assert(result.Success && saved["ProcessedDividendCycles"] != null &&
                restored.Data.ProcessedDividendCycles.Contains("div_42_y2000_m5") &&
                transactionCount == 3 &&
                restored.Data.Transactions[0].TransactionType == StockTransactionType.DividendPayout,
                "SM-DIV11: Dividend history and processed period persist in sidecar data");
            ctx.Assert(!duplicate.Success && restored.Data.Transactions.Count == transactionCount &&
                restored.Data.Companies[42].TreasuryCash == 94,
                "SM-DIV12: Persisted period prevents duplicate distribution");
        }

        private static void TestHistoryImmutability(TestRunner.TestContext ctx)
        {
            var transactionProperty = typeof(StockTransaction).GetProperty(nameof(StockTransaction.TransactionId));

            ctx.Assert(transactionProperty.GetSetMethod() == null &&
                typeof(StockTransaction).GetProperty(nameof(StockTransaction.TotalAmount)).GetSetMethod() == null,
                "SM-DIV13: Transaction history records expose no public property setters");
        }

        private static StockMarketManager CreateManager(MockFinancialService finance, long treasury)
        {
            var manager = new StockMarketManager(financialService: finance);
            var company = new StockCompany(
                42,
                "Dividend Company",
                "DIV",
                6,
                10m,
                listingStatus: StockListingStatus.PubliclyTraded,
                treasuryCash: treasury);
            manager.RegisterCompany(company);
            manager.Data.Portfolios[1] = CreatePortfolio(1, 1);
            manager.Data.Portfolios[2] = CreatePortfolio(2, 2);
            manager.Data.Portfolios[3] = CreatePortfolio(3, 3);
            return manager;
        }

        private static SharePortfolio CreatePortfolio(int investorId, long shares)
        {
            var portfolio = new SharePortfolio(investorId);
            portfolio.SetShares(42, shares);
            return portfolio;
        }

        private sealed class MockFinancialService : IStockFinancialService
        {
            public long Cash { get; private set; }
            public int PlayerId { get; }
            public bool ThrowOnEarn { get; set; }
            public List<(long Amount, int Category)> Credits { get; } = new List<(long, int)>();

            public MockFinancialService(long cash, int playerId)
            {
                Cash = cash;
                PlayerId = playerId;
            }

            public long GetPlayerMoney() => Cash;
            public void Pay(long amount, int category) => Cash -= amount;

            public void Earn(long amount, int category)
            {
                if (ThrowOnEarn)
                    throw new InvalidOperationException("mock credit failure");

                Cash += amount;
                Credits.Add((amount, category));
            }

            public int GetPlayerDeveloperId() => PlayerId;
            public void CreditCompanyCapital(int companyId, long amount, bool isPlayerOwned) { }
        }
    }
}
