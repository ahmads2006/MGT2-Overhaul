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
    /// Automated unit tests for Phase 3 Step 4: StorefrontManager core logic,
    /// storefront operations, atomic rollback safety, and lifecycle/persistence integration.
    /// </summary>
    public static class StorefrontManagerTests
    {
        private static TestRunner.TestContext _ctx;

        public static void Run(TestRunner.TestContext ctx, string testDir)
        {
            _ctx = ctx;
            Console.WriteLine("--- Running StorefrontManager Core Logic Tests ---");

            RunInitializationTests();
            RunPlayerGroupOperationsTests();
            RunSubsidiaryOperationsTests();
            RunNpcStorefrontOperationsTests();
            RunInfrastructureOperationsTests();
            RunDistributionContractOperationsTests();
            RunActivationDeactivationTests();
            RunAtomicRollbackTests();
            RunLifecycleAndPersistenceIntegrationTests(testDir);
        }

        // ================================================================== //
        // 1. Initialization Tests
        // ================================================================== //

        private static void RunInitializationTests()
        {
            var mgr = new StorefrontManager();

            _ctx.Assert(!mgr.IsInitialized, "StorefrontManager: Starts uninitialized");
            _ctx.Assert(mgr.Id == "Storefront.Manager", "StorefrontManager: Id == 'Storefront.Manager'");
            _ctx.Assert(mgr.Name == "Digital Storefronts Manager", "StorefrontManager: Name is correct");
            _ctx.Assert(mgr.Priority == 0, "StorefrontManager: Priority == 0");
            _ctx.Assert(mgr.SaveKey == "Storefront", "StorefrontManager: SaveKey == 'Storefront'");
            _ctx.Assert(mgr.PlayerGroupId == null, "StorefrontManager: Initial PlayerGroupId is null");

            mgr.Initialize();
            _ctx.Assert(mgr.IsInitialized, "StorefrontManager: IsInitialized == true after Initialize()");

            // Idempotent repeated initialization
            mgr.Initialize();
            _ctx.Assert(mgr.IsInitialized, "StorefrontManager: Idempotent repeated Initialize()");

            mgr.OnShutdown();
            _ctx.Assert(!mgr.IsInitialized, "StorefrontManager: IsInitialized == false after OnShutdown()");
        }

        // ================================================================== //
        // 2. Player Group & Primary Storefront Tests
        // ================================================================== //

        private static void RunPlayerGroupOperationsTests()
        {
            var mgr = new StorefrontManager();
            mgr.Initialize();

            // Successful creation
            var res = mgr.CreatePlayerGroup(
                groupId: "group_player_test",
                ownerDeveloperId: 1,
                primaryStorefrontId: "store_primary_test",
                primaryDisplayName: "Test Vault",
                foundedYear: 1990,
                foundedMonth: 5,
                commissionRate: 0.25f);

            _ctx.Assert(res.Success, "CreatePlayerGroup: Succeeded with valid params");
            _ctx.Assert(res.Value != null, "CreatePlayerGroup: Returned group instance");
            _ctx.Assert(mgr.PlayerGroupId == "group_player_test", "CreatePlayerGroup: PlayerGroupId set");
            _ctx.Assert(mgr.HasGroup("group_player_test"), "CreatePlayerGroup: Group exists in manager");
            _ctx.Assert(mgr.HasStorefront("store_primary_test"), "CreatePlayerGroup: Primary storefront exists");

            var sf = mgr.GetStorefront("store_primary_test");
            _ctx.Assert(sf != null && sf.DisplayName == "Test Vault", "CreatePlayerGroup: Storefront retrieved correctly");
            _ctx.Assert(sf.Type == StorefrontType.PlayerPrimary, "CreatePlayerGroup: Type is PlayerPrimary");
            _ctx.Assert(sf.TierLevel == 1, "CreatePlayerGroup: Initial tier is 1");
            _ctx.Assert(sf.CommissionRate == 0.25f, "CreatePlayerGroup: CommissionRate matches");
            _ctx.Assert(sf.FoundedYear == 1990 && sf.FoundedMonth == 5, "CreatePlayerGroup: Founded date matches");

            var group = mgr.GetPlayerGroup();
            _ctx.Assert(group != null && group.Id == "group_player_test", "GetPlayerGroup: Matches created group");
            _ctx.Assert(mgr.GetPlayerPrimaryStorefront()?.Id == "store_primary_test", "GetPlayerPrimaryStorefront: Matches created storefront");

            var infra = mgr.GetInfrastructure(group.InfrastructureId);
            _ctx.Assert(infra != null && infra.GroupId == "group_player_test", "CreatePlayerGroup: Shared infrastructure created");

            // Reject creating a second player group
            var duplicatePlayerGroup = mgr.CreatePlayerGroup(
                groupId: "group_player_second",
                ownerDeveloperId: 1,
                primaryStorefrontId: "store_primary_second",
                primaryDisplayName: "Second Vault",
                foundedYear: 1991,
                foundedMonth: 1);

            _ctx.Assert(!duplicatePlayerGroup.Success, "CreatePlayerGroup: Rejected duplicate player group creation");
            _ctx.Assert(!mgr.HasGroup("group_player_second"), "CreatePlayerGroup: Duplicate group was not persisted");

            // Reject empty display name
            var mgr2 = new StorefrontManager();
            var emptyNameRes = mgr2.CreatePlayerGroup("g1", 1, "s1", "", 1990, 1);
            _ctx.Assert(!emptyNameRes.Success, "CreatePlayerGroup: Reject empty DisplayName");

            // Reject invalid commission rate
            var badCommRes = mgr2.CreatePlayerGroup("g1", 1, "s1", "Vault", 1990, 1, commissionRate: 0.85f);
            _ctx.Assert(!badCommRes.Success, "CreatePlayerGroup: Reject commission rate > 0.70");

            // Reject invalid founded date
            var badDateRes = mgr2.CreatePlayerGroup("g1", 1, "s1", "Vault", 1970, 1);
            _ctx.Assert(!badDateRes.Success, "CreatePlayerGroup: Reject founded year < 1976");

            var badMonthRes = mgr2.CreatePlayerGroup("g1", 1, "s1", "Vault", 1990, 13);
            _ctx.Assert(!badMonthRes.Success, "CreatePlayerGroup: Reject founded month 13");
        }

        // ================================================================== //
        // 3. Subsidiary Storefront Tests
        // ================================================================== //

        private static void RunSubsidiaryOperationsTests()
        {
            var mgr = new StorefrontManager();
            mgr.Initialize();
            mgr.CreatePlayerGroup("group_player", 1, "store_primary", "Main Store", 1990, 1);

            // Successfully create subsidiary
            var subRes = mgr.CreateSubsidiaryStorefront(
                groupId: "group_player",
                storefrontId: "store_retro",
                displayName: "Retro Classics",
                foundedYear: 1992,
                foundedMonth: 6,
                commissionRate: 0.15f,
                tierLevel: 2);

            _ctx.Assert(subRes.Success, "CreateSubsidiaryStorefront: Succeeded with valid params");
            _ctx.Assert(subRes.Value != null && subRes.Value.Id == "store_retro", "CreateSubsidiaryStorefront: Returned entity");
            _ctx.Assert(subRes.Value.Type == StorefrontType.PlayerSubsidiary, "CreateSubsidiaryStorefront: Type is PlayerSubsidiary");
            _ctx.Assert(subRes.Value.TierLevel == 2, "CreateSubsidiaryStorefront: TierLevel matches");

            var group = mgr.GetPlayerGroup();
            _ctx.Assert(group.SubsidiaryStorefrontIds.Contains("store_retro"), "CreateSubsidiaryStorefront: Appended to group.SubsidiaryStorefrontIds");

            var subsidiaries = mgr.GetSubsidiaries("group_player");
            _ctx.Assert(subsidiaries.Count == 1 && subsidiaries[0].Id == "store_retro", "GetSubsidiaries: Returns subsidiary");

            // Reject subsidiary to non-existent group
            var ghostGroupRes = mgr.CreateSubsidiaryStorefront("ghost_group", "sub_ghost", "Ghost Store", 1990, 1);
            _ctx.Assert(!ghostGroupRes.Success, "CreateSubsidiaryStorefront: Reject non-existent group ID");

            // Reject duplicate storefront ID
            var dupIdRes = mgr.CreateSubsidiaryStorefront("group_player", "store_retro", "Duplicate Retro", 1993, 1);
            _ctx.Assert(!dupIdRes.Success, "CreateSubsidiaryStorefront: Reject duplicate storefront ID");

            // Reject subsidiary ID matching PrimaryStorefrontId
            var primaryDupRes = mgr.CreateSubsidiaryStorefront("group_player", "store_primary", "Primary Duplicate", 1993, 1);
            _ctx.Assert(!primaryDupRes.Success, "CreateSubsidiaryStorefront: Reject subsidiary ID matching primary ID");

            // Reject invalid commission rate
            var badCommRes = mgr.CreateSubsidiaryStorefront("group_player", "sub_bad_comm", "Bad Comm", 1993, 1, commissionRate: -0.05f);
            _ctx.Assert(!badCommRes.Success, "CreateSubsidiaryStorefront: Reject negative commission rate");
        }

        // ================================================================== //
        // 4. NPC Storefront Tests
        // ================================================================== //

        private static void RunNpcStorefrontOperationsTests()
        {
            var mgr = new StorefrontManager();
            mgr.Initialize();
            mgr.CreatePlayerGroup("group_player", 1, "store_player", "Player Store", 1990, 1);

            // Register NPC storefront
            var npcRes = mgr.RegisterNpcStorefront(
                groupId: "group_npc_2",
                developerId: 2,
                primaryStorefrontId: "store_npc_2",
                displayName: "MegaCorp Games",
                foundedYear: 1988,
                foundedMonth: 3,
                commissionRate: 0.30f);

            _ctx.Assert(npcRes.Success, "RegisterNpcStorefront: Succeeded with valid params");
            _ctx.Assert(mgr.HasGroup("group_npc_2"), "RegisterNpcStorefront: Group exists");
            _ctx.Assert(mgr.HasStorefront("store_npc_2"), "RegisterNpcStorefront: Storefront exists");

            var sf = mgr.GetStorefront("store_npc_2");
            _ctx.Assert(sf.Type == StorefrontType.NpcCompetitor, "RegisterNpcStorefront: Type is NpcCompetitor");
            _ctx.Assert(mgr.PlayerGroupId == "group_player", "RegisterNpcStorefront: Does NOT overwrite PlayerGroupId");

            // Reject duplicate NPC registration
            var dupNpc = mgr.RegisterNpcStorefront("group_npc_2", 2, "store_npc_2", "Dup", 1988, 3);
            _ctx.Assert(!dupNpc.Success, "RegisterNpcStorefront: Rejects duplicate group ID");
        }

        // ================================================================== //
        // 5. Infrastructure Tests
        // ================================================================== //

        private static void RunInfrastructureOperationsTests()
        {
            var mgr = new StorefrontManager();
            mgr.Initialize();
            mgr.CreatePlayerGroup("group_player", 1, "store_player", "Player Store", 1990, 1);

            var group = mgr.GetPlayerGroup();
            string infraId = group.InfrastructureId;

            // Add server instance
            var server = new ServerInstance
            {
                Id = "srv_1",
                Tier = ServerTier.BladeServer,
                AssignedRegion = RegionalMarket.Global,
                PurchaseYear = 1990,
                PurchaseMonth = 1,
                PurchaseCost = 25_000m,
                MonthlyPowerAndMaintenanceCost = 400m,
                MaxConcurrentBandwidthCapacity = 1_000f,
                Health = 1.0f
            };

            var srvRes = mgr.AddServerInstance(infraId, server);
            _ctx.Assert(srvRes.Success, "AddServerInstance: Succeeded with valid server");

            var infra = mgr.GetInfrastructure(infraId);
            _ctx.Assert(infra.OwnedServers.Count == 1, "AddServerInstance: Server count is 1");
            _ctx.Assert(infra.TotalAvailableBandwidthMbps == 1_000f, "AddServerInstance: Bandwidth is 1000 Mbps");

            // Reject duplicate server ID
            var dupServerRes = mgr.AddServerInstance(infraId, server);
            _ctx.Assert(!dupServerRes.Success, "AddServerInstance: Reject duplicate server ID");

            // Reject adding server to non-existent infra
            var ghostInfraRes = mgr.AddServerInstance("ghost_infra", server);
            _ctx.Assert(!ghostInfraRes.Success, "AddServerInstance: Reject non-existent infra ID");

            // Add hosting contract
            var contract = new HostingContract
            {
                Id = "hc_1",
                ProviderTier = HostingProviderTier.StandardTier,
                Region = RegionalMarket.Global,
                BandwidthCommitment = 500f,
                MonthlyTransferAllowanceGb = 5_000f,
                BaseMonthlyFee = 1_000m,
                OverageCostPerGigabyte = 0.05m,
                StartYear = 1990,
                StartMonth = 1,
                DurationMonths = 12
            };

            var hcRes = mgr.AddHostingContract(infraId, contract);
            _ctx.Assert(hcRes.Success, "AddHostingContract: Succeeded with valid hosting contract");
            _ctx.Assert(infra.ActiveHostingContracts.Count == 1, "AddHostingContract: Contract count is 1");
            _ctx.Assert(infra.TotalAvailableBandwidthMbps == 1_500f, "AddHostingContract: Total bandwidth now 1500 Mbps");

            // Reject duplicate hosting contract ID
            var dupHcRes = mgr.AddHostingContract(infraId, contract);
            _ctx.Assert(!dupHcRes.Success, "AddHostingContract: Reject duplicate contract ID");
        }

        // ================================================================== //
        // 6. Distribution Contract Tests
        // ================================================================== //

        private static void RunDistributionContractOperationsTests()
        {
            var mgr = new StorefrontManager();
            mgr.Initialize();
            mgr.CreatePlayerGroup("group_player", 1, "store_player", "Player Store", 1990, 1);

            var contract = new DistributionContract
            {
                Id = "contract_game_1_store_player",
                GameId = 101,
                StorefrontId = "store_player",
                DeveloperId = 1,
                AgreedCommissionRate = 0.30f,
                ListingStatus = ContractListingStatus.Active,
                IsExclusiveContract = false,
                SignedYear = 1991,
                SignedMonth = 2
            };

            var regRes = mgr.RegisterContract(contract);
            _ctx.Assert(regRes.Success, "RegisterContract: Succeeded with valid contract");
            _ctx.Assert(mgr.GetContract("contract_game_1_store_player") != null, "RegisterContract: Contract retrievable by ID");

            var sf = mgr.GetStorefront("store_player");
            _ctx.Assert(sf.ActiveDistributionContractIds.Contains("contract_game_1_store_player"),
                "RegisterContract: Contract ID added to storefront ActiveDistributionContractIds");

            var storeContracts = mgr.GetContractsForStorefront("store_player");
            _ctx.Assert(storeContracts.Count == 1 && storeContracts[0].GameId == 101,
                "GetContractsForStorefront: Retrievable by storefront ID");

            var gameContracts = mgr.GetContractsForGame(101);
            _ctx.Assert(gameContracts.Count == 1 && gameContracts[0].Id == "contract_game_1_store_player",
                "GetContractsForGame: Retrievable by game ID");

            // Reject duplicate contract ID
            var dupRes = mgr.RegisterContract(contract);
            _ctx.Assert(!dupRes.Success, "RegisterContract: Reject duplicate contract ID");

            // Reject contract for non-existent storefront
            var ghostSfContract = new DistributionContract
            {
                Id = "contract_ghost",
                GameId = 102,
                StorefrontId = "store_nonexistent",
                DeveloperId = 1,
                SignedYear = 1991,
                SignedMonth = 1
            };
            var ghostRes = mgr.RegisterContract(ghostSfContract);
            _ctx.Assert(!ghostRes.Success, "RegisterContract: Reject contract for non-existent storefront");
        }

        // ================================================================== //
        // 7. Activation & Deactivation Tests
        // ================================================================== //

        private static void RunActivationDeactivationTests()
        {
            var mgr = new StorefrontManager();
            mgr.Initialize();
            mgr.CreatePlayerGroup("group_player", 1, "store_player", "Player Store", 1990, 1);

            var sf = mgr.GetStorefront("store_player");
            _ctx.Assert(sf.IsActive, "Storefront starts IsActive == true");
            _ctx.Assert(mgr.GetAllActiveStorefronts().Count == 1, "GetAllActiveStorefronts includes store_player");

            // Deactivate
            var deactRes = mgr.SetStorefrontActive("store_player", false);
            _ctx.Assert(deactRes.Success, "SetStorefrontActive(false) succeeded");
            _ctx.Assert(!sf.IsActive, "Storefront IsActive == false after deactivation");
            _ctx.Assert(mgr.GetAllActiveStorefronts().Count == 0, "GetAllActiveStorefronts is empty after deactivation");
            _ctx.Assert(mgr.GetAllStorefronts().Count == 1, "GetAllStorefronts still returns the storefront");

            // Reactivate
            var reactRes = mgr.SetStorefrontActive("store_player", true);
            _ctx.Assert(reactRes.Success, "SetStorefrontActive(true) succeeded");
            _ctx.Assert(sf.IsActive, "Storefront IsActive == true after reactivation");
            _ctx.Assert(mgr.GetAllActiveStorefronts().Count == 1, "GetAllActiveStorefronts includes store_player again");

            // Reject non-existent storefront ID
            var ghostRes = mgr.SetStorefrontActive("ghost_store", false);
            _ctx.Assert(!ghostRes.Success, "SetStorefrontActive: Reject non-existent storefront ID");
        }

        // ================================================================== //
        // 8. Atomic Rollback Tests (Failure leaves state unchanged)
        // ================================================================== //

        private static void RunAtomicRollbackTests()
        {
            var mgr = new StorefrontManager();
            mgr.Initialize();
            mgr.CreatePlayerGroup("group_player", 1, "store_player", "Player Store", 1990, 1);

            var group = mgr.GetPlayerGroup();
            int subCountBefore = group.SubsidiaryStorefrontIds.Count;
            int totalSfBefore = mgr.GetAllStorefronts().Count;

            // Attempt to create subsidiary with invalid commission rate (> 0.70)
            var badSubRes = mgr.CreateSubsidiaryStorefront(
                groupId: "group_player",
                storefrontId: "sub_failed",
                displayName: "Failed Sub",
                foundedYear: 1991,
                foundedMonth: 1,
                commissionRate: 0.99f);

            _ctx.Assert(!badSubRes.Success, "AtomicRollback: Invalid subsidiary creation failed");
            _ctx.Assert(!mgr.HasStorefront("sub_failed"), "AtomicRollback: Storefront was NOT added to collection");
            _ctx.Assert(group.SubsidiaryStorefrontIds.Count == subCountBefore, "AtomicRollback: Subsidiary list count unchanged");
            _ctx.Assert(!group.SubsidiaryStorefrontIds.Contains("sub_failed"), "AtomicRollback: Subsidiary ID was NOT appended to group");
            _ctx.Assert(mgr.GetAllStorefronts().Count == totalSfBefore, "AtomicRollback: Total storefront count unchanged");

            // Attempt to add server with invalid health (> 1.0)
            string infraId = group.InfrastructureId;
            var infra = mgr.GetInfrastructure(infraId);
            int serverCountBefore = infra.OwnedServers.Count;

            var badServer = new ServerInstance
            {
                Id = "srv_bad",
                MaxConcurrentBandwidthCapacity = 100f,
                Health = 1.5f, // Invalid
                PurchaseYear = 1990,
                PurchaseMonth = 1
            };

            var badSrvRes = mgr.AddServerInstance(infraId, badServer);
            _ctx.Assert(!badSrvRes.Success, "AtomicRollback: Invalid server addition failed");
            _ctx.Assert(infra.OwnedServers.Count == serverCountBefore, "AtomicRollback: Server count unchanged");
            _ctx.Assert(!infra.OwnedServers.Any(s => s.Id == "srv_bad"), "AtomicRollback: Server was NOT added");
        }

        // ================================================================== //
        // 9. Lifecycle & Persistence Integration Tests
        // ================================================================== //

        private static void RunLifecycleAndPersistenceIntegrationTests(string testDir)
        {
            var modManager = new ModManager();
            var storefrontMgr = new StorefrontManager();

            // Register system with ModManager
            bool reg = modManager.RegisterSystem(storefrontMgr);
            _ctx.Assert(reg, "ModManager: StorefrontManager registered successfully");
            _ctx.Assert(modManager.Saves.RegisteredSystemCount == 1, "ModManager: Automatically registered with SaveManager");

            modManager.Initialize();
            _ctx.Assert(storefrontMgr.IsInitialized, "ModManager.Initialize: StorefrontManager initialized");

            // Start new game campaign
            modManager.OnNewGame();
            _ctx.Assert(storefrontMgr.PlayerGroupId == null, "OnNewGame: State is clean default");
            _ctx.Assert(storefrontMgr.GetAllStorefronts().Count == 0, "OnNewGame: Storefronts collection is empty");

            // Create player group & primary storefront
            storefrontMgr.CreatePlayerGroup("group_player", 1, "store_player", "Galaxy Play", 1992, 4);
            storefrontMgr.CreateSubsidiaryStorefront("group_player", "store_indie", "Indie Nook", 1993, 8);

            // Add server to infra
            var infra = storefrontMgr.GetInfrastructure(storefrontMgr.GetPlayerGroup().InfrastructureId);
            storefrontMgr.AddServerInstance(infra.Id, new ServerInstance
            {
                Id = "srv_alpha",
                Tier = ServerTier.RackUnit,
                PurchaseYear = 1992,
                PurchaseMonth = 4,
                PurchaseCost = 5_000m,
                MaxConcurrentBandwidthCapacity = 200f,
                Health = 1.0f
            });

            _ctx.Assert(storefrontMgr.GetAllStorefronts().Count == 2, "Persistence: Two storefronts active before save");

            // Execute save via ModManager SaveManager
            var saveId = SaveIdentity.FromSlot(1, false, testDir);
            var saveRes = modManager.Saves.SaveCurrent(saveId);
            _ctx.Assert(saveRes.IsSuccess, "ModManager.Saves.SaveCurrent succeeded");
            _ctx.Assert(File.Exists(saveId.FullSidecarPath), "Persistence: Sidecar JSON file exists on disk");

            // Simulate modifying or clearing memory state
            storefrontMgr.ResetState();
            _ctx.Assert(storefrontMgr.PlayerGroupId == null, "ResetState: Memory cleared");
            _ctx.Assert(storefrontMgr.GetAllStorefronts().Count == 0, "ResetState: Storefronts empty");

            // Load save game
            var loadRes = modManager.Saves.LoadSave(saveId);
            _ctx.Assert(loadRes.IsSuccess, "ModManager.Saves.LoadSave succeeded");
            storefrontMgr.OnSaveLoaded();

            // Verify rehydrated state
            _ctx.Assert(storefrontMgr.PlayerGroupId == "group_player", "Rehydrated: PlayerGroupId restored");
            _ctx.Assert(storefrontMgr.GetAllStorefronts().Count == 2, "Rehydrated: Two storefronts restored");
            _ctx.Assert(storefrontMgr.HasStorefront("store_player"), "Rehydrated: Primary storefront restored");
            _ctx.Assert(storefrontMgr.HasStorefront("store_indie"), "Rehydrated: Subsidiary restored");

            var rehydratedGroup = storefrontMgr.GetPlayerGroup();
            _ctx.Assert(rehydratedGroup != null, "Rehydrated: Group restored");
            _ctx.Assert(rehydratedGroup.SubsidiaryStorefrontIds.Contains("store_indie"), "Rehydrated: Subsidiary ID preserved in group");

            var rehydratedInfra = storefrontMgr.GetInfrastructure(rehydratedGroup.InfrastructureId);
            _ctx.Assert(rehydratedInfra != null, "Rehydrated: Infrastructure restored");
            _ctx.Assert(rehydratedInfra.OwnedServers.Count == 1, "Rehydrated: ServerInstance restored");
            _ctx.Assert(rehydratedInfra.OwnedServers[0].Id == "srv_alpha", "Rehydrated: Server ID matches");

            // Repeated OnNewGame resets rehydrated state
            modManager.OnNewGame();
            _ctx.Assert(storefrontMgr.PlayerGroupId == null, "Repeated OnNewGame: State reset again");
            _ctx.Assert(storefrontMgr.GetAllStorefronts().Count == 0, "Repeated OnNewGame: Storefronts empty");

            // Shutdown
            modManager.Shutdown();
            _ctx.Assert(!storefrontMgr.IsInitialized, "ModManager.Shutdown: StorefrontManager shut down");
        }
    }
}
