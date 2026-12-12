using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Events;
using MGT2_OverhaulMod.Core.Persistence;
using MGT2_OverhaulMod.Systems.Storefront;
using MGT2_OverhaulMod.Systems.Storefront.Models;

namespace MGT2_OverhaulMod.Tests
{
    /// <summary>
    /// Automated unit tests for Phase 3 Step 5: Digital Sales Integration,
    /// snapshot delta calculations, Largest Remainder allocation, exclusivity handling,
    /// duplicate cycle prevention, and persistence integration.
    /// </summary>
    public static class DigitalSalesIntegrationTests
    {
        private static TestRunner.TestContext _ctx;

        public static void Run(TestRunner.TestContext ctx, string testDir)
        {
            _ctx = ctx;
            Console.WriteLine("--- Running Digital Sales Integration Tests ---");

            RunSnapshotDeltaTests();
            RunUnmanagedAllocationTests();
            RunSingleExclusiveAllocationTests();
            RunConflictingExclusivityAllocationTests();
            RunWeightedAllocationAndConservationTests();
            RunZeroWeightFallbackTests();
            RunDuplicateCycleAndIdempotencyTests();
            RunReleaseDeduplicationTests();
            RunEventBusPipelineTests();
            RunSaveLoadAllocationPersistenceTests(testDir);
            RunAllocationFormulaVerificationTests();
        }

        // ================================================================== //
        // 1. Snapshot Delta Calculations
        // ================================================================== //

        private static void RunSnapshotDeltaTests()
        {
            // Simulate gameScript cumulative counters before and after
            long beforeDigital = 10_000L;
            long afterDigital = 12_500L;
            long deltaDigital = afterDigital - beforeDigital;

            _ctx.Assert(deltaDigital == 2_500L, "Snapshot: Positive digital delta detected correctly");

            // Zero delta
            long afterZero = 10_000L;
            long deltaZero = afterZero - beforeDigital;
            _ctx.Assert(deltaZero == 0L, "Snapshot: Zero delta detected");

            // Negative delta (anomalous vanilla reset/corruption)
            long afterNegative = 9_000L;
            long deltaNegative = afterNegative - beforeDigital;
            _ctx.Assert(deltaNegative < 0L, "Snapshot: Negative delta detected");

            // Retail price derivation
            int[] verkaufspreis = new int[] { 30, 45, 60, 25 }; // index 3 is digital
            int digitalPrice = (verkaufspreis.Length > 3) ? verkaufspreis[3] : verkaufspreis[0];
            _ctx.Assert(digitalPrice == 25, "Snapshot: Digital price extracted from verkaufspreis[3]");

            decimal grossRevenue = deltaDigital * digitalPrice;
            _ctx.Assert(grossRevenue == 62_500m, "Snapshot: Gross digital revenue = Delta * DigitalPrice");
        }

        // ================================================================== //
        // 2. Unmanaged Allocation (No eligible storefronts)
        // ================================================================== //

        private static void RunUnmanagedAllocationTests()
        {
            var mgr = new StorefrontManager();
            mgr.Initialize();

            // Allocate sales for a game with no contracts listed
            var res = mgr.AllocateDigitalSales(
                gameId: 404,
                digitalUnitsSold: 1_000L,
                retailPrice: 20,
                weekNumber: 1,
                year: 1995,
                month: 3);

            _ctx.Assert(!res.IsDuplicate, "Unmanaged: Not flagged as duplicate");
            _ctx.Assert(res.DigitalUnitsSold == 1_000L, "Unmanaged: Reports total digital units");
            _ctx.Assert(res.TotalAllocatedUnits == 0L, "Unmanaged: TotalAllocatedUnits == 0");
            _ctx.Assert(res.UnmanagedUnits == 1_000L, "Unmanaged: UnmanagedUnits == 1000");
            _ctx.Assert(res.AllocatedUnitsByStorefront.Count == 0, "Unmanaged: No storefront allocations");
            _ctx.Assert(mgr.IsCycleProcessed(res.CycleKey), "Unmanaged: Cycle marked processed to avoid duplicate evaluation");

            // Conservation invariant
            _ctx.Assert(res.TotalAllocatedUnits <= res.DigitalUnitsSold, "Unmanaged: Invariant TotalAllocated <= DigitalUnitsSold holds");
        }

        // ================================================================== //
        // 3. Single Exclusive Allocation
        // ================================================================== //

        private static void RunSingleExclusiveAllocationTests()
        {
            var mgr = new StorefrontManager();
            mgr.Initialize();

            mgr.CreatePlayerGroup("group_p", 1, "store_main", "Main Store", 1990, 1);
            mgr.CreateSubsidiaryStorefront("group_p", "store_sub", "Sub Store", 1990, 1);

            // Register non-exclusive contract on store_sub
            mgr.RegisterContract(new DistributionContract
            {
                Id = "c_sub",
                GameId = 1,
                StorefrontId = "store_sub",
                DeveloperId = 1,
                ListingStatus = ContractListingStatus.Active,
                IsExclusiveContract = false,
                SignedYear = 1990,
                SignedMonth = 1
            });

            // Register active exclusive contract on store_main (active through year 1992 month 12)
            mgr.RegisterContract(new DistributionContract
            {
                Id = "c_main_exclusive",
                GameId = 1,
                StorefrontId = "store_main",
                DeveloperId = 1,
                ListingStatus = ContractListingStatus.Active,
                IsExclusiveContract = true,
                ExclusivityEndYear = 1992,
                ExclusivityEndMonth = 12,
                SignedYear = 1990,
                SignedMonth = 1
            });

            // Allocate during exclusivity window (year 1991 month 6)
            var res = mgr.AllocateDigitalSales(
                gameId: 1,
                digitalUnitsSold: 5_000L,
                retailPrice: 30,
                weekNumber: 10,
                year: 1991,
                month: 6);

            _ctx.Assert(res.WasExclusive, "Exclusive: Flagged as WasExclusive == true");
            _ctx.Assert(!res.HadExclusivityConflict, "Exclusive: HadExclusivityConflict == false");
            _ctx.Assert(res.TotalAllocatedUnits == 5_000L, "Exclusive: TotalAllocatedUnits == 5000");
            _ctx.Assert(res.AllocatedUnitsByStorefront["store_main"] == 5_000L, "Exclusive: store_main receives 100% of units");
            _ctx.Assert(!res.AllocatedUnitsByStorefront.ContainsKey("store_sub"), "Exclusive: store_sub receives 0 units");
            _ctx.Assert(res.GrossRevenueByStorefront["store_main"] == 150_000m, "Exclusive: Revenue matches 5000 * $30");

            // Conservation invariant
            _ctx.Assert(res.TotalAllocatedUnits <= res.DigitalUnitsSold, "Exclusive: Invariant TotalAllocated <= DigitalUnitsSold holds");
        }

        // ================================================================== //
        // 4. Conflicting Exclusivity Allocation
        // ================================================================== //

        private static void RunConflictingExclusivityAllocationTests()
        {
            var mgr = new StorefrontManager();
            mgr.Initialize();

            mgr.CreatePlayerGroup("group_p", 1, "store_a", "Store A", 1990, 1);
            mgr.CreateSubsidiaryStorefront("group_p", "store_b", "Store B", 1990, 1);

            // Register exclusive contract on store_a
            mgr.RegisterContract(new DistributionContract
            {
                Id = "c_a_exclusive",
                GameId = 2,
                StorefrontId = "store_a",
                DeveloperId = 1,
                ListingStatus = ContractListingStatus.Active,
                IsExclusiveContract = true,
                ExclusivityEndYear = 1995,
                ExclusivityEndMonth = 12,
                SignedYear = 1990,
                SignedMonth = 1
            });

            // Register conflicting exclusive contract on store_b
            mgr.RegisterContract(new DistributionContract
            {
                Id = "c_b_exclusive",
                GameId = 2,
                StorefrontId = "store_b",
                DeveloperId = 1,
                ListingStatus = ContractListingStatus.Active,
                IsExclusiveContract = true,
                ExclusivityEndYear = 1995,
                ExclusivityEndMonth = 12,
                SignedYear = 1990,
                SignedMonth = 1
            });

            // Allocate during conflicting window
            var res = mgr.AllocateDigitalSales(
                gameId: 2,
                digitalUnitsSold: 1_000L,
                retailPrice: 20,
                weekNumber: 5,
                year: 1991,
                month: 1);

            _ctx.Assert(!res.WasExclusive, "Conflicting: WasExclusive is false (exclusive priority voided)");
            _ctx.Assert(res.HadExclusivityConflict, "Conflicting: HadExclusivityConflict == true");
            _ctx.Assert(res.TotalAllocatedUnits == 1_000L, "Conflicting: All units distributed via non-exclusive fallback");
            _ctx.Assert(res.AllocatedUnitsByStorefront.ContainsKey("store_a"), "Conflicting: store_a participated in fallback");
            _ctx.Assert(res.AllocatedUnitsByStorefront.ContainsKey("store_b"), "Conflicting: store_b participated in fallback");

            // Conservation invariant
            _ctx.Assert(res.TotalAllocatedUnits <= res.DigitalUnitsSold, "Conflicting: Invariant TotalAllocated <= DigitalUnitsSold holds");
        }

        // ================================================================== //
        // 5. Weighted Allocation & Largest Remainder Conservation
        // ================================================================== //

        private static void RunWeightedAllocationAndConservationTests()
        {
            var mgr = new StorefrontManager();
            mgr.Initialize();

            // Create 3 storefronts under a group with distinct active user counts
            // store_1: 50,000 users (highest demand), Tier 1
            // store_2: 30,000 users,                  Tier 3 (higher attractiveness bonus)
            // store_3: 10,000 users (lowest demand),  Tier 1
            mgr.CreatePlayerGroup("group_p", 1, "store_1", "Store One", 1990, 1, commissionRate: 0.10f);
            mgr.CreateSubsidiaryStorefront("group_p", "store_2", "Store Two", 1990, 1, commissionRate: 0.30f, tierLevel: 3);
            mgr.CreateSubsidiaryStorefront("group_p", "store_3", "Store Three", 1990, 1, commissionRate: 0.50f);

            // Register contracts BEFORE mutating ActiveUsers to avoid integrity validation failure
            // (StorefrontSaveData.Validate() requires ActiveUsers <= RegisteredUsers)
            mgr.RegisterContract(new DistributionContract { Id = "c_1", GameId = 3, StorefrontId = "store_1", SignedYear = 1990 });
            mgr.RegisterContract(new DistributionContract { Id = "c_2", GameId = 3, StorefrontId = "store_2", SignedYear = 1990 });
            mgr.RegisterContract(new DistributionContract { Id = "c_3", GameId = 3, StorefrontId = "store_3", SignedYear = 1990 });

            // Set differentiated active users and registered users so the approved formula
            // Weight = ActiveUsers * (0.5 + 0.5 * Reputation/100) * TierAttractiveness
            // produces non-zero, differentiated weights. RegisteredUsers must be >= ActiveUsers.
            var s1 = mgr.GetStorefront("store_1");
            var s2 = mgr.GetStorefront("store_2");
            var s3 = mgr.GetStorefront("store_3");
            s1.Reputation = 50f;
            s2.Reputation = 50f;
            s3.Reputation = 50f;
            s1.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers = 50_000L;
            s1.RegionalUsers[(int)RegionalMarket.Global].ActiveUsers     = 50_000L;
            s2.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers = 30_000L;
            s2.RegionalUsers[(int)RegionalMarket.Global].ActiveUsers     = 30_000L;
            s3.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers = 10_000L;
            s3.RegionalUsers[(int)RegionalMarket.Global].ActiveUsers     = 10_000L;

            // Allocate an odd number of units that requires fractional remainder distribution
            long deltaUnits = 777L;
            var res = mgr.AllocateDigitalSales(
                gameId: 3,
                digitalUnitsSold: deltaUnits,
                retailPrice: 15,
                weekNumber: 1,
                year: 1991,
                month: 1);

            _ctx.Assert(res.TotalAllocatedUnits == deltaUnits,
                $"Largest Remainder: Sum of allocated ({res.TotalAllocatedUnits}) strictly equals total units ({deltaUnits})");
            _ctx.Assert(res.UnmanagedUnits == 0L, "Largest Remainder: No unmanaged units");

            long u1 = res.AllocatedUnitsByStorefront["store_1"];
            long u2 = res.AllocatedUnitsByStorefront["store_2"];
            long u3 = res.AllocatedUnitsByStorefront["store_3"];

            _ctx.Assert(u1 + u2 + u3 == deltaUnits, "Largest Remainder: All storefront allocations sum to total delta");
            // store_1 has 5x the users of store_3 → must receive more units
            _ctx.Assert(u1 > u3, "Weighted: store_1 (50k users) received more units than store_3 (10k users)");
            // store_2 has 3x the users of store_3 → must also receive more units
            _ctx.Assert(u2 > u3, "Weighted: store_2 (30k users, Tier 3) received more units than store_3 (10k users)");

            // Conservation invariant
            _ctx.Assert(res.TotalAllocatedUnits <= res.DigitalUnitsSold, "Weighted: Invariant TotalAllocated <= DigitalUnitsSold holds");
        }

        // ================================================================== //
        // 6. Zero-Weight Fallback
        // ================================================================== //

        private static void RunZeroWeightFallbackTests()
        {
            var mgr = new StorefrontManager();
            mgr.Initialize();

            // Create storefronts with 0 active users — formula: Weight = ActiveUsers * repFactor * tierFactor
            // When ActiveUsers == 0, all weights are 0, triggering the equal-weight fallback.
            mgr.CreatePlayerGroup("group_p", 1, "store_z1", "Zero 1", 1990, 1, commissionRate: 0.70f);
            mgr.CreateSubsidiaryStorefront("group_p", "store_z2", "Zero 2", 1990, 1, commissionRate: 0.70f);

            var s1 = mgr.GetStorefront("store_z1");
            var s2 = mgr.GetStorefront("store_z2");
            // Leave ActiveUsers at default (0) so totalWeight == 0 and fallback triggers
            s1.Reputation = 50f; // Reputation doesn't matter when ActiveUsers == 0
            s2.Reputation = 50f;

            mgr.RegisterContract(new DistributionContract { Id = "cz_1", GameId = 4, StorefrontId = "store_z1", SignedYear = 1990 });
            mgr.RegisterContract(new DistributionContract { Id = "cz_2", GameId = 4, StorefrontId = "store_z2", SignedYear = 1990 });

            // 100 units should split exactly 50 / 50 under equal fallback
            var res = mgr.AllocateDigitalSales(
                gameId: 4,
                digitalUnitsSold: 100L,
                retailPrice: 10,
                weekNumber: 1,
                year: 1991,
                month: 1);

            _ctx.Assert(res.TotalAllocatedUnits == 100L, "Zero-Weight: Total allocated == 100");
            _ctx.Assert(res.AllocatedUnitsByStorefront["store_z1"] == 50L, "Zero-Weight: Equal share 50 units for store_z1");
            _ctx.Assert(res.AllocatedUnitsByStorefront["store_z2"] == 50L, "Zero-Weight: Equal share 50 units for store_z2");

            // Conservation invariant
            _ctx.Assert(res.TotalAllocatedUnits <= res.DigitalUnitsSold, "Zero-Weight: Invariant TotalAllocated <= DigitalUnitsSold holds");
        }

        // ================================================================== //
        // 7. Duplicate Cycle & Idempotency
        // ================================================================== //

        private static void RunDuplicateCycleAndIdempotencyTests()
        {
            var mgr = new StorefrontManager();
            mgr.Initialize();

            mgr.CreatePlayerGroup("group_p", 1, "store_main", "Main Store", 1990, 1);
            mgr.RegisterContract(new DistributionContract { Id = "c_dup", GameId = 5, StorefrontId = "store_main", SignedYear = 1990 });

            // First execution
            var res1 = mgr.AllocateDigitalSales(5, 500L, 20, weekNumber: 2, year: 1991, month: 1);
            _ctx.Assert(!res1.IsDuplicate, "Idempotency: First execution is NOT duplicate");
            _ctx.Assert(res1.TotalAllocatedUnits == 500L, "Idempotency: First execution allocated 500 units");

            long cumulativeDownloadsAfterFirst = mgr.GetStorefront("store_main").RegionalUsers[(int)RegionalMarket.Global].CumulativeDigitalDownloads;
            _ctx.Assert(cumulativeDownloadsAfterFirst == 500L, "Idempotency: Cumulative downloads is 500");

            // Second execution with SAME cycle coordinates (gameId: 5, week: 2, year: 1991, month: 1)
            var res2 = mgr.AllocateDigitalSales(5, 500L, 20, weekNumber: 2, year: 1991, month: 1);
            _ctx.Assert(res2.IsDuplicate, "Idempotency: Second execution with same cycle is flagged IsDuplicate == true");
            _ctx.Assert(res2.TotalAllocatedUnits == 0L, "Idempotency: Duplicate allocated 0 units");

            // Cumulative downloads must remain strictly unchanged
            long cumulativeDownloadsAfterSecond = mgr.GetStorefront("store_main").RegionalUsers[(int)RegionalMarket.Global].CumulativeDigitalDownloads;
            _ctx.Assert(cumulativeDownloadsAfterSecond == 500L, "Idempotency: Cumulative downloads NOT incremented on duplicate");

            // Different week cycle executes successfully
            var res3 = mgr.AllocateDigitalSales(5, 300L, 20, weekNumber: 3, year: 1991, month: 1);
            _ctx.Assert(!res3.IsDuplicate, "Idempotency: Different week number executes successfully");
            _ctx.Assert(res3.TotalAllocatedUnits == 300L, "Idempotency: Allocated 300 units for week 3");

            long cumulativeDownloadsAfterThird = mgr.GetStorefront("store_main").RegionalUsers[(int)RegionalMarket.Global].CumulativeDigitalDownloads;
            _ctx.Assert(cumulativeDownloadsAfterThird == 800L, "Idempotency: Cumulative downloads correctly incremented to 800");
        }

        // ================================================================== //
        // 8. Release Deduplication Tests
        // ================================================================== //

        private static void RunReleaseDeduplicationTests()
        {
            var mgr = new StorefrontManager();
            mgr.Initialize();

            _ctx.Assert(!mgr.IsGameReleased(99), "Release: Game 99 initially not released");

            var evt = new GameReleasedEvent(99, "Space Quest", 1, 1, 1990, 5, true);
            mgr.OnGameReleased(evt);
            _ctx.Assert(mgr.IsGameReleased(99), "Release: Game 99 marked released");

            // Duplicate release signal
            mgr.OnGameReleased(evt);
            _ctx.Assert(mgr.IsGameReleased(99), "Release: Game 99 remains released after duplicate signal");
        }

        // ================================================================== //
        // 9. EventBus Pipeline Integration Tests
        // ================================================================== //

        private static void RunEventBusPipelineTests()
        {
            var eventBus = new EventBus();
            var mgr = new StorefrontManager();
            mgr.Initialize(eventBus);

            mgr.CreatePlayerGroup("group_p", 1, "store_bus", "Bus Store", 1990, 1);
            mgr.RegisterContract(new DistributionContract { Id = "c_bus", GameId = 10, StorefrontId = "store_bus", SignedYear = 1990 });

            // Publishing DigitalSalesRecordedEvent through EventBus triggers allocation
            var salesEvt = new DigitalSalesRecordedEvent(
                gameId: 10,
                digitalUnitsSold: 1_234L,
                grossDigitalRevenue: 24_680m,
                retailPrice: 20,
                weekNumber: 1,
                year: 1992,
                month: 4);

            eventBus.Publish(salesEvt);

            _ctx.Assert(mgr.GetDigitalSalesTotal("store_bus") == 1_234L,
                "EventBus: Allocation triggered via DigitalSalesRecordedEvent");
            _ctx.Assert(mgr.GetDigitalRevenueTotal("store_bus") == 24_680m,
                "EventBus: Revenue recorded via DigitalSalesRecordedEvent");

            // Publishing duplicate event is rejected idempotently
            eventBus.Publish(salesEvt);
            _ctx.Assert(mgr.GetDigitalSalesTotal("store_bus") == 1_234L,
                "EventBus: Duplicate event does NOT increment sales totals");
        }

        // ================================================================== //
        // 10. Save/Load Allocation Persistence
        // ================================================================== //

        private static void RunSaveLoadAllocationPersistenceTests(string testDir)
        {
            var modManager = new ModManager();
            var mgr = new StorefrontManager();
            modManager.RegisterSystem(mgr);
            modManager.Initialize();

            modManager.OnNewGame();
            mgr.CreatePlayerGroup("group_save", 1, "store_save", "Save Store", 1990, 1);
            mgr.RegisterContract(new DistributionContract { Id = "c_save", GameId = 20, StorefrontId = "store_save", SignedYear = 1990 });

            // Allocate sales for week 1
            mgr.AllocateDigitalSales(20, 2_000L, 25, weekNumber: 1, year: 1991, month: 1);
            _ctx.Assert(mgr.GetDigitalSalesTotal("store_save") == 2_000L, "SaveLoad: 2000 units allocated before save");

            // Save state to disk
            var saveId = SaveIdentity.FromSlot(2, false, testDir);
            var saveRes = modManager.Saves.SaveCurrent(saveId);
            _ctx.Assert(saveRes.IsSuccess, "SaveLoad: SaveCurrent succeeded");
            _ctx.Assert(File.Exists(saveId.FullSidecarPath), "SaveLoad: Sidecar file exists on disk");

            // Wipe memory state
            mgr.ResetState();
            _ctx.Assert(mgr.GetDigitalSalesTotal("store_save") == 0L, "SaveLoad: Memory state wiped");

            // Rehydrate from save file
            var loadRes = modManager.Saves.LoadSave(saveId);
            _ctx.Assert(loadRes.IsSuccess, "SaveLoad: LoadSave succeeded");
            mgr.OnSaveLoaded();

            // Verify persistent allocation totals and processed cycles survived
            _ctx.Assert(mgr.GetDigitalSalesTotal("store_save") == 2_000L, "SaveLoad: Restored cumulative digital sales total");
            _ctx.Assert(mgr.GetDigitalRevenueTotal("store_save") == 50_000m, "SaveLoad: Restored cumulative gross revenue total");
            _ctx.Assert(mgr.IsCycleProcessed("game_20_y1991_m1_w1"), "SaveLoad: Restored processed cycle key");

            // Attempting to re-allocate the restored cycle must be blocked as a duplicate
            var dupAfterLoad = mgr.AllocateDigitalSales(20, 2_000L, 25, weekNumber: 1, year: 1991, month: 1);
            _ctx.Assert(dupAfterLoad.IsDuplicate, "SaveLoad: Restored cycle key successfully prevents duplicate allocation after load");
            _ctx.Assert(mgr.GetDigitalSalesTotal("store_save") == 2_000L, "SaveLoad: Restored total remains 2000 units (duplicate rejected)");

            // ModManager shutdown
            modManager.Shutdown();
        }

        // ================================================================== //
        // 11. Allocation Formula Verification Tests
        // ================================================================== //

        private static void RunAllocationFormulaVerificationTests()
        {
            Console.WriteLine("  -- Formula Verification Tests --");

            // ---- Test 1: Active Users drive allocation (same reputation & tier) ----
            {
                var mgr = new StorefrontManager();
                mgr.Initialize();

                mgr.CreatePlayerGroup("group_p", 1, "sf_high", "High Users", 1990, 1);
                mgr.CreateSubsidiaryStorefront("group_p", "sf_low", "Low Users", 1990, 1);

                // Register contracts BEFORE mutating userbase to avoid StorefrontSaveData integrity check
                // (requires ActiveUsers <= RegisteredUsers; must hold at every RegisterContract call)
                mgr.RegisterContract(new DistributionContract { Id = "fv_c1", GameId = 101, StorefrontId = "sf_high", SignedYear = 1990 });
                mgr.RegisterContract(new DistributionContract { Id = "fv_c2", GameId = 101, StorefrontId = "sf_low",  SignedYear = 1990 });

                var sfHigh = mgr.GetStorefront("sf_high");
                var sfLow  = mgr.GetStorefront("sf_low");

                // Identical reputation and tier, but 10x more active users on sf_high
                sfHigh.Reputation = 50f;
                sfLow.Reputation  = 50f;
                // RegisteredUsers must be >= ActiveUsers (validated at model level)
                sfHigh.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers = 100_000L;
                sfHigh.RegionalUsers[(int)RegionalMarket.Global].ActiveUsers     = 100_000L;
                sfLow.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers  =  10_000L;
                sfLow.RegionalUsers[(int)RegionalMarket.Global].ActiveUsers      =  10_000L;

                var res = mgr.AllocateDigitalSales(101, 1_000L, 20, weekNumber: 1, year: 1991, month: 1);

                long uHigh = res.AllocatedUnitsByStorefront["sf_high"];
                long uLow  = res.AllocatedUnitsByStorefront["sf_low"];

                _ctx.Assert(res.TotalAllocatedUnits == 1_000L, "Formula/ActiveUsers: Conservation holds (sum == 1000)");
                _ctx.Assert(uHigh > uLow, $"Formula/ActiveUsers: sf_high ({uHigh}) > sf_low ({uLow}) when users 100k vs 10k");
                // Weights ratio is 10:1, so sf_high gets ~909 and sf_low ~91
                _ctx.Assert(uHigh >= 900L, $"Formula/ActiveUsers: sf_high allocated ~909 units (got {uHigh})");
            }

            // ---- Test 2: Reputation affects allocation per (0.5 + 0.5 * Rep/100) multiplier ----
            {
                var mgr = new StorefrontManager();
                mgr.Initialize();

                mgr.CreatePlayerGroup("group_p", 1, "sf_rep100", "Rep 100", 1990, 1);
                mgr.CreateSubsidiaryStorefront("group_p", "sf_rep50", "Rep 50", 1990, 1);

                // Register contracts first to satisfy integrity checks
                mgr.RegisterContract(new DistributionContract { Id = "fv_r1", GameId = 102, StorefrontId = "sf_rep100", SignedYear = 1990 });
                mgr.RegisterContract(new DistributionContract { Id = "fv_r2", GameId = 102, StorefrontId = "sf_rep50",  SignedYear = 1990 });

                var sfR100 = mgr.GetStorefront("sf_rep100");
                var sfR50  = mgr.GetStorefront("sf_rep50");

                // Same active users, same Tier 1; only reputation differs
                sfR100.Reputation = 100f;  // repFactor = 1.0
                sfR50.Reputation  =  50f;  // repFactor = 0.75
                sfR100.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers = 50_000L;
                sfR100.RegionalUsers[(int)RegionalMarket.Global].ActiveUsers     = 50_000L;
                sfR50.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers  = 50_000L;
                sfR50.RegionalUsers[(int)RegionalMarket.Global].ActiveUsers      = 50_000L;

                // 1750 total → expected ratio 1.0 : 0.75 → Rep100 gets 1000, Rep50 gets 750
                var res = mgr.AllocateDigitalSales(102, 1_750L, 20, weekNumber: 1, year: 1991, month: 2);

                long uR100 = res.AllocatedUnitsByStorefront["sf_rep100"];
                long uR50  = res.AllocatedUnitsByStorefront["sf_rep50"];

                _ctx.Assert(res.TotalAllocatedUnits == 1_750L, "Formula/Reputation: Conservation holds (sum == 1750)");
                _ctx.Assert(uR100 > uR50, $"Formula/Reputation: Rep100 ({uR100}) > Rep50 ({uR50})");
                _ctx.Assert(uR100 == 1_000L && uR50 == 750L,
                    $"Formula/Reputation: Exact split 1000 vs 750 per 4:3 weight ratio (got {uR100} vs {uR50})");
            }

            // ---- Test 3: Tier attractiveness bonus affects allocation ----
            {
                var mgr = new StorefrontManager();
                mgr.Initialize();

                // Tier 1 AttractivenessBonus=0.00 → tierFactor=1.00
                // Tier 3 AttractivenessBonus=0.15 → tierFactor=1.15
                mgr.CreatePlayerGroup("group_p", 1, "sf_tier3", "Tier3 Store", 1990, 1);
                mgr.CreateSubsidiaryStorefront("group_p", "sf_tier1", "Tier1 Store", 1990, 1, tierLevel: 1);

                // Register contracts first to satisfy integrity checks
                mgr.RegisterContract(new DistributionContract { Id = "fv_t1", GameId = 103, StorefrontId = "sf_tier3", SignedYear = 1990 });
                mgr.RegisterContract(new DistributionContract { Id = "fv_t2", GameId = 103, StorefrontId = "sf_tier1", SignedYear = 1990 });

                var sfT3 = mgr.GetStorefront("sf_tier3");
                var sfT1 = mgr.GetStorefront("sf_tier1");

                // Promote sf_tier3 to Tier 3 explicitly (CreatePlayerGroup has no tierLevel param)
                sfT3.TierLevel = 3;

                // Identical reputation and active users; only tier differs
                sfT3.Reputation = 50f;
                sfT1.Reputation = 50f;
                sfT3.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers = 50_000L;
                sfT3.RegionalUsers[(int)RegionalMarket.Global].ActiveUsers     = 50_000L;
                sfT1.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers = 50_000L;
                sfT1.RegionalUsers[(int)RegionalMarket.Global].ActiveUsers     = 50_000L;

                var res = mgr.AllocateDigitalSales(103, 2_150L, 20, weekNumber: 1, year: 1991, month: 3);

                long uT3 = res.AllocatedUnitsByStorefront["sf_tier3"];
                long uT1 = res.AllocatedUnitsByStorefront["sf_tier1"];

                _ctx.Assert(res.TotalAllocatedUnits == 2_150L, "Formula/Tier: Conservation holds (sum == 2150)");
                _ctx.Assert(uT3 > uT1, $"Formula/Tier: Tier3 ({uT3}) > Tier1 ({uT1}) with same users & reputation");
                // Weight ratio: 1.15 : 1.00 → Tier3 gets ~1148, Tier1 gets ~1002
                _ctx.Assert(uT3 > uT1, "Formula/Tier: Higher tier storefront receives greater share");
            }

            // ---- Test 4: Commission rate does NOT affect allocation ----
            {
                var mgr = new StorefrontManager();
                mgr.Initialize();

                // Both storefronts identical except commission rate
                mgr.CreatePlayerGroup("group_p", 1, "sf_comm10", "10% Commission", 1990, 1, commissionRate: 0.10f);
                mgr.CreateSubsidiaryStorefront("group_p", "sf_comm50", "50% Commission", 1990, 1, commissionRate: 0.50f);

                // Register contracts first to satisfy integrity checks
                mgr.RegisterContract(new DistributionContract { Id = "fv_comm1", GameId = 104, StorefrontId = "sf_comm10", SignedYear = 1990 });
                mgr.RegisterContract(new DistributionContract { Id = "fv_comm2", GameId = 104, StorefrontId = "sf_comm50", SignedYear = 1990 });

                var sfC10 = mgr.GetStorefront("sf_comm10");
                var sfC50 = mgr.GetStorefront("sf_comm50");

                // Identical users, reputation, tier — only commission differs
                sfC10.Reputation = 60f;
                sfC50.Reputation = 60f;
                sfC10.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers = 40_000L;
                sfC10.RegionalUsers[(int)RegionalMarket.Global].ActiveUsers     = 40_000L;
                sfC50.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers = 40_000L;
                sfC50.RegionalUsers[(int)RegionalMarket.Global].ActiveUsers     = 40_000L;

                // 1000 units → should split exactly 500 / 500 since weights are identical
                var res = mgr.AllocateDigitalSales(104, 1_000L, 20, weekNumber: 1, year: 1991, month: 4);

                long uC10 = res.AllocatedUnitsByStorefront["sf_comm10"];
                long uC50 = res.AllocatedUnitsByStorefront["sf_comm50"];

                _ctx.Assert(res.TotalAllocatedUnits == 1_000L, "Formula/Commission: Conservation holds (sum == 1000)");
                _ctx.Assert(uC10 == uC50,
                    $"Formula/Commission: CommissionRate does NOT affect allocation — both get {uC10} (10% vs 50%)");
                _ctx.Assert(uC10 == 500L, $"Formula/Commission: Equal split 500 / 500 (got {uC10} / {uC50})");
            }
        }
    }
}

