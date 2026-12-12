using System;
using System.IO;
using System.Linq;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Events;
using MGT2_OverhaulMod.Systems.Storefront;
using MGT2_OverhaulMod.Systems.Storefront.Models;
using static MGT2_OverhaulMod.Tests.TestRunner;

namespace MGT2_OverhaulMod.Tests
{
    /// <summary>
    /// Phase 3 — Step 10: Storefront Management & Gameplay Integration Tests
    ///
    /// Coverage:
    ///  SGI-01  Pre-digital era lock: IsDigitalStorefrontUnlocked is false before Feb 2003
    ///  SGI-02  Digital era unlock: IsDigitalStorefrontUnlocked is true in Feb 2003 and later
    ///  SGI-03  CanFoundPlayerStorefront reports locked status before Feb 2003
    ///  SGI-04  FoundPlayerStorefront fails before digital era unlock
    ///  SGI-05  CreatePlayerSubsidiary fails before digital era unlock
    ///  SGI-06  FoundPlayerStorefront succeeds in digital era and creates primary storefront
    ///  SGI-07  FoundPlayerStorefront fails if player already owns a primary storefront
    ///  SGI-08  CanCreateSubsidiary fails if player has not founded a primary storefront
    ///  SGI-09  CreatePlayerSubsidiary succeeds after primary storefront is founded
    ///  SGI-10  EnforceProgression flag rejects low-level manager operations before unlock date
    ///  SGI-11  UpgradePlayerStorefrontTier succeeds for valid tier upgrade
    ///  SGI-12  UpgradePlayerStorefrontTier rejects invalid tier level (e.g. 0 or 6)
    ///  SGI-13  UpgradePlayerStorefrontTier rejects tier downgrade or equal tier
    ///  SGI-14  UpgradePlayerStorefrontTier rejects upgrading NPC-owned storefront (ownership check)
    ///  SGI-15  SetPlayerStorefrontActive toggles player storefront status
    ///  SGI-16  SetPlayerStorefrontActive rejects modifying NPC-owned storefront (ownership check)
    ///  SGI-17  SignPlayerContract signs contract for player game on player storefront
    ///  SGI-18  TerminatePlayerContract terminates contract on player storefront
    ///  SGI-19  TerminatePlayerContract rejects terminating contract on NPC storefront
    ///  SGI-20  End-to-End monthly integration: Release -> Sales -> Growth -> Competition -> Settlement
    ///  SGI-21  Save/Load round-trip preserves complete gameplay and progression state
    /// </summary>
    public static class StorefrontGameplayIntegrationTests
    {
        private sealed class MockFinance : IFinancialService
        {
            public int PlayerId { get; set; } = 1;
            public long TotalPaid { get; private set; }
            public long TotalEarned { get; private set; }
            public void Pay(long amount, int category) => TotalPaid += amount;
            public void Earn(long amount, int category) => TotalEarned += amount;
            public int GetPlayerDeveloperId() => PlayerId;
        }

        private static StorefrontManager BuildManager(int year = 2003, int month = 2, bool unlockedOverride = true)
        {
            var mgr = new StorefrontManager();
            mgr.FinancialService = new MockFinance { PlayerId = 1 };
            mgr.ProgressionService = new VanillaProgressionService(
                unlockedOverride: () => unlockedOverride,
                dateUnlockedOverride: (y, m) => y > 2003 || (y == 2003 && m >= 2),
                yearResolver: () => year,
                monthResolver: () => month);
            mgr.Initialize(new EventBus());
            return mgr;
        }

        public static void Run(TestContext ctx, string tempDir)
        {
            Console.WriteLine("--- Running Storefront Gameplay Integration Tests ---");

            Test_PreDigitalEraLock(ctx);
            Test_DigitalEraUnlock(ctx);
            Test_CanFoundReportsLocked(ctx);
            Test_FoundStorefrontFailsBeforeUnlock(ctx);
            Test_CreateSubsidiaryFailsBeforeUnlock(ctx);
            Test_FoundStorefrontSucceedsInDigitalEra(ctx);
            Test_FoundStorefrontFailsIfAlreadyOwned(ctx);
            Test_CanCreateSubsidiaryFailsWithoutPrimary(ctx);
            Test_CreateSubsidiarySucceedsWithPrimary(ctx);
            Test_EnforceProgressionFlag(ctx);
            Test_UpgradeTierSucceeds(ctx);
            Test_UpgradeTierRejectsInvalidLevel(ctx);
            Test_UpgradeTierRejectsDowngrade(ctx);
            Test_UpgradeTierRejectsNpcStorefront(ctx);
            Test_SetActiveTogglesPlayerStorefront(ctx);
            Test_SetActiveRejectsNpcStorefront(ctx);
            Test_SignPlayerContract(ctx);
            Test_TerminatePlayerContract(ctx);
            Test_TerminateRejectsNpcStorefront(ctx);
            Test_EndToEndMonthlyFlow(ctx);
            Test_SaveLoadPreservesIntegratedState(ctx);
        }

        // SGI-01: Pre-digital era lock
        private static void Test_PreDigitalEraLock(TestContext ctx)
        {
            var prog = new VanillaProgressionService();
            ctx.Assert(!prog.IsDigitalStorefrontUnlocked(1980, 1), "SGI-01a: Locked in 1980");
            ctx.Assert(!prog.IsDigitalStorefrontUnlocked(1995, 6), "SGI-01b: Locked in 1995");
            ctx.Assert(!prog.IsDigitalStorefrontUnlocked(2002, 12), "SGI-01c: Locked in Dec 2002");
            ctx.Assert(!prog.IsDigitalStorefrontUnlocked(2003, 1), "SGI-01d: Locked in Jan 2003");
        }

        // SGI-02: Digital era unlock
        private static void Test_DigitalEraUnlock(TestContext ctx)
        {
            var prog = new VanillaProgressionService();
            ctx.Assert(prog.IsDigitalStorefrontUnlocked(2003, 2), "SGI-02a: Unlocked in Feb 2003 (Unlock #59 milestone)");
            ctx.Assert(prog.IsDigitalStorefrontUnlocked(2003, 3), "SGI-02b: Unlocked in March 2003");
            ctx.Assert(prog.IsDigitalStorefrontUnlocked(2010, 1), "SGI-02c: Unlocked in 2010");
        }

        // SGI-03: CanFoundPlayerStorefront reports locked status before Feb 2003
        private static void Test_CanFoundReportsLocked(TestContext ctx)
        {
            var mgr = BuildManager(year: 1998, month: 5, unlockedOverride: false);
            bool canFound = mgr.CanFoundPlayerStorefront(out string reason);

            ctx.Assert(!canFound, "SGI-03a: CanFoundPlayerStorefront returns false in 1998");
            ctx.Assert(reason != null && reason.Contains("locked"), "SGI-03b: Diagnostic reason explains digital storefronts are locked");
        }

        // SGI-04: FoundPlayerStorefront fails before digital era unlock
        private static void Test_FoundStorefrontFailsBeforeUnlock(TestContext ctx)
        {
            var mgr = BuildManager(year: 1995, month: 1, unlockedOverride: false);
            var res = mgr.FoundPlayerStorefront("EarlyStore");

            ctx.Assert(!res.Success, "SGI-04a: FoundPlayerStorefront fails before digital era unlock");
            ctx.Assert(res.ErrorMessage.Contains("locked"), "SGI-04b: Error message notes digital storefronts are locked");
            ctx.Assert(mgr.GetPlayerGroup() == null, "SGI-04c: No player group created");
        }

        // SGI-05: CreatePlayerSubsidiary fails before digital era unlock
        private static void Test_CreateSubsidiaryFailsBeforeUnlock(TestContext ctx)
        {
            var mgr = BuildManager(year: 2000, month: 1, unlockedOverride: false);
            var res = mgr.CreatePlayerSubsidiary("SubStore");

            ctx.Assert(!res.Success, "SGI-05: CreatePlayerSubsidiary fails before digital era unlock");
        }

        // SGI-06: FoundPlayerStorefront succeeds in digital era and creates primary storefront
        private static void Test_FoundStorefrontSucceedsInDigitalEra(TestContext ctx)
        {
            var mgr = BuildManager(year: 2003, month: 2, unlockedOverride: true);
            var res = mgr.FoundPlayerStorefront("MyOnlineStore", commissionRate: 0.25f);

            ctx.Assert(res.Success, "SGI-06a: FoundPlayerStorefront succeeds in Feb 2003");
            ctx.Assert(mgr.GetPlayerGroup() != null, "SGI-06b: Player group exists");
            var primary = mgr.GetPlayerPrimaryStorefront();
            ctx.Assert(primary != null, "SGI-06c: Primary storefront created");
            ctx.Assert(primary.DisplayName == "MyOnlineStore", "SGI-06d: Storefront display name matches");
            ctx.Assert(primary.CommissionRate == 0.25f, "SGI-06e: Storefront commission rate matches");
            ctx.Assert(primary.Type == StorefrontType.PlayerPrimary, "SGI-06f: Storefront is PlayerPrimary");
            ctx.Assert(mgr.IsPlayerOwnedStorefront(primary.Id), "SGI-06g: IsPlayerOwnedStorefront is true");
        }

        // SGI-07: FoundPlayerStorefront fails if player already owns a primary storefront
        private static void Test_FoundStorefrontFailsIfAlreadyOwned(TestContext ctx)
        {
            var mgr = BuildManager(year: 2005, month: 1, unlockedOverride: true);
            mgr.FoundPlayerStorefront("StoreOne");
            var res2 = mgr.FoundPlayerStorefront("StoreTwo");

            ctx.Assert(!res2.Success, "SGI-07a: Rejects founding second primary storefront group");
            ctx.Assert(res2.ErrorMessage.Contains("already owns"), "SGI-07b: Error indicates player already owns a group");
        }

        // SGI-08: CanCreateSubsidiary fails if player has not founded a primary storefront
        private static void Test_CanCreateSubsidiaryFailsWithoutPrimary(TestContext ctx)
        {
            var mgr = BuildManager(year: 2005, month: 1, unlockedOverride: true);
            bool canCreate = mgr.CanCreateSubsidiary(out string reason);

            ctx.Assert(!canCreate, "SGI-08a: Cannot create subsidiary without primary storefront");
            ctx.Assert(reason != null && reason.Contains("primary storefront group"), "SGI-08b: Reason explains missing primary group");
        }

        // SGI-09: CreatePlayerSubsidiary succeeds after primary storefront is founded
        private static void Test_CreateSubsidiarySucceedsWithPrimary(TestContext ctx)
        {
            var mgr = BuildManager(year: 2005, month: 1, unlockedOverride: true);
            mgr.FoundPlayerStorefront("MainStore");

            var subRes = mgr.CreatePlayerSubsidiary("IndieBranch", commissionRate: 0.15f, tierLevel: 2);
            ctx.Assert(subRes.Success, "SGI-09a: CreatePlayerSubsidiary succeeds");
            ctx.Assert(subRes.Value.DisplayName == "IndieBranch", "SGI-09b: Subsidiary display name matches");
            ctx.Assert(subRes.Value.TierLevel == 2, "SGI-09c: Subsidiary tier level matches");
            ctx.Assert(subRes.Value.Type == StorefrontType.PlayerSubsidiary, "SGI-09d: Subsidiary is PlayerSubsidiary");
            ctx.Assert(mgr.IsPlayerOwnedStorefront(subRes.Value.Id), "SGI-09e: IsPlayerOwnedStorefront is true for subsidiary");
            ctx.Assert(mgr.GetSubsidiaries(mgr.PlayerGroupId).Count == 1, "SGI-09f: Exactly 1 subsidiary registered");
        }

        // SGI-10: EnforceProgression flag rejects low-level manager operations before unlock date
        private static void Test_EnforceProgressionFlag(TestContext ctx)
        {
            var mgr = BuildManager(year: 1990, month: 1, unlockedOverride: false);
            mgr.EnforceProgression = true;

            var res = mgr.CreatePlayerGroup("g_early", 1, "sf_early", "Early", 1990, 1);
            ctx.Assert(!res.Success, "SGI-10a: Low-level CreatePlayerGroup rejected when EnforceProgression is true");
            ctx.Assert(res.ErrorMessage.Contains("locked until the digital era"), "SGI-10b: Error message specifies unlock milestone");

            // But allowed when EnforceProgression is false
            mgr.EnforceProgression = false;
            var res2 = mgr.CreatePlayerGroup("g_early2", 1, "sf_early2", "Early2", 1990, 1);
            ctx.Assert(res2.Success, "SGI-10c: Low-level CreatePlayerGroup permitted when EnforceProgression is false (backward compatibility)");
        }

        // SGI-11: UpgradePlayerStorefrontTier succeeds for valid tier upgrade
        private static void Test_UpgradeTierSucceeds(TestContext ctx)
        {
            var mgr = BuildManager(year: 2005, month: 1, unlockedOverride: true);
            var found = mgr.FoundPlayerStorefront("UpgradeStore");
            string sfId = found.Value.PrimaryStorefrontId;

            var upRes = mgr.UpgradePlayerStorefrontTier(sfId, 3);
            ctx.Assert(upRes.Success, "SGI-11a: UpgradePlayerStorefrontTier succeeds");
            ctx.Assert(upRes.Value.TierLevel == 3, "SGI-11b: Tier level is 3");
            ctx.Assert(mgr.GetStorefront(sfId).TierLevel == 3, "SGI-11c: Manager state reflects Tier 3");
        }

        // SGI-12: UpgradePlayerStorefrontTier rejects invalid tier level (e.g. 0 or 6)
        private static void Test_UpgradeTierRejectsInvalidLevel(TestContext ctx)
        {
            var mgr = BuildManager(year: 2005, month: 1, unlockedOverride: true);
            var found = mgr.FoundPlayerStorefront("TestStore");
            string sfId = found.Value.PrimaryStorefrontId;

            var res0 = mgr.UpgradePlayerStorefrontTier(sfId, 0);
            var res6 = mgr.UpgradePlayerStorefrontTier(sfId, 6);

            ctx.Assert(!res0.Success, "SGI-12a: Reject Tier 0");
            ctx.Assert(!res6.Success, "SGI-12b: Reject Tier 6");
        }

        // SGI-13: UpgradePlayerStorefrontTier rejects tier downgrade or equal tier
        private static void Test_UpgradeTierRejectsDowngrade(TestContext ctx)
        {
            var mgr = BuildManager(year: 2005, month: 1, unlockedOverride: true);
            var found = mgr.FoundPlayerStorefront("TestStore");
            string sfId = found.Value.PrimaryStorefrontId;

            mgr.UpgradePlayerStorefrontTier(sfId, 3);

            var resSame = mgr.UpgradePlayerStorefrontTier(sfId, 3);
            var resDown = mgr.UpgradePlayerStorefrontTier(sfId, 2);

            ctx.Assert(!resSame.Success, "SGI-13a: Reject upgrading to same tier");
            ctx.Assert(!resDown.Success, "SGI-13b: Reject downgrading tier");
        }

        // SGI-14: UpgradePlayerStorefrontTier rejects upgrading NPC-owned storefront
        private static void Test_UpgradeTierRejectsNpcStorefront(TestContext ctx)
        {
            var mgr = BuildManager(year: 2005, month: 1, unlockedOverride: true);
            mgr.FoundPlayerStorefront("MyStore");
            mgr.RegisterNpcStorefront("g_npc", 99, "sf_npc", "NpcStore", 2003, 2);

            var res = mgr.UpgradePlayerStorefrontTier("sf_npc", 4);
            ctx.Assert(!res.Success, "SGI-14a: Reject upgrading NPC storefront");
            ctx.Assert(res.ErrorMessage.Contains("not owned by the player"), "SGI-14b: Ownership failure message returned");
        }

        // SGI-15: SetPlayerStorefrontActive toggles player storefront status
        private static void Test_SetActiveTogglesPlayerStorefront(TestContext ctx)
        {
            var mgr = BuildManager(year: 2005, month: 1, unlockedOverride: true);
            var found = mgr.FoundPlayerStorefront("ActiveToggleStore");
            string sfId = found.Value.PrimaryStorefrontId;

            var closeRes = mgr.SetPlayerStorefrontActive(sfId, false);
            ctx.Assert(closeRes.Success, "SGI-15a: Close storefront succeeds");
            ctx.Assert(!mgr.GetStorefront(sfId).IsActive, "SGI-15b: IsActive is false");

            var openRes = mgr.SetPlayerStorefrontActive(sfId, true);
            ctx.Assert(openRes.Success, "SGI-15c: Reopen storefront succeeds");
            ctx.Assert(mgr.GetStorefront(sfId).IsActive, "SGI-15d: IsActive is true");
        }

        // SGI-16: SetPlayerStorefrontActive rejects modifying NPC-owned storefront
        private static void Test_SetActiveRejectsNpcStorefront(TestContext ctx)
        {
            var mgr = BuildManager(year: 2005, month: 1, unlockedOverride: true);
            mgr.FoundPlayerStorefront("MyStore");
            mgr.RegisterNpcStorefront("g_npc", 99, "sf_npc", "NpcStore", 2003, 2);

            var res = mgr.SetPlayerStorefrontActive("sf_npc", false);
            ctx.Assert(!res.Success, "SGI-16a: Reject changing active status of NPC storefront");
            ctx.Assert(res.ErrorMessage.Contains("not owned by the player"), "SGI-16b: Ownership error returned");
        }

        // SGI-17: SignPlayerContract signs contract for player game on player storefront
        private static void Test_SignPlayerContract(TestContext ctx)
        {
            var mgr = BuildManager(year: 2005, month: 1, unlockedOverride: true);
            var found = mgr.FoundPlayerStorefront("SigningStore");
            string sfId = found.Value.PrimaryStorefrontId;

            var signRes = mgr.SignPlayerContract(gameId: 42, storefrontId: sfId, isExclusive: true, commissionDiscount: 0.05f);
            ctx.Assert(signRes.Success, "SGI-17a: SignPlayerContract succeeds");
            ctx.Assert(signRes.Value.GameId == 42, "SGI-17b: Contract game ID matches");
            ctx.Assert(signRes.Value.IsExclusiveContract, "SGI-17c: Contract is exclusive");
            ctx.Assert(mgr.GetContractsForStorefront(sfId).Count == 1, "SGI-17d: 1 contract registered on storefront");
        }

        // SGI-18: TerminatePlayerContract terminates contract on player storefront
        private static void Test_TerminatePlayerContract(TestContext ctx)
        {
            var mgr = BuildManager(year: 2005, month: 1, unlockedOverride: true);
            var found = mgr.FoundPlayerStorefront("TermStore");
            string sfId = found.Value.PrimaryStorefrontId;

            var signRes = mgr.SignPlayerContract(gameId: 100, storefrontId: sfId);
            string cid = signRes.Value.Id;

            var termRes = mgr.TerminatePlayerContract(cid);
            ctx.Assert(termRes.Success, "SGI-18a: TerminatePlayerContract succeeds");
            ctx.Assert(mgr.GetContract(cid) == null, "SGI-18b: Contract removed from domain");
            ctx.Assert(mgr.GetContractsForStorefront(sfId).Count == 0, "SGI-18c: Storefront has 0 active contracts");
        }

        // SGI-19: TerminatePlayerContract rejects terminating contract on NPC storefront
        private static void Test_TerminateRejectsNpcStorefront(TestContext ctx)
        {
            var mgr = BuildManager(year: 2005, month: 1, unlockedOverride: true);
            mgr.FoundPlayerStorefront("MyStore");
            mgr.RegisterNpcStorefront("g_npc", 99, "sf_npc", "NpcStore", 2003, 2);

            var npcContract = new DistributionContract
            {
                Id = "c_npc_only",
                GameId = 999,
                StorefrontId = "sf_npc",
                DeveloperId = 99,
                SignedYear = 2004
            };
            mgr.RegisterContract(npcContract);

            var res = mgr.TerminatePlayerContract("c_npc_only");
            ctx.Assert(!res.Success, "SGI-19: Player cannot terminate contract on NPC storefront");
        }

        // SGI-20: End-to-End monthly integration: Release -> Sales -> Growth -> Competition -> Settlement
        private static void Test_EndToEndMonthlyFlow(TestContext ctx)
        {
            var eventBus = new EventBus();
            var mgr = new StorefrontManager();
            var finance = new MockFinance { PlayerId = 1 };
            mgr.FinancialService = finance;
            mgr.ProgressionService = new VanillaProgressionService(
                unlockedOverride: () => true,
                yearResolver: () => 2015,
                monthResolver: () => 5);
            mgr.Initialize(eventBus);

            // 1. Found player storefront and an NPC competitor
            var playerFound = mgr.FoundPlayerStorefront("ValveStream", commissionRate: 0.30f, foundedYear: 2015, foundedMonth: 1);
            string playerSfId = playerFound.Value.PrimaryStorefrontId;
            var playerSf = mgr.GetStorefront(playerSfId);
            playerSf.Reputation = 85f;
            playerSf.TierLevel = 3;

            mgr.RegisterNpcStorefront("g_npc", 99, "sf_gog", "GoodOldGames", 2015, 1, commissionRate: 0.20f);
            var npcSf = mgr.GetStorefront("sf_gog");
            npcSf.Reputation = 50f;
            npcSf.TierLevel = 1;

            // Seed userbases
            playerSf.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers = 50_000;
            playerSf.RegionalUsers[(int)RegionalMarket.Global].ActiveUsers = 30_000;
            playerSf.RegionalUsers[(int)RegionalMarket.Global].Loyalty = 0.8f;

            npcSf.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers = 30_000;
            npcSf.RegionalUsers[(int)RegionalMarket.Global].ActiveUsers = 15_000;
            npcSf.RegionalUsers[(int)RegionalMarket.Global].Loyalty = 0.5f;

            // 2. Sign distribution contracts
            // Player game (id 101, dev 1) on both stores
            mgr.RegisterContract(new DistributionContract { Id = "c_p_on_p", GameId = 101, StorefrontId = playerSfId, DeveloperId = 1, SignedYear = 2015 });
            mgr.RegisterContract(new DistributionContract { Id = "c_p_on_npc", GameId = 101, StorefrontId = "sf_gog", DeveloperId = 1, AgreedCommissionRate = 0.20f, SignedYear = 2015 });
            // Third-party NPC game (id 202, dev 99) on player store
            mgr.RegisterContract(new DistributionContract { Id = "c_3rd_on_p", GameId = 202, StorefrontId = playerSfId, DeveloperId = 99, AgreedCommissionRate = 0.30f, SignedYear = 2015 });

            // 3. Game Release Events
            eventBus.Publish(new GameReleasedEvent(101, "Half-Life 3", 1, 1, 2015, 5, isPlayerGame: true));
            eventBus.Publish(new GameReleasedEvent(202, "CyberWitch", 99, 99, 2015, 5, isPlayerGame: false));

            ctx.Assert(mgr.IsGameReleased(101), "SGI-20a: Game 101 registered as released");
            ctx.Assert(mgr.IsGameReleased(202), "SGI-20b: Game 202 registered as released");

            // 4. Digital Sales Events
            // Player game digital sales: 10,000 units @ $50
            eventBus.Publish(new DigitalSalesRecordedEvent(101, 10_000L, 500_000m, 50, weekNumber: 1, year: 2015, month: 5));
            // Third-party game digital sales on player store: 2,000 units @ $40
            eventBus.Publish(new DigitalSalesRecordedEvent(202, 2_000L, 80_000m, 40, weekNumber: 1, year: 2015, month: 5));

            decimal stagedNpcFee = mgr.GetTotalPendingNpcFees();
            decimal stagedPlayerIncome = mgr.GetTotalPendingPlayerIncome();
            ctx.Assert(stagedNpcFee > 0, "SGI-20c: Pending NPC commission fee staged");
            ctx.Assert(stagedPlayerIncome > 0, "SGI-20d: Pending Player commission income staged");

            long playerRegBefore = playerSf.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers;
            long npcRegBefore = npcSf.RegionalUsers[(int)RegionalMarket.Global].RegisteredUsers;

            // 5. Monthly Lifecycle Rollover
            mgr.OnMonthPassed(5, 2015);

            // Verify Growth, Competition, and Settlement all occurred
            ctx.Assert(mgr.IsCompetitionCycleProcessed("competition_y2015_m5"), "SGI-20e: Competition cycle processed");
            ctx.Assert(mgr.IsSettlementCycleProcessed("settlement_y2015_m5"), "SGI-20f: Settlement cycle processed");
            ctx.Assert(mgr.GetTotalPendingNpcFees() == 0, "SGI-20g: Staged NPC fees cleared after settlement");
            ctx.Assert(mgr.GetTotalPendingPlayerIncome() == 0, "SGI-20h: Staged Player income cleared after settlement");
            ctx.Assert(finance.TotalPaid > 0, "SGI-20i: FinancialService Pay executed");
            ctx.Assert(finance.TotalEarned > 0, "SGI-20j: FinancialService Earn executed");

            // Player store had higher reputation and tier, so it gained users from competition
            ctx.Assert(mgr.GetMigrationGains(playerSfId) > 0, "SGI-20k: Player storefront gained users via competition");
            ctx.Assert(mgr.GetMigrationLosses("sf_gog") > 0, "SGI-20l: NPC storefront lost users via competition");
        }

        // SGI-21: Save/Load round-trip preserves complete gameplay and progression state
        private static void Test_SaveLoadPreservesIntegratedState(TestContext ctx)
        {
            var mgr = BuildManager(year: 2015, month: 6, unlockedOverride: true);
            mgr.FoundPlayerStorefront("PersistStore", commissionRate: 0.20f);
            string pId = mgr.PlayerGroupId;
            var sub = mgr.CreatePlayerSubsidiary("PersistSub", tierLevel: 2);
            mgr.RegisterNpcStorefront("g_npc", 55, "sf_npc", "NpcShop", 2015, 1);

            // Execute a month tick
            mgr.OnMonthPassed(6, 2015);

            // Serialize & deserialize
            string json = mgr.RawData.Serialize();
            var loaded = StorefrontSaveData.CreateDefault();
            loaded.Deserialize(json);

            var mgr2 = BuildManager(year: 2015, month: 6, unlockedOverride: true);
            mgr2.RawData.Deserialize(json);

            ctx.Assert(mgr2.PlayerGroupId == pId, "SGI-21a: PlayerGroupId restored");
            ctx.Assert(mgr2.IsPlayerOwnedStorefront(mgr2.GetPlayerPrimaryStorefront().Id), "SGI-21b: Primary storefront owned");
            ctx.Assert(mgr2.IsPlayerOwnedStorefront(sub.Value.Id), "SGI-21c: Subsidiary storefront owned");
            ctx.Assert(!mgr2.IsPlayerOwnedStorefront("sf_npc"), "SGI-21d: NPC storefront not owned");
            ctx.Assert(mgr2.IsCompetitionCycleProcessed("competition_y2015_m6"), "SGI-21e: Competition cycle preserved");
            ctx.Assert(mgr2.IsSettlementCycleProcessed("settlement_y2015_m6"), "SGI-21f: Settlement cycle preserved");
            ctx.Assert(loaded.Validate().Count == 0, "SGI-21g: Save data validates with zero errors");
        }
    }
}

