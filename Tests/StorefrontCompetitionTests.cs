using System;
using System.Collections.Generic;
using System.Linq;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Events;
using MGT2_OverhaulMod.Systems.Storefront;
using MGT2_OverhaulMod.Systems.Storefront.Models;
using static MGT2_OverhaulMod.Tests.TestRunner;

namespace MGT2_OverhaulMod.Tests
{
    /// <summary>
    /// Phase 3 — Step 9: Storefront Competition Simulation Tests
    ///
    /// Coverage:
    ///  SC-01  Attractiveness formula reflects reputation and tier attractiveness bonus
    ///  SC-02  Migration between active storefronts driven by reputation gap
    ///  SC-03  Migration between active storefronts driven by tier attractiveness gap
    ///  SC-04  High loyalty (1.0) prevents user loss to competitors
    ///  SC-05  Low loyalty (0.0) accelerates user loss to competitors
    ///  SC-06  Migration scales with userbase size (proportional outflow)
    ///  SC-07  Regional market isolation: stores in different regions do not compete
    ///  SC-08  Inactive storefronts cannot attract users
    ///  SC-09  Inactive storefront users gradually migrate to active competitors
    ///  SC-10  Inactive storefront users distribute proportionally to active competitor attractiveness
    ///  SC-11  No competitors: single active storefront produces zero migration
    ///  SC-12  No active competitors: inactive storefront does not migrate users when no active store exists
    ///  SC-13  Identical attractiveness produces zero migration between active stores
    ///  SC-14  Strict user conservation: total market users before == total market users after
    ///  SC-15  ActiveUsers correctly synchronized and always in [0, RegisteredUsers]
    ///  SC-16  Idempotency: running competition for same (month, year) skips duplicate processing
    ///  SC-17  Subsequent month executes successfully after previous competition cycle
    ///  SC-18  Save/Load preserves competition cycles, migration gains/losses, and user counts
    ///  SC-19  Save/Load rehydration prevents duplicate processing of already completed cycles
    ///  SC-20  OnMonthPassed lifecycle dispatches growth, competition, and settlement in sequence
    /// </summary>
    public static class StorefrontCompetitionTests
    {
        // ------------------------------------------------------------------ //
        // Helpers
        // ------------------------------------------------------------------ //

        private sealed class MockFinancialService : IFinancialService
        {
            public int PlayerId { get; set; } = 1;
            public void Pay(long amount, int category) { }
            public void Earn(long amount, int category) { }
            public int GetPlayerDeveloperId() => PlayerId;
        }

        private static StorefrontManager BuildManager()
        {
            var mgr = new StorefrontManager();
            mgr.FinancialService = new MockFinancialService { PlayerId = 1 };
            mgr.Initialize(new EventBus());
            return mgr;
        }

        private static void CreateStorefront(
            StorefrontManager mgr,
            string sfId,
            string groupId,
            string displayName,
            int tierLevel,
            float reputation,
            bool isActive,
            RegionalMarket region,
            long registeredUsers,
            long activeUsers,
            float loyalty)
        {
            if (mgr.GetPlayerGroup() == null)
            {
                mgr.CreatePlayerGroup(
                    groupId: groupId,
                    ownerDeveloperId: 1,
                    primaryStorefrontId: sfId,
                    primaryDisplayName: displayName,
                    foundedYear: 2010,
                    foundedMonth: 1,
                    commissionRate: 0.30f);
            }
            else if (mgr.GetGroup(groupId) != null)
            {
                mgr.CreateSubsidiaryStorefront(
                    groupId: groupId,
                    storefrontId: sfId,
                    displayName: displayName,
                    foundedYear: 2010,
                    foundedMonth: 1,
                    commissionRate: 0.30f);
            }
            else
            {
                mgr.RegisterNpcStorefront(
                    groupId: groupId,
                    developerId: Math.Abs(groupId.GetHashCode()) % 1000 + 2,
                    primaryStorefrontId: sfId,
                    displayName: displayName,
                    foundedYear: 2010,
                    foundedMonth: 1,
                    commissionRate: 0.30f);
            }

            var sf = mgr.GetStorefront(sfId);
            if (sf != null)
            {
                sf.TierLevel = tierLevel;
                sf.Reputation = reputation;
                sf.IsActive = isActive;
                sf.RegionalUsers.Clear();
                sf.RegionalUsers[(int)region] = new StorefrontUserbase
                {
                    Region = region,
                    RegisteredUsers = registeredUsers,
                    ActiveUsers = activeUsers,
                    Loyalty = loyalty,
                    CumulativeDigitalDownloads = 0L
                };
            }
        }

        // ------------------------------------------------------------------ //
        // Test Runner Entry Point
        // ------------------------------------------------------------------ //

        public static void Run(TestContext ctx, string tempDir)
        {
            Console.WriteLine("--- Running Storefront Competition Tests ---");

            Test_AttractivenessFormula(ctx);
            Test_ActiveStorefrontReputationMigration(ctx);
            Test_ActiveStorefrontTierMigration(ctx);
            Test_LoyaltyPreventsUserLoss(ctx);
            Test_LowLoyaltyAcceleratesUserLoss(ctx);
            Test_UserbaseScaling(ctx);
            Test_RegionalMarketIsolation(ctx);
            Test_InactiveStoreCannotAttractUsers(ctx);
            Test_InactiveStoreUsersMigrateToActive(ctx);
            Test_InactiveStoreDistributesProportionalToAttractiveness(ctx);
            Test_NoCompetitorsSingleStore(ctx);
            Test_NoActiveCompetitors(ctx);
            Test_IdenticalAttractivenessZeroMigration(ctx);
            Test_StrictUserConservation(ctx);
            Test_ActiveUsersSynchronization(ctx);
            Test_IdempotencyDuplicateSkipped(ctx);
            Test_SubsequentMonthExecutesSuccessfully(ctx);
            Test_SaveLoadPreservesMigrationData(ctx);
            Test_SaveLoadPreventsDuplicateExecution(ctx);
            Test_OnMonthPassedLifecycleSequence(ctx);
        }

        // ------------------------------------------------------------------ //
        // Tests
        // ------------------------------------------------------------------ //

        // SC-01: Attractiveness formula
        private static void Test_AttractivenessFormula(TestContext ctx)
        {
            var sfActive = new Storefront
            {
                Id = "sf1",
                IsActive = true,
                Reputation = 50f,
                TierLevel = 1 // bonus = 0
            };
            // (0.50 + 0.50 * 0.50) * 1.0 = 0.75
            double a1 = StorefrontManager.CalculateAttractiveness(sfActive);
            ctx.Assert(Math.Abs(a1 - 0.75) < 0.0001, "SC-01a: Rep 50, Tier 1 attractiveness is 0.75", $"Got {a1}");

            sfActive.Reputation = 100f;
            // (0.50 + 0.50 * 1.0) * 1.0 = 1.00
            double a2 = StorefrontManager.CalculateAttractiveness(sfActive);
            ctx.Assert(Math.Abs(a2 - 1.00) < 0.0001, "SC-01b: Rep 100, Tier 1 attractiveness is 1.00", $"Got {a2}");

            sfActive.TierLevel = 3; // bonus = 0.15
            // 1.00 * 1.15 = 1.15
            double a3 = StorefrontManager.CalculateAttractiveness(sfActive);
            ctx.Assert(Math.Abs(a3 - 1.15) < 0.0001, "SC-01c: Rep 100, Tier 3 attractiveness is 1.15", $"Got {a3}");

            sfActive.TierLevel = 5; // bonus = 0.50
            // 1.00 * 1.50 = 1.50
            double a4 = StorefrontManager.CalculateAttractiveness(sfActive);
            ctx.Assert(Math.Abs(a4 - 1.50) < 0.0001, "SC-01d: Rep 100, Tier 5 attractiveness is 1.50", $"Got {a4}");

            var sfInactive = new Storefront
            {
                Id = "sf2",
                IsActive = false,
                Reputation = 100f,
                TierLevel = 5
            };
            double aInactive = StorefrontManager.CalculateAttractiveness(sfInactive);
            ctx.Assert(aInactive == 0.0, "SC-01e: Inactive storefront attractiveness is strictly 0.0", $"Got {aInactive}");
        }

        // SC-02: Active storefront reputation migration
        private static void Test_ActiveStorefrontReputationMigration(TestContext ctx)
        {
            var mgr = BuildManager();
            CreateStorefront(mgr, "sf_low", "grp_a", "LowRepStore", tierLevel: 1, reputation: 30f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);
            CreateStorefront(mgr, "sf_high", "grp_b", "HighRepStore", tierLevel: 1, reputation: 90f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);

            var res = mgr.SimulateStorefrontCompetition(1, 2015);

            var lowAfter = mgr.GetStorefront("sf_low").RegionalUsers[(int)RegionalMarket.Global];
            var highAfter = mgr.GetStorefront("sf_high").RegionalUsers[(int)RegionalMarket.Global];

            ctx.Assert(res.TotalUsersMigrated > 0, "SC-02a: TotalUsersMigrated > 0 when reputation gap exists");
            ctx.Assert(lowAfter.RegisteredUsers < 10_000, "SC-02b: Lower-reputation storefront loses users", $"Got {lowAfter.RegisteredUsers}");
            ctx.Assert(highAfter.RegisteredUsers > 10_000, "SC-02c: Higher-reputation storefront gains users", $"Got {highAfter.RegisteredUsers}");
            ctx.Assert(lowAfter.RegisteredUsers + highAfter.RegisteredUsers == 20_000, "SC-02d: Total users conserved between active stores");
            ctx.Assert(mgr.GetMigrationLosses("sf_low") > 0, "SC-02e: MigrationLosses recorded for sf_low");
            ctx.Assert(mgr.GetMigrationGains("sf_high") > 0, "SC-02f: MigrationGains recorded for sf_high");
        }

        // SC-03: Active storefront tier migration
        private static void Test_ActiveStorefrontTierMigration(TestContext ctx)
        {
            var mgr = BuildManager();
            CreateStorefront(mgr, "sf_tier1", "grp_a", "Tier1Store", tierLevel: 1, reputation: 50f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);
            CreateStorefront(mgr, "sf_tier4", "grp_b", "Tier4Store", tierLevel: 4, reputation: 50f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);

            var res = mgr.SimulateStorefrontCompetition(1, 2015);

            var t1After = mgr.GetStorefront("sf_tier1").RegionalUsers[(int)RegionalMarket.Global];
            var t4After = mgr.GetStorefront("sf_tier4").RegionalUsers[(int)RegionalMarket.Global];

            ctx.Assert(t1After.RegisteredUsers < 10_000, "SC-03a: Lower-tier storefront loses users to higher-tier competitor", $"Got {t1After.RegisteredUsers}");
            ctx.Assert(t4After.RegisteredUsers > 10_000, "SC-03b: Higher-tier storefront gains users from lower-tier competitor", $"Got {t4After.RegisteredUsers}");
            ctx.Assert(t1After.RegisteredUsers + t4After.RegisteredUsers == 20_000, "SC-03c: Conservation held during tier migration");
        }

        // SC-04: High loyalty (1.0) prevents user loss
        private static void Test_LoyaltyPreventsUserLoss(TestContext ctx)
        {
            var mgr = BuildManager();
            // sf_loyal has lower reputation and tier, but 100% loyalty
            CreateStorefront(mgr, "sf_loyal", "grp_a", "LoyalStore", tierLevel: 1, reputation: 10f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 1.0f);
            CreateStorefront(mgr, "sf_dominant", "grp_b", "DominantStore", tierLevel: 5, reputation: 100f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);

            var res = mgr.SimulateStorefrontCompetition(1, 2015);

            var loyalAfter = mgr.GetStorefront("sf_loyal").RegionalUsers[(int)RegionalMarket.Global];
            ctx.Assert(loyalAfter.RegisteredUsers == 10_000, "SC-04a: 100% loyal users do not migrate to better competitor", $"Got {loyalAfter.RegisteredUsers}");
            ctx.Assert(mgr.GetMigrationLosses("sf_loyal") == 0, "SC-04b: Zero migration losses for loyalty 1.0");
        }

        // SC-05: Low loyalty accelerates user loss
        private static void Test_LowLoyaltyAcceleratesUserLoss(TestContext ctx)
        {
            // Case 1: Loyalty 0.5
            var mgr1 = BuildManager();
            CreateStorefront(mgr1, "sf_mid", "grp_a", "MidStore", tierLevel: 1, reputation: 30f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);
            CreateStorefront(mgr1, "sf_top", "grp_b", "TopStore", tierLevel: 4, reputation: 90f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);
            mgr1.SimulateStorefrontCompetition(1, 2015);
            long lossAtMidLoyalty = mgr1.GetMigrationLosses("sf_mid");

            // Case 2: Loyalty 0.0
            var mgr2 = BuildManager();
            CreateStorefront(mgr2, "sf_zero", "grp_a", "ZeroStore", tierLevel: 1, reputation: 30f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.0f);
            CreateStorefront(mgr2, "sf_top", "grp_b", "TopStore", tierLevel: 4, reputation: 90f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);
            mgr2.SimulateStorefrontCompetition(1, 2015);
            long lossAtZeroLoyalty = mgr2.GetMigrationLosses("sf_zero");

            ctx.Assert(lossAtZeroLoyalty > lossAtMidLoyalty,
                "SC-05: Loyalty 0.0 loses more users than Loyalty 0.5",
                $"ZeroLoyaltyLoss={lossAtZeroLoyalty}, MidLoyaltyLoss={lossAtMidLoyalty}");
        }

        // SC-06: Migration scales with userbase size
        private static void Test_UserbaseScaling(TestContext ctx)
        {
            var mgr = BuildManager();
            // Small store with 1,000 users vs Large store with 100,000 users, same competitor
            CreateStorefront(mgr, "sf_small", "grp_a", "SmallStore", tierLevel: 1, reputation: 20f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 1_000, activeUsers: 500, loyalty: 0.5f);
            CreateStorefront(mgr, "sf_large", "grp_b", "LargeStore", tierLevel: 1, reputation: 20f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 100_000, activeUsers: 50_000, loyalty: 0.5f);
            CreateStorefront(mgr, "sf_leader", "grp_c", "LeaderStore", tierLevel: 3, reputation: 80f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.8f);

            mgr.SimulateStorefrontCompetition(1, 2015);

            long smallLoss = mgr.GetMigrationLosses("sf_small");
            long largeLoss = mgr.GetMigrationLosses("sf_large");

            ctx.Assert(largeLoss > smallLoss * 50,
                "SC-06: Outflow scales proportionally with registered users",
                $"LargeLoss={largeLoss}, SmallLoss={smallLoss}");
        }

        // SC-07: Regional market isolation
        private static void Test_RegionalMarketIsolation(TestContext ctx)
        {
            var mgr = BuildManager();
            // sf_na in NorthAmerica (rep 100), sf_eu in Europe (rep 20)
            CreateStorefront(mgr, "sf_na", "grp_a", "NAStore", tierLevel: 3, reputation: 100f, isActive: true,
                region: RegionalMarket.NorthAmerica, registeredUsers: 20_000, activeUsers: 10_000, loyalty: 0.5f);
            CreateStorefront(mgr, "sf_eu", "grp_b", "EUStore", tierLevel: 1, reputation: 20f, isActive: true,
                region: RegionalMarket.Europe, registeredUsers: 20_000, activeUsers: 10_000, loyalty: 0.5f);

            var res = mgr.SimulateStorefrontCompetition(1, 2015);

            var naUb = mgr.GetStorefront("sf_na").RegionalUsers[(int)RegionalMarket.NorthAmerica];
            var euUb = mgr.GetStorefront("sf_eu").RegionalUsers[(int)RegionalMarket.Europe];

            ctx.Assert(res.TotalUsersMigrated == 0, "SC-07a: Zero users migrate across isolated regional markets");
            ctx.Assert(naUb.RegisteredUsers == 20_000, "SC-07b: North America users unchanged");
            ctx.Assert(euUb.RegisteredUsers == 20_000, "SC-07c: Europe users unchanged");
        }

        // SC-08: Inactive storefronts cannot attract users
        private static void Test_InactiveStoreCannotAttractUsers(TestContext ctx)
        {
            var mgr = BuildManager();
            // sf_dead is inactive with high reputation and tier
            CreateStorefront(mgr, "sf_dead", "grp_a", "DeadStore", tierLevel: 5, reputation: 100f, isActive: false,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);
            // sf_alive is active with low reputation and tier
            CreateStorefront(mgr, "sf_alive", "grp_b", "AliveStore", tierLevel: 1, reputation: 20f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);

            var res = mgr.SimulateStorefrontCompetition(1, 2015);

            ctx.Assert(mgr.GetMigrationGains("sf_dead") == 0,
                "SC-08a: Inactive storefront never gains migrating users");
            var deadAfter = mgr.GetStorefront("sf_dead").RegionalUsers[(int)RegionalMarket.Global];
            ctx.Assert(deadAfter.RegisteredUsers < 10_000,
                "SC-08b: Inactive storefront loses users to active competitor");
        }

        // SC-09: Inactive storefront users gradually migrate to active
        private static void Test_InactiveStoreUsersMigrateToActive(TestContext ctx)
        {
            var mgr = BuildManager();
            CreateStorefront(mgr, "sf_closed", "grp_a", "ClosedStore", tierLevel: 1, reputation: 50f, isActive: false,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);
            CreateStorefront(mgr, "sf_active", "grp_b", "ActiveStore", tierLevel: 1, reputation: 50f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 5_000, activeUsers: 2_500, loyalty: 0.5f);

            var res = mgr.SimulateStorefrontCompetition(1, 2015);

            var closedUb = mgr.GetStorefront("sf_closed").RegionalUsers[(int)RegionalMarket.Global];
            var activeUb = mgr.GetStorefront("sf_active").RegionalUsers[(int)RegionalMarket.Global];

            // Inactive migration rate at loyalty 0.5: 0.05 + 0.05*(1-0.5) = 0.075 (7.5% = 750 users)
            ctx.Assert(closedUb.RegisteredUsers == 9_250, "SC-09a: Closed store lost 750 users (7.5%)", $"Got {closedUb.RegisteredUsers}");
            ctx.Assert(activeUb.RegisteredUsers == 5_750, "SC-09b: Active store gained 750 users", $"Got {activeUb.RegisteredUsers}");
            ctx.Assert(closedUb.RegisteredUsers + activeUb.RegisteredUsers == 15_000, "SC-09c: Total users conserved during inactive migration");
        }

        // SC-10: Inactive storefront users distribute proportionally to attractiveness
        private static void Test_InactiveStoreDistributesProportionalToAttractiveness(TestContext ctx)
        {
            var mgr = BuildManager();
            CreateStorefront(mgr, "sf_closed", "grp_a", "ClosedStore", tierLevel: 1, reputation: 50f, isActive: false,
                region: RegionalMarket.Global, registeredUsers: 20_000, activeUsers: 10_000, loyalty: 0.5f);
            // sf_top has higher attractiveness than sf_bottom
            CreateStorefront(mgr, "sf_top", "grp_b", "TopStore", tierLevel: 3, reputation: 90f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 5_000, activeUsers: 2_500, loyalty: 0.8f);
            CreateStorefront(mgr, "sf_bottom", "grp_c", "BottomStore", tierLevel: 1, reputation: 30f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 5_000, activeUsers: 2_500, loyalty: 0.8f);

            mgr.SimulateStorefrontCompetition(1, 2015);

            long topGains = mgr.GetMigrationGains("sf_top");
            long bottomGains = mgr.GetMigrationGains("sf_bottom");

            ctx.Assert(topGains > bottomGains,
                "SC-10: More attractive active store receives more migrants from inactive store",
                $"TopGains={topGains}, BottomGains={bottomGains}");
        }

        // SC-11: No competitors (single active store in region)
        private static void Test_NoCompetitorsSingleStore(TestContext ctx)
        {
            var mgr = BuildManager();
            CreateStorefront(mgr, "sf_solo", "grp_a", "SoloStore", tierLevel: 1, reputation: 50f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);

            var res = mgr.SimulateStorefrontCompetition(1, 2015);

            var soloUb = mgr.GetStorefront("sf_solo").RegionalUsers[(int)RegionalMarket.Global];
            ctx.Assert(res.TotalUsersMigrated == 0, "SC-11a: Zero users migrated when storefront has no competitors");
            ctx.Assert(soloUb.RegisteredUsers == 10_000, "SC-11b: Solo store users unaffected");
        }

        // SC-12: No active competitors (only inactive store in region)
        private static void Test_NoActiveCompetitors(TestContext ctx)
        {
            var mgr = BuildManager();
            CreateStorefront(mgr, "sf_dead_only", "grp_a", "DeadOnlyStore", tierLevel: 1, reputation: 50f, isActive: false,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);

            var res = mgr.SimulateStorefrontCompetition(1, 2015);

            var ub = mgr.GetStorefront("sf_dead_only").RegionalUsers[(int)RegionalMarket.Global];
            ctx.Assert(res.TotalUsersMigrated == 0, "SC-12a: Zero migration when no active competitors exist");
            ctx.Assert(ub.RegisteredUsers == 10_000, "SC-12b: Inactive store users do not vanish without eligible competitors");
        }

        // SC-13: Identical attractiveness produces zero migration
        private static void Test_IdenticalAttractivenessZeroMigration(TestContext ctx)
        {
            var mgr = BuildManager();
            CreateStorefront(mgr, "sf_twin1", "grp_a", "Twin1", tierLevel: 2, reputation: 60f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);
            CreateStorefront(mgr, "sf_twin2", "grp_b", "Twin2", tierLevel: 2, reputation: 60f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);

            var res = mgr.SimulateStorefrontCompetition(1, 2015);

            ctx.Assert(res.TotalUsersMigrated == 0, "SC-13: Stores with identical attractiveness experience zero migration");
        }

        // SC-14: Strict user conservation
        private static void Test_StrictUserConservation(TestContext ctx)
        {
            var mgr = BuildManager();
            CreateStorefront(mgr, "sf1", "grp1", "Store1", tierLevel: 1, reputation: 20f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 15_342, activeUsers: 8_000, loyalty: 0.3f);
            CreateStorefront(mgr, "sf2", "grp2", "Store2", tierLevel: 2, reputation: 45f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 27_891, activeUsers: 14_000, loyalty: 0.6f);
            CreateStorefront(mgr, "sf3", "grp3", "Store3", tierLevel: 4, reputation: 85f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 43_110, activeUsers: 25_000, loyalty: 0.7f);
            CreateStorefront(mgr, "sf4", "grp4", "Store4", tierLevel: 1, reputation: 35f, isActive: false,
                region: RegionalMarket.Global, registeredUsers: 9_445, activeUsers: 4_000, loyalty: 0.4f);

            long totalBefore = 15_342 + 27_891 + 43_110 + 9_445;

            var res = mgr.SimulateStorefrontCompetition(1, 2015);

            long totalAfter = mgr.GetAllStorefronts()
                .Sum(sf => sf.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers);

            ctx.Assert(totalAfter == totalBefore,
                "SC-14a: Strict user conservation across 4 competing storefronts",
                $"Before={totalBefore}, After={totalAfter}");

            long totalGains = mgr.GetAllStorefronts().Sum(sf => mgr.GetMigrationGains(sf.Id));
            long totalLosses = mgr.GetAllStorefronts().Sum(sf => mgr.GetMigrationLosses(sf.Id));
            ctx.Assert(totalGains == totalLosses,
                "SC-14b: Total migration gains exactly equal total losses",
                $"Gains={totalGains}, Losses={totalLosses}");
            ctx.Assert(totalGains == res.TotalUsersMigrated,
                "SC-14c: TotalUsersMigrated matches sum of individual gains",
                $"ResultTotal={res.TotalUsersMigrated}, SumGains={totalGains}");
        }

        // SC-15: ActiveUsers correctly synchronized
        private static void Test_ActiveUsersSynchronization(TestContext ctx)
        {
            var mgr = BuildManager();
            CreateStorefront(mgr, "sf_low", "grp_a", "LowStore", tierLevel: 1, reputation: 20f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.3f);
            CreateStorefront(mgr, "sf_high", "grp_b", "HighStore", tierLevel: 3, reputation: 80f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.8f);

            mgr.SimulateStorefrontCompetition(1, 2015);

            foreach (var sf in mgr.GetAllStorefronts())
            {
                var ub = sf.RegionalUsers[(int)RegionalMarket.Global];
                ctx.Assert(ub.ActiveUsers >= 0, $"SC-15a: {sf.Id} ActiveUsers >= 0 ({ub.ActiveUsers})");
                ctx.Assert(ub.ActiveUsers <= ub.RegisteredUsers, $"SC-15b: {sf.Id} ActiveUsers <= RegisteredUsers ({ub.ActiveUsers} <= {ub.RegisteredUsers})");
                ctx.Assert(ub.Validate().Count == 0, $"SC-15c: {sf.Id} StorefrontUserbase validation passes without errors");
            }
        }

        // SC-16: Idempotency duplicate skipped
        private static void Test_IdempotencyDuplicateSkipped(TestContext ctx)
        {
            var mgr = BuildManager();
            CreateStorefront(mgr, "sf_a", "grp_a", "StoreA", tierLevel: 1, reputation: 30f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);
            CreateStorefront(mgr, "sf_b", "grp_b", "StoreB", tierLevel: 3, reputation: 80f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);

            var res1 = mgr.SimulateStorefrontCompetition(3, 2015);
            ctx.Assert(!res1.IsDuplicate, "SC-16a: First competition run is not a duplicate");
            ctx.Assert(res1.TotalUsersMigrated > 0, "SC-16b: First run migrates users");

            long regA1 = mgr.GetStorefront("sf_a").RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers;

            // Second run for same month and year
            var res2 = mgr.SimulateStorefrontCompetition(3, 2015);
            ctx.Assert(res2.IsDuplicate, "SC-16c: Second competition run for same month is flagged as duplicate");
            ctx.Assert(res2.TotalUsersMigrated == 0, "SC-16d: Duplicate run executes zero transfers");

            long regA2 = mgr.GetStorefront("sf_a").RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers;
            ctx.Assert(regA1 == regA2, "SC-16e: Duplicate run does not alter userbase counts");
        }

        // SC-17: Subsequent month executes successfully
        private static void Test_SubsequentMonthExecutesSuccessfully(TestContext ctx)
        {
            var mgr = BuildManager();
            CreateStorefront(mgr, "sf_a", "grp_a", "StoreA", tierLevel: 1, reputation: 30f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);
            CreateStorefront(mgr, "sf_b", "grp_b", "StoreB", tierLevel: 3, reputation: 80f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);

            var resM3 = mgr.SimulateStorefrontCompetition(3, 2015);
            var resM4 = mgr.SimulateStorefrontCompetition(4, 2015);

            ctx.Assert(!resM4.IsDuplicate, "SC-17a: Subsequent month (month 4) is not a duplicate");
            ctx.Assert(resM4.TotalUsersMigrated > 0, "SC-17b: Subsequent month migrates users");
            ctx.Assert(mgr.IsCompetitionCycleProcessed("competition_y2015_m3"), "SC-17c: Month 3 cycle recorded");
            ctx.Assert(mgr.IsCompetitionCycleProcessed("competition_y2015_m4"), "SC-17d: Month 4 cycle recorded");
        }

        // SC-18: Save/Load preserves migration data
        private static void Test_SaveLoadPreservesMigrationData(TestContext ctx)
        {
            var mgr = BuildManager();
            CreateStorefront(mgr, "sf_a", "grp_a", "StoreA", tierLevel: 1, reputation: 25f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);
            CreateStorefront(mgr, "sf_b", "grp_b", "StoreB", tierLevel: 3, reputation: 85f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);

            mgr.SimulateStorefrontCompetition(1, 2015);

            long regA = mgr.GetStorefront("sf_a").RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers;
            long regB = mgr.GetStorefront("sf_b").RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers;
            long gainsB = mgr.GetMigrationGains("sf_b");
            long lossesA = mgr.GetMigrationLosses("sf_a");

            // Serialize & deserialize
            var json = mgr.RawData.Serialize();
            var restoredData = StorefrontSaveData.CreateDefault();
            restoredData.Deserialize(json);

            ctx.Assert(restoredData.ProcessedCompetitionCycles.Contains("competition_y2015_m1"),
                "SC-18a: Competition cycle key preserved in save data");
            ctx.Assert(restoredData.StorefrontMigrationGains["sf_b"] == gainsB,
                "SC-18b: Migration gains preserved across save/load",
                $"Expected={gainsB}, Got={restoredData.StorefrontMigrationGains["sf_b"]}");
            ctx.Assert(restoredData.StorefrontMigrationLosses["sf_a"] == lossesA,
                "SC-18c: Migration losses preserved across save/load",
                $"Expected={lossesA}, Got={restoredData.StorefrontMigrationLosses["sf_a"]}");

            var sfA = restoredData.Storefronts["sf_a"].RegionalUsers[(int)RegionalMarket.Global];
            var sfB = restoredData.Storefronts["sf_b"].RegionalUsers[(int)RegionalMarket.Global];
            ctx.Assert(sfA.RegisteredUsers == regA, "SC-18d: sf_a registered users preserved across save/load");
            ctx.Assert(sfB.RegisteredUsers == regB, "SC-18e: sf_b registered users preserved across save/load");
            ctx.Assert(restoredData.Validate().Count == 0, "SC-18f: Restored save data passes referential integrity validation");
        }

        // SC-19: Save/Load prevents duplicate execution
        private static void Test_SaveLoadPreventsDuplicateExecution(TestContext ctx)
        {
            var mgr1 = BuildManager();
            CreateStorefront(mgr1, "sf_a", "grp_a", "StoreA", tierLevel: 1, reputation: 30f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);
            CreateStorefront(mgr1, "sf_b", "grp_b", "StoreB", tierLevel: 3, reputation: 80f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);

            mgr1.SimulateStorefrontCompetition(2, 2016);

            string json = mgr1.RawData.Serialize();

            // Rehydrate in a new manager
            var mgr2 = BuildManager();
            mgr2.RawData.Deserialize(json);

            // Attempting to simulate the same cycle in the rehydrated manager must be flagged as duplicate
            var res = mgr2.SimulateStorefrontCompetition(2, 2016);
            ctx.Assert(res.IsDuplicate, "SC-19: Rehydrated manager rejects duplicate competition cycle");
            ctx.Assert(res.TotalUsersMigrated == 0, "SC-19b: Rehydrated duplicate execution transfers 0 users");
        }

        // SC-20: OnMonthPassed lifecycle sequence
        private static void Test_OnMonthPassedLifecycleSequence(TestContext ctx)
        {
            var mgr = BuildManager();
            CreateStorefront(mgr, "sf_a", "grp_a", "StoreA", tierLevel: 1, reputation: 30f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);
            CreateStorefront(mgr, "sf_b", "grp_b", "StoreB", tierLevel: 3, reputation: 80f, isActive: true,
                region: RegionalMarket.Global, registeredUsers: 10_000, activeUsers: 5_000, loyalty: 0.5f);

            // Month progression via ModSystem lifecycle
            mgr.OnMonthPassed(6, 2017);

            ctx.Assert(mgr.IsCompetitionCycleProcessed("competition_y2017_m6"),
                "SC-20a: Competition cycle recorded via OnMonthPassed");
            ctx.Assert(mgr.IsSettlementCycleProcessed("settlement_y2017_m6"),
                "SC-20b: Settlement cycle recorded via OnMonthPassed");
            ctx.Assert(mgr.GetMigrationLosses("sf_a") > 0,
                "SC-20c: Migration losses recorded via OnMonthPassed lifecycle");
            ctx.Assert(mgr.GetMigrationGains("sf_b") > 0,
                "SC-20d: Migration gains recorded via OnMonthPassed lifecycle");
        }
    }
}
