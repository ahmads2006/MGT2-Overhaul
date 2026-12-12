using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Persistence;
using MGT2_OverhaulMod.Systems.Storefront;
using MGT2_OverhaulMod.Systems.Storefront.Models;
using Storefront = MGT2_OverhaulMod.Systems.Storefront.Models.Storefront;

namespace MGT2_OverhaulMod.Tests
{
    /// <summary>
    /// Automated unit tests for Phase 3 Step 7: Digital Storefronts Financial Integration.
    /// Covers Cases A, B, C of digital sales commission staging, monthly settlement dispatch,
    /// residual retention rounding policy, idempotency, persistence, and backward compatibility.
    /// </summary>
    public static class FinancialIntegrationTests
    {
        private static TestRunner.TestContext _ctx;

        private class MockFinancialService : IFinancialService
        {
            public List<(long Amount, int Category)> PayCalls { get; } = new List<(long, int)>();
            public List<(long Amount, int Category)> EarnCalls { get; } = new List<(long, int)>();
            public int PlayerId { get; set; } = 1;

            public void Pay(long amount, int category)
            {
                PayCalls.Add((amount, category));
            }

            public void Earn(long amount, int category)
            {
                EarnCalls.Add((amount, category));
            }

            public int GetPlayerDeveloperId() => PlayerId;
        }

        public static void Run(TestRunner.TestContext ctx, string testDir)
        {
            _ctx = ctx;
            Console.WriteLine("--- Running Financial Integration Tests ---");

            RunCaseAPlayerGameOnPlayerStorefrontTests();
            RunCaseBPlayerGameOnNpcStorefrontTests();
            RunCaseCNpcGameOnPlayerStorefrontTests();
            RunCombinedMonthlySettlementTests();
            RunSettlementIdempotencyTests();
            RunEmptySettlementTests();
            RunFractionalResidualRetentionTests();
            RunSaveLoadFinancialPersistenceTests(testDir);
            RunLegacySaveBackwardCompatibilityTests();
            RunLifecycleMonthPassedSettlementTests();
        }

        // ================================================================== //
        // 1. Case A: Player Game on Player Storefront
        // ================================================================== //

        private static void RunCaseAPlayerGameOnPlayerStorefrontTests()
        {
            var mgr = new StorefrontManager();
            var mockFinance = new MockFinancialService { PlayerId = 1 };
            mgr.FinancialService = mockFinance;

            // Setup Player group, primary storefront, and contract
            mgr.CreatePlayerGroup("grp_p", 1, "store_player", "Player Store", 1980, 1, 0.30f);
            mgr.RegisterContract(new DistributionContract
            {
                Id = "c_player_self",
                GameId = 101,
                StorefrontId = "store_player",
                DeveloperId = 1,
                AgreedCommissionRate = 0.30f,
                ListingStatus = ContractListingStatus.Active,
                SignedYear = 1980,
                SignedMonth = 1
            });

            // Execute sales allocation: 1000 units @ $30
            var alloc = mgr.AllocateDigitalSales(101, 1000, 30, 1, 1980, 1);

            _ctx.Assert(!alloc.IsDuplicate, "Case A: Sales allocated successfully");
            _ctx.Assert(alloc.TotalAllocatedUnits == 1000, "Case A: 1000 units allocated to player store");

            // Zero staged fees, zero staged income
            _ctx.Assert(mgr.GetPendingNpcFee("c_player_self") == 0m, "Case A: No NPC commission fee staged");
            _ctx.Assert(mgr.GetPendingPlayerIncome("c_player_self") == 0m, "Case A: No player commission income staged");
            _ctx.Assert(mgr.GetTotalPendingNpcFees() == 0m, "Case A: Total pending NPC fees is 0");
            _ctx.Assert(mgr.GetTotalPendingPlayerIncome() == 0m, "Case A: Total pending player income is 0");

            // Weekly sales callback must never mutate cash
            _ctx.Assert(mockFinance.PayCalls.Count == 0, "Case A: Zero Pay calls during weekly sales callback");
            _ctx.Assert(mockFinance.EarnCalls.Count == 0, "Case A: Zero Earn calls during weekly sales callback");

            // Run monthly settlement
            var settle = mgr.SettleMonthlyCommissions(1, 1980);
            _ctx.Assert(!settle.IsDuplicate, "Case A: Settlement executed");
            _ctx.Assert(settle.TotalNpcFeesPaid == 0L, "Case A: Total NPC fees paid is 0");
            _ctx.Assert(settle.TotalPlayerIncomeEarned == 0L, "Case A: Total player income earned is 0");
            _ctx.Assert(mockFinance.PayCalls.Count == 0, "Case A: Zero Pay calls during settlement");
            _ctx.Assert(mockFinance.EarnCalls.Count == 0, "Case A: Zero Earn calls during settlement");
        }

        // ================================================================== //
        // 2. Case B: Player Game on NPC Storefront
        // ================================================================== //

        private static void RunCaseBPlayerGameOnNpcStorefrontTests()
        {
            var mgr = new StorefrontManager();
            var mockFinance = new MockFinancialService { PlayerId = 1 };
            mgr.FinancialService = mockFinance;

            // Setup NPC storefront & contract for Player's game (DeveloperId = 1)
            mgr.RegisterNpcStorefront("grp_npc", 99, "store_npc", "SteamNPC", 1980, 1, 0.30f);
            mgr.RegisterContract(new DistributionContract
            {
                Id = "c_p_on_npc",
                GameId = 102,
                StorefrontId = "store_npc",
                DeveloperId = 1,
                AgreedCommissionRate = 0.30f,
                ListingStatus = ContractListingStatus.Active,
                SignedYear = 1980,
                SignedMonth = 1
            });

            // Execute sales allocation: 500 units @ $40 retail price, 30% commission
            // Expected commission fee: 500 * $40 * 0.30 = $6,000.00
            var alloc = mgr.AllocateDigitalSales(102, 500, 40, 2, 1980, 1);

            _ctx.Assert(alloc.TotalAllocatedUnits == 500, "Case B: 500 units allocated to NPC store");
            _ctx.Assert(mockFinance.PayCalls.Count == 0, "Case B: No immediate Pay call during weekly sales callback");

            decimal stagedFee = mgr.GetPendingNpcFee("c_p_on_npc");
            _ctx.Assert(stagedFee == 6000m, "Case B: Exactly $6,000.00 staged in PendingNpcCommissionFees");
            _ctx.Assert(mgr.GetTotalPendingPlayerIncome() == 0m, "Case B: No player income staged for NPC store sale");

            // Verify unmanaged or physical sales are not charged
            var unmanagedAlloc = mgr.AllocateDigitalSales(999, 200, 50, 2, 1980, 1);
            _ctx.Assert(unmanagedAlloc.UnmanagedUnits == 200, "Case B: Unmanaged sales detected");
            _ctx.Assert(mgr.GetTotalPendingNpcFees() == 6000m, "Case B: Unmanaged sales never generate commission fees");

            // Execute monthly settlement
            var settle = mgr.SettleMonthlyCommissions(1, 1980);

            _ctx.Assert(settle.TotalNpcFeesPaid == 6000L, "Case B: Settlement reports $6,000 paid to NPC stores");
            _ctx.Assert(mockFinance.PayCalls.Count == 1, "Case B: Pay called exactly once");
            _ctx.Assert(mockFinance.PayCalls[0].Amount == 6000L, "Case B: Pay amount is 6000");
            _ctx.Assert(mockFinance.PayCalls[0].Category == 25, "Case B: Pay category is 25 (Miscellaneous Expenses)");
            _ctx.Assert(mockFinance.EarnCalls.Count == 0, "Case B: Zero Earn calls");

            // Pending fee cleared
            _ctx.Assert(mgr.GetPendingNpcFee("c_p_on_npc") == 0m, "Case B: Pending fee cleared after settlement");
            _ctx.Assert(mgr.GetTotalPendingNpcFees() == 0m, "Case B: Total pending NPC fees is 0 after settlement");
        }

        // ================================================================== //
        // 3. Case C: NPC Game on Player Storefront
        // ================================================================== //

        private static void RunCaseCNpcGameOnPlayerStorefrontTests()
        {
            var mgr = new StorefrontManager();
            var mockFinance = new MockFinancialService { PlayerId = 1 };
            mgr.FinancialService = mockFinance;

            // Setup Player group & primary storefront
            mgr.CreatePlayerGroup("grp_p", 1, "store_player", "Player Store", 1980, 1, 0.25f);

            // NPC Game (DeveloperId = 999) listed on Player Storefront with 25% commission
            mgr.RegisterContract(new DistributionContract
            {
                Id = "c_npc_game",
                GameId = 201,
                StorefrontId = "store_player",
                DeveloperId = 999,
                AgreedCommissionRate = 0.25f,
                ListingStatus = ContractListingStatus.Active,
                SignedYear = 1980,
                SignedMonth = 1
            });

            // Execute sales allocation: 800 units @ $20 retail price
            // Expected player commission income: 800 * $20 * 0.25 = $4,000.00
            var alloc = mgr.AllocateDigitalSales(201, 800, 20, 1, 1980, 1);

            _ctx.Assert(alloc.TotalAllocatedUnits == 800, "Case C: 800 units allocated to player store");
            _ctx.Assert(mockFinance.EarnCalls.Count == 0, "Case C: No immediate Earn call during weekly sales callback");

            decimal stagedIncome = mgr.GetPendingPlayerIncome("c_npc_game");
            _ctx.Assert(stagedIncome == 4000m, "Case C: Exactly $4,000.00 staged in PendingPlayerCommissionIncome");
            _ctx.Assert(mgr.GetTotalPendingNpcFees() == 0m, "Case C: No NPC fees staged for player storefront listing");

            // Execute monthly settlement
            var settle = mgr.SettleMonthlyCommissions(1, 1980);

            _ctx.Assert(settle.TotalPlayerIncomeEarned == 4000L, "Case C: Settlement reports $4,000 earned by player");
            _ctx.Assert(mockFinance.EarnCalls.Count == 1, "Case C: Earn called exactly once");
            _ctx.Assert(mockFinance.EarnCalls[0].Amount == 4000L, "Case C: Earn amount is 4000");
            _ctx.Assert(mockFinance.EarnCalls[0].Category == 1, "Case C: Earn category is 1 (Miscellaneous Income)");
            _ctx.Assert(mockFinance.PayCalls.Count == 0, "Case C: Zero Pay calls");

            // Pending income cleared
            _ctx.Assert(mgr.GetPendingPlayerIncome("c_npc_game") == 0m, "Case C: Pending income cleared after settlement");
            _ctx.Assert(mgr.GetTotalPendingPlayerIncome() == 0m, "Case C: Total pending player income is 0 after settlement");
        }

        // ================================================================== //
        // 4. Combined Monthly Settlement (Case B + Case C)
        // ================================================================== //

        private static void RunCombinedMonthlySettlementTests()
        {
            var mgr = new StorefrontManager();
            var mockFinance = new MockFinancialService { PlayerId = 1 };
            mgr.FinancialService = mockFinance;

            mgr.CreatePlayerGroup("grp_p", 1, "store_player", "Player Store", 1980, 1, 0.30f);
            mgr.RegisterNpcStorefront("grp_npc", 99, "store_npc", "Competitor Store", 1980, 1, 0.20f);

            // Case B: Player game on NPC store (Dev = 1, Store = store_npc, 20% commission)
            mgr.RegisterContract(new DistributionContract
            {
                Id = "c_case_b",
                GameId = 301,
                StorefrontId = "store_npc",
                DeveloperId = 1,
                AgreedCommissionRate = 0.20f,
                ListingStatus = ContractListingStatus.Active,
                SignedYear = 1980,
                SignedMonth = 1
            });
            // 200 units @ $50 * 0.20 = $2,000 fee
            mgr.AllocateDigitalSales(301, 200, 50, 1, 1980, 2);

            // Case C: Third-party game on Player store (Dev = 888, Store = store_player, 30% commission)
            mgr.RegisterContract(new DistributionContract
            {
                Id = "c_case_c",
                GameId = 302,
                StorefrontId = "store_player",
                DeveloperId = 888,
                AgreedCommissionRate = 0.30f,
                ListingStatus = ContractListingStatus.Active,
                SignedYear = 1980,
                SignedMonth = 1
            });
            // 150 units @ $40 * 0.30 = $1,800 income
            mgr.AllocateDigitalSales(302, 150, 40, 1, 1980, 2);

            _ctx.Assert(mgr.GetTotalPendingNpcFees() == 2000m, "Combined: Pending NPC fee is $2,000");
            _ctx.Assert(mgr.GetTotalPendingPlayerIncome() == 1800m, "Combined: Pending player income is $1,800");

            var settle = mgr.SettleMonthlyCommissions(2, 1980);

            _ctx.Assert(settle.TotalNpcFeesPaid == 2000L, "Combined: Paid 2000");
            _ctx.Assert(settle.TotalPlayerIncomeEarned == 1800L, "Combined: Earned 1800");
            _ctx.Assert(mockFinance.PayCalls.Count == 1, "Combined: Pay called once");
            _ctx.Assert(mockFinance.PayCalls[0].Amount == 2000L && mockFinance.PayCalls[0].Category == 25, "Combined: Pay(2000, 25)");
            _ctx.Assert(mockFinance.EarnCalls.Count == 1, "Combined: Earn called once");
            _ctx.Assert(mockFinance.EarnCalls[0].Amount == 1800L && mockFinance.EarnCalls[0].Category == 1, "Combined: Earn(1800, 1)");
        }

        // ================================================================== //
        // 5. Settlement Idempotency
        // ================================================================== //

        private static void RunSettlementIdempotencyTests()
        {
            var mgr = new StorefrontManager();
            var mockFinance = new MockFinancialService { PlayerId = 1 };
            mgr.FinancialService = mockFinance;

            mgr.RegisterNpcStorefront("grp_npc", 99, "store_npc", "Competitor Store", 1980, 1, 0.30f);
            mgr.RegisterContract(new DistributionContract
            {
                Id = "c_idem",
                GameId = 401,
                StorefrontId = "store_npc",
                DeveloperId = 1,
                AgreedCommissionRate = 0.30f,
                ListingStatus = ContractListingStatus.Active,
                SignedYear = 1980,
                SignedMonth = 1
            });

            mgr.AllocateDigitalSales(401, 100, 30, 1, 1980, 3);
            _ctx.Assert(mgr.GetPendingNpcFee("c_idem") == 900m, "Idempotency: Staged $900 fee");

            // First settlement
            var s1 = mgr.SettleMonthlyCommissions(3, 1980);
            _ctx.Assert(!s1.IsDuplicate, "Idempotency: First settlement succeeds");
            _ctx.Assert(s1.TotalNpcFeesPaid == 900L, "Idempotency: First settlement paid 900");
            _ctx.Assert(mockFinance.PayCalls.Count == 1, "Idempotency: 1 Pay call after first settlement");

            // Duplicate settlement attempt for same (month, year)
            var s2 = mgr.SettleMonthlyCommissions(3, 1980);
            _ctx.Assert(s2.IsDuplicate, "Idempotency: Second settlement flagged as duplicate");
            _ctx.Assert(s2.TotalNpcFeesPaid == 0L, "Idempotency: Duplicate settlement paid 0");
            _ctx.Assert(mockFinance.PayCalls.Count == 1, "Idempotency: No additional Pay calls on duplicate");

            // Different month works
            var s3 = mgr.SettleMonthlyCommissions(4, 1980);
            _ctx.Assert(!s3.IsDuplicate, "Idempotency: Subsequent month (month 4) executes successfully");
        }

        // ================================================================== //
        // 6. Empty Settlement
        // ================================================================== //

        private static void RunEmptySettlementTests()
        {
            var mgr = new StorefrontManager();
            var mockFinance = new MockFinancialService { PlayerId = 1 };
            mgr.FinancialService = mockFinance;

            var settle = mgr.SettleMonthlyCommissions(5, 1980);

            _ctx.Assert(!settle.IsDuplicate, "Empty: Non-duplicate execution");
            _ctx.Assert(settle.TotalNpcFeesPaid == 0L, "Empty: 0 fees paid");
            _ctx.Assert(settle.TotalPlayerIncomeEarned == 0L, "Empty: 0 income earned");
            _ctx.Assert(mockFinance.PayCalls.Count == 0, "Empty: Pay not called when amount is 0");
            _ctx.Assert(mockFinance.EarnCalls.Count == 0, "Empty: Earn not called when amount is 0");
            _ctx.Assert(mgr.IsSettlementCycleProcessed("settlement_y1980_m5"), "Empty: Cycle marked processed");
        }

        // ================================================================== //
        // 7. Fractional Residual Retention Policy
        // ================================================================== //

        private static void RunFractionalResidualRetentionTests()
        {
            var mgr = new StorefrontManager();
            var mockFinance = new MockFinancialService { PlayerId = 1 };
            mgr.FinancialService = mockFinance;

            mgr.RegisterNpcStorefront("grp_npc", 99, "store_npc", "Competitor Store", 1980, 1, 0.125f);
            mgr.RegisterContract(new DistributionContract
            {
                Id = "c_frac",
                GameId = 501,
                StorefrontId = "store_npc",
                DeveloperId = 1,
                AgreedCommissionRate = 0.125f,
                ListingStatus = ContractListingStatus.Active,
                SignedYear = 1980,
                SignedMonth = 1
            });

            // 1 unit @ $15 retail price * 0.125 commission rate = $1.875 fee
            mgr.AllocateDigitalSales(501, 1, 15, 1, 1980, 6);

            _ctx.Assert(mgr.GetPendingNpcFee("c_frac") == 1.875m, "Residual: Staged $1.875 with exact decimal precision");

            // Month 6 Settlement:
            // Floor($1.875) = $1.00 paid.
            // Remainder $0.875 retained.
            var s1 = mgr.SettleMonthlyCommissions(6, 1980);
            _ctx.Assert(s1.TotalNpcFeesPaid == 1L, "Residual: Paid integer $1.00");
            _ctx.Assert(s1.ResidualNpcFeesRetained == 0.875m, "Residual: Retained $0.875 residual in result");
            _ctx.Assert(mgr.GetPendingNpcFee("c_frac") == 0.875m, "Residual: Pending dictionary retains $0.875");
            _ctx.Assert(mockFinance.PayCalls.Count == 1 && mockFinance.PayCalls[0].Amount == 1L, "Residual: Pay called with exactly $1");

            // Month 7: Add another unit sale (another $1.875)
            // Total pending becomes 0.875 + 1.875 = $2.75
            mgr.AllocateDigitalSales(501, 1, 15, 1, 1980, 7);
            _ctx.Assert(mgr.GetPendingNpcFee("c_frac") == 2.75m, "Residual: Total pending accumulated to $2.750");

            // Month 7 Settlement:
            // Floor($2.75) = $2.00 paid.
            // Remainder $0.75 retained.
            var s2 = mgr.SettleMonthlyCommissions(7, 1980);
            _ctx.Assert(s2.TotalNpcFeesPaid == 2L, "Residual: Paid integer $2.00");
            _ctx.Assert(s2.ResidualNpcFeesRetained == 0.75m, "Residual: Retained $0.75 residual in result");
            _ctx.Assert(mgr.GetPendingNpcFee("c_frac") == 0.75m, "Residual: Pending dictionary retains $0.75");
            _ctx.Assert(mockFinance.PayCalls.Count == 2 && mockFinance.PayCalls[1].Amount == 2L, "Residual: Pay called with $2");
        }

        // ================================================================== //
        // 8. Save / Load Persistence of Financial State
        // ================================================================== //

        private static void RunSaveLoadFinancialPersistenceTests(string testDir)
        {
            var modManager = new ModManager();
            var sfMgr = new StorefrontManager();
            var mockFinance = new MockFinancialService { PlayerId = 1 };
            sfMgr.FinancialService = mockFinance;
            modManager.RegisterSystem(sfMgr);
            modManager.Initialize();

            modManager.OnNewGame();

            // Populate entities, pending fees, pending income, and processed cycle keys
            sfMgr.CreatePlayerGroup("grp_p", 1, "store_player", "Player Store", 1980, 1, 0.30f);
            sfMgr.RegisterNpcStorefront("grp_npc", 99, "store_npc", "NPC Store", 1980, 1, 0.20f);
            sfMgr.RegisterContract(new DistributionContract
            {
                Id = "c_save_npc",
                GameId = 601,
                StorefrontId = "store_npc",
                DeveloperId = 1,
                AgreedCommissionRate = 0.20f,
                ListingStatus = ContractListingStatus.Active,
                SignedYear = 1980,
                SignedMonth = 1
            });
            sfMgr.RegisterContract(new DistributionContract
            {
                Id = "c_save_player",
                GameId = 602,
                StorefrontId = "store_player",
                DeveloperId = 777,
                AgreedCommissionRate = 0.15f,    // 50 * 40 * 0.15 = $300
                ListingStatus = ContractListingStatus.Active,
                SignedYear = 1980,
                SignedMonth = 1
            });

            // Settle month 7 first (empty, just to record a processed cycle key for the save/load test)
            sfMgr.SettleMonthlyCommissions(7, 1980);

            // Stage fees & income via month 8 sales (after month 7 settlement so they survive until the save)
            sfMgr.AllocateDigitalSales(601, 100, 30, 1, 1980, 8); // 100 * 30 * 0.15 = $600 NPC fee
            sfMgr.AllocateDigitalSales(602, 50, 40, 1, 1980, 8);  // 50 * 40 * 0.15 = $300 player income

            _ctx.Assert(sfMgr.GetPendingNpcFee("c_save_npc") == 600m, "SaveLoad: Staged $600 pending fee");
            _ctx.Assert(sfMgr.GetPendingPlayerIncome("c_save_player") == 300m, "SaveLoad: Staged $300 pending income");
            _ctx.Assert(sfMgr.IsSettlementCycleProcessed("settlement_y1980_m7"), "SaveLoad: Settlement cycle m7 processed");

            // Save to disk
            var saveId = SaveIdentity.FromSlot(7, false, testDir);
            var saveRes = modManager.Saves.SaveCurrent(saveId);
            _ctx.Assert(saveRes.IsSuccess, "SaveLoad: SaveCurrent succeeded with financial state");

            // Clear in-memory state
            sfMgr.ResetState();
            _ctx.Assert(sfMgr.GetTotalPendingNpcFees() == 0m, "SaveLoad: State reset on ResetState");
            _ctx.Assert(sfMgr.GetTotalPendingPlayerIncome() == 0m, "SaveLoad: State reset on ResetState");

            // Load from disk
            var loadRes = modManager.Saves.LoadSave(saveId);
            _ctx.Assert(loadRes.IsSuccess, "SaveLoad: LoadSave succeeded");
            sfMgr.OnSaveLoaded();

            // Verify rehydrated financial state
            _ctx.Assert(sfMgr.GetPendingNpcFee("c_save_npc") == 600m, "SaveLoad: Restored $600 pending NPC fee");
            _ctx.Assert(sfMgr.GetPendingPlayerIncome("c_save_player") == 300m, "SaveLoad: Restored $300 pending player income");
            _ctx.Assert(sfMgr.IsSettlementCycleProcessed("settlement_y1980_m7"), "SaveLoad: Restored settlement cycle key m7");

            // Verify cycle key prevents duplicate settlement after rehydration
            var dupSettle = sfMgr.SettleMonthlyCommissions(7, 1980);
            _ctx.Assert(dupSettle.IsDuplicate, "SaveLoad: Rehydrated cycle key prevented duplicate settlement");

            modManager.Shutdown();
        }

        // ================================================================== //
        // 9. Legacy Save Backward Compatibility
        // ================================================================== //

        private static void RunLegacySaveBackwardCompatibilityTests()
        {
            // Simulate legacy JSON without PendingPlayerCommissionIncome or ProcessedSettlementCycles
            string legacyJson = @"{
                ""Version"": 1,
                ""PlayerGroupId"": null,
                ""Groups"": {},
                ""Storefronts"": {},
                ""Infrastructures"": {},
                ""Contracts"": {},
                ""PendingNpcCommissionFees"": {}
            }";

            var data = new StorefrontSaveData();
            data.Deserialize(legacyJson);

            _ctx.Assert(data.PendingPlayerCommissionIncome != null, "Legacy: PendingPlayerCommissionIncome is not null");
            _ctx.Assert(data.PendingPlayerCommissionIncome.Count == 0, "Legacy: PendingPlayerCommissionIncome initialized empty");
            _ctx.Assert(data.ProcessedSettlementCycles != null, "Legacy: ProcessedSettlementCycles is not null");
            _ctx.Assert(data.ProcessedSettlementCycles.Count == 0, "Legacy: ProcessedSettlementCycles initialized empty");

            var errors = data.Validate();
            _ctx.Assert(errors.Count == 0, "Legacy: Rehydrated legacy model passes integrity validation");
        }

        // ================================================================== //
        // 10. Lifecycle MonthPassed Settlement Dispatch
        // ================================================================== //

        private static void RunLifecycleMonthPassedSettlementTests()
        {
            var modManager = new ModManager();
            var sfMgr = new StorefrontManager();
            var mockFinance = new MockFinancialService { PlayerId = 1 };
            sfMgr.FinancialService = mockFinance;

            modManager.RegisterSystem(sfMgr);
            modManager.Initialize();

            sfMgr.RegisterNpcStorefront("grp_npc", 99, "store_npc", "NPC Store", 1980, 1, 0.30f);
            sfMgr.RegisterContract(new DistributionContract
            {
                Id = "c_life",
                GameId = 701,
                StorefrontId = "store_npc",
                DeveloperId = 1,
                AgreedCommissionRate = 0.30f,
                ListingStatus = ContractListingStatus.Active,
                SignedYear = 1980,
                SignedMonth = 1
            });

            sfMgr.AllocateDigitalSales(701, 100, 20, 1, 1980, 9); // 100 * 20 * 0.30 = $600

            _ctx.Assert(mockFinance.PayCalls.Count == 0, "Lifecycle: 0 Pay calls before month transition");

            // Trigger lifecycle monthly progression
            modManager.OnMonthPassed(9, 1980);

            _ctx.Assert(mockFinance.PayCalls.Count == 1, "Lifecycle: Pay called once via ModManager.OnMonthPassed");
            _ctx.Assert(mockFinance.PayCalls[0].Amount == 600L && mockFinance.PayCalls[0].Category == 25, "Lifecycle: Paid $600 under Category 25");
            _ctx.Assert(sfMgr.GetPendingNpcFee("c_life") == 0m, "Lifecycle: Pending fee cleared after lifecycle dispatch");

            modManager.Shutdown();
        }
    }
}
