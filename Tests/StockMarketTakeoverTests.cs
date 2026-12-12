using System;
using System.Collections.Generic;
using MGT2_OverhaulMod.Systems.StockMarket;
using MGT2_OverhaulMod.Systems.StockMarket.Acquisitions;
using MGT2_OverhaulMod.Systems.StockMarket.Models;
using MGT2_OverhaulMod.Systems.StockMarket.Models.Enums;
using MGT2_OverhaulMod.Systems.StockMarket.Trading;
using MGT2_OverhaulMod.Systems.StockMarket.Valuation;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Tests
{
    public static class StockMarketTakeoverTests
    {
        private const int CompanyId = 72;

        public static void Run(TestRunner.TestContext ctx)
        {
            Console.WriteLine("--- Running Stock Market Takeover Tests ---");
            TestOwnershipThresholdsAndShareAvailability(ctx);
            TestAcquisitionAfterTrades(ctx);
            TestInvalidUnissuedAndFinancialFailures(ctx);
            TestVanillaFailureAndSaveLoadRecovery(ctx);
            TestNonPlayerAcquisitionStaysInLedger(ctx);
        }

        private static void TestOwnershipThresholdsAndShareAvailability(TestRunner.TestContext ctx)
        {
            ctx.Assert(GetTier(2_499) == ShareholderTier.Minority &&
                GetTier(2_500) == ShareholderTier.Significant &&
                GetTier(4_999) == ShareholderTier.Significant &&
                GetTier(5_000) == ShareholderTier.Controlling &&
                GetTier(9_999) == ShareholderTier.Controlling &&
                GetTier(10_000) == ShareholderTier.FullOwnership,
                "SM-TA01: Ownership tier thresholds retain 25%, 50%, and 100% boundaries");

            var manager = CreateManager(new MockFinancialService(10_000), new MockAcquisitionProvider(), 300, 100, 100);
            var quote = manager.GetTakeoverQuote(CompanyId, 0);

            ctx.Assert(quote.RemainingSharesForFullOwnership == 300 &&
                quote.PublicFloatShares == 100 &&
                quote.OtherInvestorShares == 100 &&
                quote.UnissuedShares == 100 &&
                !quote.CanCompleteAcquisition,
                "SM-TA02: Quote separates public float, other holders, and unissued shares");
            ctx.Assert(!manager.ValidateTakeover(CompanyId, 0).Success,
                "SM-TA03: Partial ownership is not a completed acquisition");
        }

        private static void TestAcquisitionAfterTrades(TestRunner.TestContext ctx)
        {
            var finance = new MockFinancialService(10_000);
            var provider = new MockAcquisitionProvider();
            var manager = CreateManager(finance, provider, 200, 100, 100);

            var floatPurchase = manager.BuyShares(CompanyId, 0, 100, 2000, 1);
            var fiftyPercent = manager.GetTakeoverQuote(CompanyId, 0);
            var premature = manager.ProcessAcquisition(CompanyId, 0, 2000, 1);

            ctx.Assert(floatPurchase.Success && fiftyPercent.OwnershipPercentage == 50m &&
                fiftyPercent.OwnershipTier == ShareholderTier.Controlling &&
                !fiftyPercent.AlreadyAcquired && !premature.Success &&
                provider.SynchronizationCalls == 0,
                "SM-TA04: Controlling 50% stake does not trigger vanilla acquisition");

            var finalTransfer = manager.ExecuteTrade(CompanyId, 0, 2, 100, 2000, 2);
            var record = manager.Data.Acquisitions[CompanyId];
            int transactionCount = manager.Data.Transactions.Count;
            long cashAfterTrading = finance.Cash;
            var duplicate = manager.ProcessAcquisition(CompanyId, 0, 2000, 2);

            ctx.Assert(finalTransfer.Success && record.AcquirerInvestorId == 0 &&
                manager.GetTakeoverQuote(CompanyId, 0).OwnershipTier == ShareholderTier.FullOwnership &&
                provider.SynchronizationCalls == 1 && record.VanillaSynchronized &&
                !record.VanillaSyncPending,
                "SM-TA05: Full ownership records acquisition and synchronizes player ownership");
            ctx.Assert(manager.Data.Transactions[transactionCount - 1].TransactionType == StockTransactionType.CorporateAcquisition &&
                manager.Data.Transactions[transactionCount - 1].ShareQuantity == 200 &&
                !duplicate.Success && manager.Data.Transactions.Count == transactionCount &&
                finance.Cash == cashAfterTrading && finance.Debits.Count == 2,
                "SM-TA06: Acquisition history is unique and does not charge a second payment");
            ctx.Assert(!manager.SellShares(CompanyId, 0, 1, 2000, 3).Success,
                "SM-TA07: Completed acquisition cannot be invalidated by a later stock trade");
        }

        private static void TestInvalidUnissuedAndFinancialFailures(TestRunner.TestContext ctx)
        {
            var finance = new MockFinancialService(10);
            var manager = CreateManager(finance, new MockAcquisitionProvider(), 300, 100, 100);
            var historyBefore = manager.Data.Transactions.Count;
            var purchase = manager.BuyShares(CompanyId, 0, 100, 2000, 1);
            var insufficientQuote = manager.GetTakeoverQuote(CompanyId, 0);
            var missing = manager.ProcessAcquisition(999, 0, 2000, 1);
            var incomplete = manager.ProcessAcquisition(CompanyId, 0, 2000, 1);

            ctx.Assert(!purchase.Success && finance.Cash == 10 &&
                manager.Data.Portfolios[2].GetShares(CompanyId) == 100 &&
                manager.Data.Companies[CompanyId].FloatShares == 100 &&
                manager.Data.Transactions.Count == historyBefore &&
                !manager.Data.Acquisitions.ContainsKey(CompanyId),
                "SM-TA08: Insufficient buying funds leave financial and ownership state unchanged");
            ctx.Assert(!missing.Success && !incomplete.Success &&
                insufficientQuote.UnissuedShares == 100 &&
                !insufficientQuote.CanCompleteAcquisition,
                "SM-TA09: Invalid company and unissued shares block full acquisition");

            var invalidInvestor = manager.GetTakeoverQuote(CompanyId, -1);
            ctx.Assert(!invalidInvestor.CanCompleteAcquisition &&
                !manager.ValidateTakeover(CompanyId, -1).Success,
                "SM-TA10: Negative investor IDs are rejected");
        }

        private static void TestVanillaFailureAndSaveLoadRecovery(TestRunner.TestContext ctx)
        {
            var finance = new MockFinancialService(10_000);
            var unavailableVanilla = new MockAcquisitionProvider { FailSynchronization = true };
            var manager = CreateManager(finance, unavailableVanilla, 200, 100, 100);
            manager.BuyShares(CompanyId, 0, 100, 2000, 1);
            manager.ExecuteTrade(CompanyId, 0, 2, 100, 2000, 2);

            var record = manager.Data.Acquisitions[CompanyId];
            JToken save = manager.SaveData();
            var recoveredVanilla = new MockAcquisitionProvider();
            var restored = new StockMarketManager(
                companyDataProvider: recoveredVanilla,
                financialService: new MockFinancialService(0));
            restored.LoadData(save);
            int historyCount = restored.Data.Transactions.Count;
            restored.OnSaveLoaded();

            ctx.Assert(record.VanillaSyncPending && !record.VanillaSynchronized &&
                !string.IsNullOrEmpty(record.VanillaSyncError) &&
                (bool)save["Acquisitions"][CompanyId.ToString()]["VanillaSyncPending"],
                "SM-TA11: Missing vanilla target is retained as a pending sync, not a failed ledger acquisition");
            ctx.Assert(restored.Data.Acquisitions[CompanyId].VanillaSynchronized &&
                !restored.Data.Acquisitions[CompanyId].VanillaSyncPending &&
                recoveredVanilla.SynchronizationCalls == 1 &&
                restored.Data.Transactions.Count == historyCount &&
                restored.Data.Portfolios[0].GetShares(CompanyId) == 200 &&
                restored.Data.Validate().Count == 0,
                "SM-TA12: Save/load retries vanilla synchronization without duplicate acquisition or payment");
        }

        private static void TestNonPlayerAcquisitionStaysInLedger(TestRunner.TestContext ctx)
        {
            var provider = new MockAcquisitionProvider();
            var manager = CreateManager(new MockFinancialService(10_000), provider, 200, 100, 100);
            manager.BuyShares(CompanyId, 3, 100, 2000, 1);
            var result = manager.ExecuteTrade(CompanyId, 3, 2, 100, 2000, 2);

            ctx.Assert(result.Success && manager.Data.Acquisitions[CompanyId].AcquirerInvestorId == 3 &&
                !manager.Data.Acquisitions[CompanyId].VanillaSyncPending &&
                !manager.Data.Acquisitions[CompanyId].VanillaSynchronized &&
                provider.SynchronizationCalls == 0,
                "SM-TA13: Non-player full ownership remains ledger-only");
        }

        private static ShareholderTier GetTier(long shares)
        {
            var manager = new StockMarketManager();
            manager.RegisterCompany(new StockCompany(
                CompanyId, "Threshold Company", "THR", 10_000, 1m,
                listingStatus: StockListingStatus.PubliclyTraded));
            var portfolio = new SharePortfolio(2);
            portfolio.SetShares(CompanyId, shares);
            manager.Data.Portfolios.Add(2, portfolio);
            return manager.GetTakeoverQuote(CompanyId, 2).OwnershipTier;
        }

        private static StockMarketManager CreateManager(
            MockFinancialService finance,
            MockAcquisitionProvider provider,
            long totalShares,
            long initialOwnerShares,
            long floatShares)
        {
            var manager = new StockMarketManager(
                companyDataProvider: provider,
                financialService: finance);
            manager.RegisterCompany(new StockCompany(
                CompanyId,
                "Takeover Test Company",
                "TAK",
                totalShares,
                1m,
                listingStatus: StockListingStatus.PubliclyTraded,
                floatShares: floatShares));
            manager.AllocateInitialShares(CompanyId, 2, initialOwnerShares, floatShares, 2000, 1);
            return manager;
        }

        private sealed class MockFinancialService : IStockFinancialService
        {
            public long Cash { get; private set; }
            public List<long> Debits { get; } = new List<long>();

            public MockFinancialService(long cash)
            {
                Cash = cash;
            }

            public long GetPlayerMoney() => Cash;

            public void Pay(long amount, int category)
            {
                Cash -= amount;
                Debits.Add(amount);
            }

            public void Earn(long amount, int category) => Cash += amount;
            public int GetPlayerDeveloperId() => 1;
            public void CreditCompanyCapital(int companyId, long amount, bool isPlayerOwned) { }
        }

        private sealed class MockAcquisitionProvider :
            IVanillaCompanyDataProvider,
            IVanillaAcquisitionSynchronizer
        {
            public int SynchronizationCalls { get; private set; }
            public bool FailSynchronization { get; set; }

            public long GetFirmenwert(int companyId) => 1_000_000;
            public float GetReputation(int companyId) => 2.5f;
            public bool IsPlayerCompany(int companyId) => false;
            public bool IsCompanyActive(int companyId) => true;

            public bool TrySetPlayerCompanyOwner(int companyId, int playerOwnerId, out string errorReason)
            {
                SynchronizationCalls++;
                if (FailSynchronization)
                {
                    errorReason = "Mock vanilla publisher reference is unavailable.";
                    return false;
                }

                errorReason = null;
                return true;
            }
        }
    }
}
