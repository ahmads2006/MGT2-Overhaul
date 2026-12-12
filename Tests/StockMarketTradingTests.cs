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
    /// Phase 4 — Step 4: Stock Trading Mechanics Tests.
    ///
    /// Tests:
    ///  SM-T01: Buy shares from public float (successful player purchase)
    ///  SM-T02: Sell shares to public float (successful player sale)
    ///  SM-T03: Direct trade between two distinct investors
    ///  SM-T04: Trade quotes calculation and validity flags (GetBuyQuote / GetSellQuote)
    ///  SM-T05: Insufficient player funds rejection (atomic failure)
    ///  SM-T06: Insufficient public float shares rejection (atomic failure)
    ///  SM-T07: Selling more shares than owned rejection (atomic failure)
    ///  SM-T08: Invalid share quantity rejection (zero or negative)
    ///  SM-T09: Unlisted or delisted company rejection
    ///  SM-T10: Buyer and seller cannot be identical entity
    ///  SM-T11: Transaction fee calculation (proportional rate and minimum fee floor)
    ///  SM-T12: Financial integration: player cash debit (Cat 25) and credit (Cat 1)
    ///  SM-T13: NPC investor trading without touching human player cash
    ///  SM-T14: Share supply conservation invariant (Float + Allocated == Constant)
    ///  SM-T15: Weighted average cost basis recalculation on sequential purchases
    ///  SM-T16: Complete liquidation removes holding from portfolio
    ///  SM-T17: Transaction history recording and ledger persistence round-trip
    /// </summary>
    public static class StockMarketTradingTests
    {
        public static void Run(TestContext ctx)
        {
            Console.WriteLine("--- Running Stock Market Trading Tests ---");

            Test_SM_T01_BuySharesFromFloat(ctx);
            Test_SM_T02_SellSharesToFloat(ctx);
            Test_SM_T03_DirectTradeBetweenInvestors(ctx);
            Test_SM_T04_TradeQuotes(ctx);
            Test_SM_T05_InsufficientPlayerFunds(ctx);
            Test_SM_T06_InsufficientFloatShares(ctx);
            Test_SM_T07_SellingMoreSharesThanOwned(ctx);
            Test_SM_T08_InvalidShareQuantity(ctx);
            Test_SM_T09_NonPublicCompanyRejection(ctx);
            Test_SM_T10_SameBuyerAndSellerRejection(ctx);
            Test_SM_T11_TransactionFeeCalculations(ctx);
            Test_SM_T12_FinancialIntegrationCategories(ctx);
            Test_SM_T13_NpcTradingNoPlayerCash(ctx);
            Test_SM_T14_ShareSupplyConservation(ctx);
            Test_SM_T15_WeightedAverageCostBasis(ctx);
            Test_SM_T16_CompleteLiquidation(ctx);
            Test_SM_T17_PersistenceRoundTrip(ctx);
        }

        #region Mock Financial Service

        private sealed class MockStockFinancialService : IStockFinancialService
        {
            public long Cash { get; set; }
            public int PlayerId { get; set; } = 0;
            public List<(long Amount, int Category)> Debits { get; } = new List<(long, int)>();
            public List<(long Amount, int Category)> Credits { get; } = new List<(long, int)>();

            public MockStockFinancialService(long initialCash = 1_000_000L, int playerId = 0)
            {
                Cash = initialCash;
                PlayerId = playerId;
            }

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
                if (isPlayerOwned)
                {
                    Earn(amount, StockMarketManager.StockSaleIncomeCategory);
                }
            }
        }

        private static StockCompany CreatePublicCompany(
            int companyId = 1,
            string name = "Apex Interactive",
            string ticker = "APX",
            long totalShares = 10_000_000L,
            long floatShares = 3_000_000L,
            decimal sharePrice = 10.00m)
        {
            return new StockCompany(
                companyId: companyId,
                companyName: name,
                tickerSymbol: ticker,
                totalShares: totalShares,
                sharePrice: sharePrice,
                parValue: 1.00m,
                listingStatus: StockListingStatus.PubliclyTraded,
                floatShares: floatShares,
                ipoYear: 1995,
                ipoMonth: 5);
        }

        #endregion

        #region Tests

        private static void Test_SM_T01_BuySharesFromFloat(TestContext ctx)
        {
            var finance = new MockStockFinancialService(initialCash: 500_000L);
            var manager = new StockMarketManager(financialService: finance);

            var company = CreatePublicCompany(1, "Apex Interactive", "APX", totalShares: 10_000_000L, floatShares: 2_000_000L, sharePrice: 10.00m);
            manager.RegisterCompany(company);

            // Player (investor 0) buys 10,000 shares @ $10.00 = $100,000 gross. Fee = 0.5% ($500). Total = $100,500.
            var result = manager.BuyShares(companyId: 1, buyerInvestorId: 0, shareQuantity: 10_000L, year: 2000, month: 3);

            ctx.Assert(result.Success, "SM-T01a", "BuyShares succeeds");
            ctx.Assert(company.FloatShares == 1_990_000L, "SM-T01b", "Company float reduced by 10,000");

            var portfolio = manager.GetPortfolio(0);
            ctx.Assert(portfolio.GetShares(1) == 10_000L, "SM-T01c", "Player portfolio contains 10,000 shares");
            ctx.Assert(portfolio.GetHolding(1).AverageCostBasis == 10.00m, "SM-T01d", "Cost basis matches execution price ($10.00)");

            ctx.Assert(finance.Cash == 399_500L, "SM-T01e", "Player cash debited $100,500 ($100,000 gross + $500 fee)");
            ctx.Assert(finance.Debits.Count == 1, "SM-T01f", "Exactly 1 debit recorded");
            ctx.Assert(finance.Debits[0].Category == StockMarketManager.StockPurchaseExpenseCategory, "SM-T01g", "Debit recorded under category 25");

            ctx.Assert(manager.Data.Transactions.Count == 1, "SM-T01h", "Transaction logged in ledger");
            var tx = manager.Data.Transactions[0];
            ctx.Assert(tx.TransactionType == StockTransactionType.Buy, "SM-T01i", "Transaction type is Buy");
            ctx.Assert(tx.BuyerId == 0 && tx.SellerId == -1, "SM-T01j", "Buyer is player, seller is public float (-1)");
        }

        private static void Test_SM_T02_SellSharesToFloat(TestContext ctx)
        {
            var finance = new MockStockFinancialService(initialCash: 50_000L);
            var manager = new StockMarketManager(financialService: finance);

            var company = CreatePublicCompany(2, "Beta Studio", "BTS", totalShares: 5_000_000L, floatShares: 1_000_000L, sharePrice: 20.00m);
            manager.RegisterCompany(company);

            // Grant player 5,000 shares initially
            manager.AllocateInitialShares(2, ownerInvestorId: 0, ownerShares: 5_000L, floatShares: 1_000_000L, year: 1999, month: 1);

            // Sell 2,000 shares @ $20.00 = $40,000 gross. Fee = 0.5% ($200). Net = $39,800.
            var result = manager.SellShares(companyId: 2, sellerInvestorId: 0, shareQuantity: 2_000L, year: 2000, month: 4);

            ctx.Assert(result.Success, "SM-T02a", "SellShares succeeds");
            ctx.Assert(company.FloatShares == 1_002_000L, "SM-T02b", "Company float increased by 2,000 shares");

            var portfolio = manager.GetPortfolio(0);
            ctx.Assert(portfolio.GetShares(2) == 3_000L, "SM-T02c", "Player portfolio reduced to 3,000 shares");

            ctx.Assert(finance.Cash == 89_800L, "SM-T02d", "Player cash credited $39,800 ($40,000 gross - $200 fee)");
            ctx.Assert(finance.Credits.Count == 1, "SM-T02e", "Exactly 1 credit recorded");
            ctx.Assert(finance.Credits[0].Category == StockMarketManager.StockSaleIncomeCategory, "SM-T02f", "Credit recorded under category 1");

            var tx = manager.Data.Transactions[manager.Data.Transactions.Count - 1];
            ctx.Assert(tx.TransactionType == StockTransactionType.Sell, "SM-T02g", "Transaction type is Sell");
            ctx.Assert(tx.BuyerId == -1 && tx.SellerId == 0, "SM-T02h", "Buyer is float (-1), seller is player (0)");
        }

        private static void Test_SM_T03_DirectTradeBetweenInvestors(TestContext ctx)
        {
            var finance = new MockStockFinancialService(initialCash: 100_000L);
            var manager = new StockMarketManager(financialService: finance);

            var company = CreatePublicCompany(3, "Gamma Tech", "GAM", totalShares: 1_000_000L, floatShares: 200_000L, sharePrice: 5.00m);
            manager.RegisterCompany(company);

            // Allocate 100,000 shares to NPC Investor 10
            manager.AllocateInitialShares(3, ownerInvestorId: 10, ownerShares: 100_000L, floatShares: 200_000L, year: 1998, month: 1);

            // Player (0) buys 10,000 shares directly from NPC Investor 10 @ $5.00
            var result = manager.ExecuteTrade(3, buyerInvestorId: 0, sellerInvestorId: 10, shareQuantity: 10_000L, year: 2000, month: 2);

            ctx.Assert(result.Success, "SM-T03a", "Direct trade executes successfully");
            ctx.Assert(company.FloatShares == 200_000L, "SM-T03b", "Company float remains unchanged during direct bilateral trade");

            var buyerPort = manager.GetPortfolio(0);
            var sellerPort = manager.GetPortfolio(10);

            ctx.Assert(buyerPort.GetShares(3) == 10_000L, "SM-T03c", "Buyer received 10,000 shares");
            ctx.Assert(sellerPort.GetShares(3) == 90_000L, "SM-T03d", "Seller holding reduced from 100,000 to 90,000");

            var tx = manager.Data.Transactions[manager.Data.Transactions.Count - 1];
            ctx.Assert(tx.TransactionType == StockTransactionType.DirectTransfer, "SM-T03e", "Transaction logged as DirectTransfer");
            ctx.Assert(tx.BuyerId == 0 && tx.SellerId == 10, "SM-T03f", "Buyer is 0 and seller is 10");
        }

        private static void Test_SM_T04_TradeQuotes(TestContext ctx)
        {
            var finance = new MockStockFinancialService(initialCash: 100_000L);
            var manager = new StockMarketManager(financialService: finance);

            var company = CreatePublicCompany(4, "Delta Games", "DLT", totalShares: 1_000_000L, floatShares: 50_000L, sharePrice: 15.00m);
            manager.RegisterCompany(company);

            // 1. Buy quote: 1,000 shares @ $15.00 = $15,000 gross. Fee: 0.5% ($75.00). Net: $15,075.00
            var buyQuote = manager.GetBuyQuote(4, 1_000L);
            ctx.Assert(buyQuote.CanExecute, "SM-T04a", "Buy quote can execute");
            ctx.Assert(buyQuote.SharePrice == 15.00m, "SM-T04b", "Buy quote share price is $15.00");
            ctx.Assert(buyQuote.GrossAmount == 15_000.00m, "SM-T04c", "Gross amount is $15,000");
            ctx.Assert(buyQuote.TransactionFee == 75.00m, "SM-T04d", "Transaction fee is $75.00");
            ctx.Assert(buyQuote.NetTotal == 15_075.00m, "SM-T04e", "Net total is $15,075.00");

            // 2. Buy quote exceeding float
            var excessiveQuote = manager.GetBuyQuote(4, 100_000L);
            ctx.Assert(!excessiveQuote.CanExecute, "SM-T04f", "Cannot execute quote exceeding float");
            ctx.Assert(excessiveQuote.ReasonCannotExecute.Contains("Insufficient public float"), "SM-T04g", "Reason explains float shortage");

            // 3. Sell quote when holding 0 shares
            var emptySellQuote = manager.GetSellQuote(4, sellerInvestorId: 0, shareQuantity: 100L);
            ctx.Assert(!emptySellQuote.CanExecute, "SM-T04h", "Cannot execute sell quote with 0 shares");
        }

        private static void Test_SM_T05_InsufficientPlayerFunds(TestContext ctx)
        {
            var finance = new MockStockFinancialService(initialCash: 500L); // Only $500 cash
            var manager = new StockMarketManager(financialService: finance);

            var company = CreatePublicCompany(5, "Epsilon Inc", "EPS", totalShares: 1_000_000L, floatShares: 500_000L, sharePrice: 10.00m);
            manager.RegisterCompany(company);

            // Attempt to buy 1,000 shares = $10,000 + $50 fee = $10,050 required
            var result = manager.BuyShares(5, buyerInvestorId: 0, shareQuantity: 1_000L, year: 2002, month: 1);

            ctx.Assert(!result.Success, "SM-T05a", "Purchase rejected due to insufficient cash");
            ctx.Assert(result.ErrorMessage.Contains("Insufficient funds"), "SM-T05b", "Error message indicates insufficient funds");

            // Verify strict atomicity: no state modified
            ctx.Assert(finance.Cash == 500L, "SM-T05c", "Player cash untouched on rejection");
            ctx.Assert(company.FloatShares == 500_000L, "SM-T05d", "Company float untouched on rejection");
            ctx.Assert(manager.GetPortfolio(0).GetShares(5) == 0L, "SM-T05e", "Player holdings unchanged (0 shares)");
            ctx.Assert(manager.Data.Transactions.Count == 0, "SM-T05f", "No transaction logged on failed trade");
        }

        private static void Test_SM_T06_InsufficientFloatShares(TestContext ctx)
        {
            var finance = new MockStockFinancialService(initialCash: 10_000_000L);
            var manager = new StockMarketManager(financialService: finance);

            var company = CreatePublicCompany(6, "Zeta Corp", "ZET", totalShares: 1_000_000L, floatShares: 5_000L, sharePrice: 2.00m);
            manager.RegisterCompany(company);

            // Attempt to buy 10,000 shares when only 5,000 exist in float
            var result = manager.BuyShares(6, buyerInvestorId: 0, shareQuantity: 10_000L, year: 2001, month: 5);

            ctx.Assert(!result.Success, "SM-T06a", "Purchase rejected when exceeding available float");
            ctx.Assert(result.ErrorMessage.Contains("Insufficient public float"), "SM-T06b", "Error message specifies float shortage");
            ctx.Assert(company.FloatShares == 5_000L, "SM-T06c", "Float shares preserved intact");
            ctx.Assert(finance.Cash == 10_000_000L, "SM-T06d", "No funds deducted");
        }

        private static void Test_SM_T07_SellingMoreSharesThanOwned(TestContext ctx)
        {
            var finance = new MockStockFinancialService(initialCash: 100_000L);
            var manager = new StockMarketManager(financialService: finance);

            var company = CreatePublicCompany(7, "Eta Soft", "ETA", totalShares: 1_000_000L, floatShares: 100_000L, sharePrice: 10.00m);
            manager.RegisterCompany(company);

            manager.AllocateInitialShares(7, ownerInvestorId: 0, ownerShares: 500L, floatShares: 100_000L, year: 2000, month: 1);

            // Attempt to sell 600 shares when player only owns 500
            var result = manager.SellShares(7, sellerInvestorId: 0, shareQuantity: 600L, year: 2000, month: 6);

            ctx.Assert(!result.Success, "SM-T07a", "Sale rejected when selling more shares than owned");
            ctx.Assert(result.ErrorMessage.Contains("Insufficient shares owned"), "SM-T07b", "Error describes share shortage");
            ctx.Assert(manager.GetPortfolio(0).GetShares(7) == 500L, "SM-T07c", "Player holding preserved at 500 shares");
            ctx.Assert(finance.Credits.Count == 0, "SM-T07d", "No credits applied to player funds");
        }

        private static void Test_SM_T08_InvalidShareQuantity(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var company = CreatePublicCompany(8, "Theta Ent", "THT", 1_000_000L, 100_000L, 5.00m);
            manager.RegisterCompany(company);

            var resZero = manager.BuyShares(8, 0, 0L, 2000, 1);
            ctx.Assert(!resZero.Success, "SM-T08a", "Zero share quantity rejected");

            var resNeg = manager.BuyShares(8, 0, -50L, 2000, 1);
            ctx.Assert(!resNeg.Success, "SM-T08b", "Negative share quantity rejected");
        }

        private static void Test_SM_T09_NonPublicCompanyRejection(TestContext ctx)
        {
            var manager = new StockMarketManager();

            // Unlisted company
            var unlisted = new StockCompany(91, "Unlisted Studio", "UNL", 1_000_000L, 10.00m, listingStatus: StockListingStatus.Unlisted, floatShares: 100_000L);
            manager.RegisterCompany(unlisted);

            var resUnl = manager.BuyShares(91, 0, 100L, 2000, 1);
            ctx.Assert(!resUnl.Success, "SM-T09a", "Trade on unlisted company rejected");
            ctx.Assert(resUnl.ErrorMessage.Contains("not publicly traded"), "SM-T09b", "Error mentions listing status");

            // Delisted company
            var delisted = new StockCompany(92, "Delisted Studio", "DEL", 1_000_000L, 10.00m, listingStatus: StockListingStatus.Delisted, floatShares: 100_000L);
            manager.RegisterCompany(delisted);

            var resDel = manager.BuyShares(92, 0, 100L, 2000, 1);
            ctx.Assert(!resDel.Success, "SM-T09c", "Trade on delisted company rejected");
        }

        private static void Test_SM_T10_SameBuyerAndSellerRejection(TestContext ctx)
        {
            var manager = new StockMarketManager();
            var company = CreatePublicCompany(10, "Iota Media", "IOT", 1_000_000L, 100_000L, 10.00m);
            manager.RegisterCompany(company);

            var result = manager.ExecuteTrade(10, buyerInvestorId: 5, sellerInvestorId: 5, shareQuantity: 100L, year: 2000, month: 1);
            ctx.Assert(!result.Success, "SM-T10a", "Trade where buyer and seller are the same entity is rejected");
        }

        private static void Test_SM_T11_TransactionFeeCalculations(TestContext ctx)
        {
            var manager = new StockMarketManager();
            manager.TransactionFeeRate = 0.01m; // 1.0% fee
            manager.MinTransactionFee = 10.00m; // $10 minimum

            var company = CreatePublicCompany(11, "Kappa Soft", "KAP", 1_000_000L, 500_000L, 10.00m);
            manager.RegisterCompany(company);

            // 1. Proportional fee scenario: 10,000 shares * $10 = $100,000 gross. 1% fee = $1,000 > $10 min.
            var qLarge = manager.GetBuyQuote(11, 10_000L);
            ctx.Assert(qLarge.TransactionFee == 1_000.00m, "SM-T11a", "Proportional transaction fee calculated correctly ($1,000)");
            ctx.Assert(qLarge.NetTotal == 101_000.00m, "SM-T11b", "Net total includes proportional fee ($101,000)");

            // 2. Minimum fee scenario: 10 shares * $10 = $100 gross. 1% fee = $1.00 < $10 min floor -> fee = $10.00
            var qSmall = manager.GetBuyQuote(11, 10L);
            ctx.Assert(qSmall.TransactionFee == 10.00m, "SM-T11c", "Minimum fee floor applied ($10.00)");
            ctx.Assert(qSmall.NetTotal == 110.00m, "SM-T11d", "Net total includes minimum fee floor ($110.00)");
        }

        private static void Test_SM_T12_FinancialIntegrationCategories(TestContext ctx)
        {
            var finance = new MockStockFinancialService(initialCash: 1_000_000L);
            var manager = new StockMarketManager(financialService: finance);

            var company = CreatePublicCompany(12, "Lambda Corp", "LAM", 1_000_000L, 200_000L, 50.00m);
            manager.RegisterCompany(company);

            // Purchase
            manager.BuyShares(12, 0, 1_000L, 2005, 1);
            ctx.Assert(finance.Debits.Count == 1, "SM-T12a", "Debit recorded for purchase");
            ctx.Assert(finance.Debits[0].Category == 25, "SM-T12b", "Debit category is 25 (Miscellaneous expenses/investments)");

            // Sale
            manager.SellShares(12, 0, 500L, 2005, 2);
            ctx.Assert(finance.Credits.Count == 1, "SM-T12c", "Credit recorded for sale");
            ctx.Assert(finance.Credits[0].Category == 1, "SM-T12d", "Credit category is 1 (Miscellaneous income)");
        }

        private static void Test_SM_T13_NpcTradingNoPlayerCash(TestContext ctx)
        {
            var finance = new MockStockFinancialService(initialCash: 50_000L);
            var manager = new StockMarketManager(financialService: finance);

            var company = CreatePublicCompany(13, "Mu Studio", "MU", 1_000_000L, 200_000L, 10.00m);
            manager.RegisterCompany(company);

            // NPC 99 buys 5,000 shares from public float
            var result = manager.BuyShares(13, buyerInvestorId: 99, shareQuantity: 5_000L, year: 2003, month: 7);

            ctx.Assert(result.Success, "SM-T13a", "NPC purchase succeeds");
            ctx.Assert(finance.Cash == 50_000L, "SM-T13b", "Player cash completely untouched during NPC transaction");
            ctx.Assert(finance.Debits.Count == 0, "SM-T13c", "Zero debits logged on player account");

            var npcPort = manager.GetPortfolio(99);
            ctx.Assert(npcPort.GetShares(13) == 5_000L, "SM-T13d", "NPC portfolio holds 5,000 shares");
        }

        private static void Test_SM_T14_ShareSupplyConservation(TestContext ctx)
        {
            var finance = new MockStockFinancialService(initialCash: 10_000_000L);
            var manager = new StockMarketManager(financialService: finance);

            long totalShares = 10_000_000L;
            long initialFloat = 4_000_000L;
            long initialOwner = 6_000_000L;

            var company = CreatePublicCompany(14, "Nu Interactive", "NU", totalShares, initialFloat, 10.00m);
            manager.RegisterCompany(company);
            manager.AllocateInitialShares(14, ownerInvestorId: 10, ownerShares: initialOwner, floatShares: initialFloat, year: 2000, month: 1);

            // Helper to get total issued (circulating) shares
            long GetIssued()
            {
                var dist = manager.GetShareDistribution(14);
                return dist.FloatShares + dist.AllocatedInvestorShares;
            }

            ctx.Assert(GetIssued() == totalShares, "SM-T14a", "Initial issued shares equal total shares");

            // Trade 1: Player buys 500,000 from float
            manager.BuyShares(14, buyerInvestorId: 0, shareQuantity: 500_000L, year: 2000, month: 2);
            ctx.Assert(GetIssued() == totalShares, "SM-T14b", "Supply conserved after buy from float");

            // Trade 2: NPC 10 sells 200,000 into float
            manager.SellShares(14, sellerInvestorId: 10, shareQuantity: 200_000L, year: 2000, month: 3);
            ctx.Assert(GetIssued() == totalShares, "SM-T14c", "Supply conserved after sell into float");

            // Trade 3: Direct trade between NPC 10 and Player (100,000 shares)
            manager.ExecuteTrade(14, buyerInvestorId: 0, sellerInvestorId: 10, shareQuantity: 100_000L, year: 2000, month: 4);
            ctx.Assert(GetIssued() == totalShares, "SM-T14d", "Supply conserved after direct investor trade");
        }

        private static void Test_SM_T15_WeightedAverageCostBasis(TestContext ctx)
        {
            var finance = new MockStockFinancialService(initialCash: 10_000_000L);
            var manager = new StockMarketManager(financialService: finance);

            var company = CreatePublicCompany(15, "Xi Technologies", "XI", 1_000_000L, 500_000L, sharePrice: 10.00m);
            manager.RegisterCompany(company);

            // Buy 1: 1,000 shares @ $10.00
            manager.BuyShares(15, 0, 1_000L, 2000, 1);
            var port1 = manager.GetPortfolio(0);
            ctx.Assert(port1.GetHolding(15).AverageCostBasis == 10.00m, "SM-T15a", "Initial cost basis is $10.00");

            // Change share price to $20.00
            company.SharePrice = 20.00m;

            // Buy 2: 1,000 shares @ $20.00
            // Weighted average: (1,000 * $10 + 1,000 * $20) / 2,000 = $15.00
            manager.BuyShares(15, 0, 1_000L, 2000, 2);
            var port2 = manager.GetPortfolio(0);
            ctx.Assert(port2.GetShares(15) == 2_000L, "SM-T15b", "Total shares owned is 2,000");
            ctx.Assert(port2.GetHolding(15).AverageCostBasis == 15.00m, "SM-T15c", "Weighted average cost basis updated to $15.00");
        }

        private static void Test_SM_T16_CompleteLiquidation(TestContext ctx)
        {
            var finance = new MockStockFinancialService(initialCash: 100_000L);
            var manager = new StockMarketManager(financialService: finance);

            var company = CreatePublicCompany(16, "Omicron Studios", "OMI", 1_000_000L, 200_000L, sharePrice: 10.00m);
            manager.RegisterCompany(company);

            manager.BuyShares(16, 0, 500L, 2000, 1);
            ctx.Assert(manager.GetPortfolio(0).GetShares(16) == 500L, "SM-T16a", "Holding established");

            // Sell all 500 shares
            manager.SellShares(16, 0, 500L, 2000, 2);
            var port = manager.GetPortfolio(0);
            ctx.Assert(port.GetShares(16) == 0L, "SM-T16b", "Holding balance is 0");
            ctx.Assert(!port.HasHolding(16), "SM-T16c", "Holding removed from portfolio dictionary on complete liquidation");
        }

        private static void Test_SM_T17_PersistenceRoundTrip(TestContext ctx)
        {
            var finance = new MockStockFinancialService(initialCash: 500_000L);
            var manager1 = new StockMarketManager(financialService: finance);

            var company = CreatePublicCompany(17, "Pi Productions", "PI", 2_000_000L, 500_000L, sharePrice: 25.00m);
            manager1.RegisterCompany(company);

            manager1.BuyShares(17, 0, 2_000L, 2004, 3);
            manager1.SellShares(17, 0, 500L, 2004, 5);

            // Serialize
            JToken serialized = manager1.SaveData();

            // Rehydrate in clean manager
            var manager2 = new StockMarketManager();
            manager2.LoadData(serialized);

            var rehydratedCompany = manager2.GetCompany(17);
            ctx.Assert(rehydratedCompany != null, "SM-T17a", "Company rehydrated");
            ctx.Assert(rehydratedCompany.FloatShares == 498_500L, "SM-T17b", "Float shares preserved (500k - 2k + 500 = 498,500)");

            var rehydratedPort = manager2.GetPortfolio(0);
            ctx.Assert(rehydratedPort.GetShares(17) == 1_500L, "SM-T17c", "Player holding preserved (1,500 shares)");

            ctx.Assert(manager2.Data.Transactions.Count == 2, "SM-T17d", "2 transactions preserved in history");
            ctx.Assert(manager2.Data.Transactions[0].TransactionType == StockTransactionType.Buy, "SM-T17e", "Buy transaction preserved");
            ctx.Assert(manager2.Data.Transactions[1].TransactionType == StockTransactionType.Sell, "SM-T17f", "Sell transaction preserved");
        }

        #endregion
    }
}

