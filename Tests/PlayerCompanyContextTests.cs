using System;
using System.Globalization;
using System.IO;
using MGT2_OverhaulMod.Core.Persistence;
using MGT2_OverhaulMod.Systems.AIModels;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Tests
{
    public static class PlayerCompanyContextTests
    {
        public static void Run(TestRunner.TestContext context, string testDirectory)
        {
            RunCompanyIdentityValidation(context);
            RunContextResolution(context);
            RunOwnershipValidation(context);
            RunCampaignIdentityLifecycle(context);
            RunPersistence(context, testDirectory);
            RunMainMenuReload(context, testDirectory);
        }

        private static void RunCompanyIdentityValidation(TestRunner.TestContext context)
        {
            PlayerCompanyIdentityValidationResult invalidId =
                PlayerCompanyIdentityValidator.Validate(0, 0, true, true, true);
            context.Assert(
                invalidId.Status == PlayerCompanyContextStatus.IdentityMismatch &&
                !invalidId.CompanyId.HasValue,
                "Player company: Reject invalid player company ID");

            PlayerCompanyIdentityValidationResult missingPublisher =
                PlayerCompanyIdentityValidator.Validate(100000, null, null, null, null);
            context.Assert(
                missingPublisher.Status == PlayerCompanyContextStatus.CompanyUnavailable,
                "Player company: Reject missing publisher");

            PlayerCompanyIdentityValidationResult mismatchedPublisher =
                PlayerCompanyIdentityValidator.Validate(100000, 7, true, true, true);
            context.Assert(
                mismatchedPublisher.Status == PlayerCompanyContextStatus.IdentityMismatch,
                "Player company: Reject publisher ID mismatch");

            PlayerCompanyIdentityValidationResult npcPublisher =
                PlayerCompanyIdentityValidator.Validate(100000, 100000, false, true, true);
            context.Assert(
                npcPublisher.Status == PlayerCompanyContextStatus.IdentityMismatch,
                "Player company: Reject non-player publisher");

            PlayerCompanyIdentityValidationResult wrongRole =
                PlayerCompanyIdentityValidator.Validate(100000, 100000, true, true, false);
            context.Assert(
                wrongRole.Status == PlayerCompanyContextStatus.IdentityMismatch,
                "Player company: Require verified developer and publisher roles");

            PlayerCompanyIdentityValidationResult valid =
                PlayerCompanyIdentityValidator.Validate(100000, 100000, true, true, true);
            context.Assert(
                valid.IsAvailable && valid.CompanyId == 100000,
                "Player company: Accept matching player publisher");
        }

        private static void RunContextResolution(TestRunner.TestContext context)
        {
            Guid campaignId = Guid.NewGuid();
            PlayerCompanyIdentityValidationResult company =
                PlayerCompanyIdentityValidator.Validate(100000, 100000, true, true, true);

            PlayerCompanyContextProvider notReady = new PlayerCompanyContextProvider(
                () => false,
                () => company,
                () => campaignId);
            PlayerCompanyContextResult result = notReady.Resolve();
            context.Assert(
                result.Status == PlayerCompanyContextStatus.GameNotReady &&
                !result.CampaignId.HasValue &&
                !result.CompanyId.HasValue,
                "Player context: Missing game context fails closed");

            PlayerCompanyContextProvider unknownCampaign = new PlayerCompanyContextProvider(
                () => true,
                () => company,
                () => null);
            result = unknownCampaign.Resolve();
            context.Assert(
                result.Status == PlayerCompanyContextStatus.CampaignUnknown &&
                !result.CampaignId.HasValue &&
                !result.CompanyId.HasValue,
                "Player context: Missing campaign GUID fails closed");

            PlayerCompanyContextProvider missingCompany = new PlayerCompanyContextProvider(
                () => true,
                () => PlayerCompanyIdentityValidationResult.Unavailable(
                    PlayerCompanyContextStatus.CompanyUnavailable),
                () => campaignId);
            result = missingCompany.Resolve();
            context.Assert(
                result.Status == PlayerCompanyContextStatus.CompanyUnavailable &&
                !result.CampaignId.HasValue &&
                !result.CompanyId.HasValue,
                "Player context: Missing publisher fails closed");

            PlayerCompanyContextProvider validProvider = new PlayerCompanyContextProvider(
                () => true,
                () => company,
                () => campaignId);
            result = validProvider.Resolve();
            context.Assert(
                result.IsAvailable &&
                result.CampaignId == campaignId &&
                result.CompanyId == 100000,
                "Player context: Expose both identities only when verified");
        }

        private static void RunOwnershipValidation(TestRunner.TestContext context)
        {
            Guid campaignId = Guid.NewGuid();
            PlayerCompanyContextResult validContext = PlayerCompanyContextResult.AvailableFor(campaignId, 100000);
            AIModel model = new AIModel(
                "model.test",
                campaignId.ToString("D"),
                100000.ToString(CultureInfo.InvariantCulture),
                AIModelType.All[0].Id);

            context.Assert(
                AIModelOwnershipValidator.IsOwnedBy(model, validContext),
                "Model ownership: Accept matching campaign and company");
            context.Assert(
                !AIModelOwnershipValidator.IsOwnedBy(
                    model.CampaignId,
                    "7",
                    validContext),
                "Model ownership: Reject mismatched company");
            context.Assert(
                !AIModelOwnershipValidator.IsOwnedBy(
                    Guid.NewGuid().ToString("D"),
                    model.OwnerCompanyId,
                    validContext),
                "Model ownership: Reject mismatched campaign");
            context.Assert(
                !AIModelOwnershipValidator.IsOwnedBy(
                    model,
                    PlayerCompanyContextResult.Unavailable(PlayerCompanyContextStatus.CampaignUnknown)),
                "Model ownership: Reject unavailable context");
        }

        private static void RunCampaignIdentityLifecycle(TestRunner.TestContext context)
        {
            Guid generatedId = Guid.NewGuid();
            int generatedCount = 0;
            CampaignIdentityManager manager = CreateCampaignManager(
                () => PlayerCompanyIdentityValidator.Validate(100000, 100000, true, true, true),
                () =>
                {
                    generatedCount++;
                    return generatedId;
                });

            manager.ResetState();
            manager.OnSaveLoaded();
            context.Assert(
                manager.CampaignId == generatedId && generatedCount == 1,
                "Campaign identity: Generate for verified legacy save with missing GUID");

            JToken saved = manager.SaveData();
            CampaignIdentityManager reloaded = CreateCampaignManager(
                () => PlayerCompanyIdentityValidator.Validate(100000, 100000, true, true, true),
                Guid.NewGuid);
            reloaded.LoadData(saved);
            reloaded.OnSaveLoaded();
            context.Assert(
                reloaded.CampaignId == generatedId,
                "Campaign identity: Preserve GUID through payload round trip");

            CampaignIdentityManager noCompany = CreateCampaignManager(
                () => PlayerCompanyIdentityValidationResult.Unavailable(
                    PlayerCompanyContextStatus.CompanyUnavailable),
                Guid.NewGuid);
            noCompany.LoadData(null);
            noCompany.OnSaveLoaded();
            context.Assert(
                !noCompany.CampaignId.HasValue && noCompany.SaveData() == null,
                "Campaign identity: Do not generate without verified company context");

            CampaignIdentityManager newGame = CreateCampaignManager(
                () => PlayerCompanyIdentityValidationResult.Unavailable(
                    PlayerCompanyContextStatus.CompanyUnavailable),
                () => generatedId);
            newGame.ResetState();
            newGame.OnNewGame();
            Guid? newGameId = newGame.CampaignId;
            newGame.OnNewGame();
            context.Assert(
                newGameId == generatedId && newGame.CampaignId == generatedId,
                "Campaign identity: Generate exactly once for a new campaign");

        }

        private static void RunPersistence(TestRunner.TestContext context, string testDirectory)
        {
            string identityDirectory = Path.Combine(testDirectory, "campaign_identity");
            Directory.CreateDirectory(identityDirectory);
            SaveIdentity firstSlot = new SaveIdentity(1, "savegame", identityDirectory);
            SaveIdentity secondSlot = new SaveIdentity(2, "savegame", identityDirectory);
            Guid campaignId = Guid.NewGuid();

            CampaignIdentityManager source = CreateCampaignManager(
                () => PlayerCompanyIdentityValidator.Validate(100000, 100000, true, true, true),
                () => campaignId);
            SaveManager saveManager = new SaveManager();
            saveManager.RegisterSystem(source);
            saveManager.OnNewGame();
            source.OnNewGame();
            PersistenceResult firstSave = saveManager.SaveCurrent(firstSlot);
            PersistenceResult secondSave = saveManager.SaveCurrent(secondSlot);
            context.Assert(
                firstSave.IsSuccess && secondSave.IsSuccess,
                "Campaign identity: Persist the campaign GUID to multiple save slots");

            CampaignIdentityManager loaded = CreateCampaignManager(
                () => PlayerCompanyIdentityValidator.Validate(100000, 100000, true, true, true),
                Guid.NewGuid);
            SaveManager loadManager = new SaveManager();
            loadManager.RegisterSystem(loaded);
            PersistenceResult loadResult = loadManager.LoadSave(secondSlot);
            loaded.OnSaveLoaded();
            context.Assert(
                loadResult.IsSuccess && loaded.CampaignId == campaignId,
                "Campaign identity: Same campaign loaded from another save slot");

            CampaignIdentityManager legacy = CreateCampaignManager(
                () => PlayerCompanyIdentityValidator.Validate(100000, 100000, true, true, true),
                () => campaignId);
            SaveManager legacySaveManager = new SaveManager();
            legacySaveManager.RegisterSystem(legacy);
            PersistenceResult missingPayload = legacySaveManager.LoadSave(
                new SaveIdentity(3, "savegame", identityDirectory));
            legacy.OnSaveLoaded();
            context.Assert(
                missingPayload.Status == PersistenceStatus.SidecarNotFound &&
                legacy.CampaignId == campaignId,
                "Campaign identity: Initialize a missing legacy sidecar after company verification");

            string corruptedDirectory = Path.Combine(testDirectory, "campaign_identity_corrupted");
            Directory.CreateDirectory(corruptedDirectory);
            SaveIdentity corruptedSlot = new SaveIdentity(1, "savegame", corruptedDirectory);
            File.WriteAllText(corruptedSlot.FullSidecarPath, "{ invalid json");
            CampaignIdentityManager corruptedLoad = CreateCampaignManager(
                () => PlayerCompanyIdentityValidator.Validate(100000, 100000, true, true, true),
                Guid.NewGuid);
            SaveManager corruptedSaveManager = new SaveManager();
            corruptedSaveManager.RegisterSystem(corruptedLoad);
            PersistenceResult corruptedResult = corruptedSaveManager.LoadSave(corruptedSlot);
            corruptedLoad.OnSaveLoaded();
            context.Assert(
                corruptedResult.Status == PersistenceStatus.CorruptedNoBackup &&
                !corruptedLoad.CampaignId.HasValue,
                "Campaign identity: Do not create a GUID when sidecar contents are corrupted");

            Guid conflictingId = Guid.NewGuid();
            SaveIdentity sameSlot = new SaveIdentity(4, "savegame", identityDirectory);
            CampaignIdentityManager conflict = CreateCampaignManager(
                () => PlayerCompanyIdentityValidator.Validate(100000, 100000, true, true, true),
                () => campaignId);
            conflict.OnNewGame();
            SaveManager conflictSaveManager = new SaveManager();
            conflictSaveManager.RegisterSystem(conflict);
            conflictSaveManager.SaveCurrent(sameSlot);
            conflictSaveManager.LoadSave(sameSlot);
            conflict.OnSaveLoaded();
            JObject conflictingEnvelope = JObject.Parse(File.ReadAllText(sameSlot.FullSidecarPath));
            conflictingEnvelope["systems"]["AIModels"] = CreatePayload(conflictingId);
            File.WriteAllText(sameSlot.FullSidecarPath, conflictingEnvelope.ToString());
            PersistenceResult conflictLoad = conflictSaveManager.LoadSave(sameSlot);
            conflict.OnSaveLoaded();
            context.Assert(
                conflictLoad.IsSuccess &&
                conflict.CampaignId == campaignId &&
                conflict.SaveData()["CampaignId"].Value<string>() == conflictingId.ToString("D"),
                "Campaign identity: Retain the rejected conflicting payload while keeping active identity");

            CampaignIdentityManager malformed = CreateCampaignManager(
                () => PlayerCompanyIdentityValidator.Validate(100000, 100000, true, true, true),
                Guid.NewGuid);
            malformed.LoadData(new JObject
            {
                ["PayloadVersion"] = CampaignIdentityManager.CurrentPayloadVersion,
                ["CampaignId"] = "not-a-guid"
            });
            malformed.OnSaveLoaded();
            context.Assert(
                !malformed.CampaignId.HasValue &&
                malformed.SaveData()["CampaignId"].Value<string>() == "not-a-guid",
                "Campaign identity: Reject malformed GUID and retain rejected payload");

            CampaignIdentityManager sameSlotReload = CreateCampaignManager(
                () => PlayerCompanyIdentityValidator.Validate(100000, 100000, true, true, true),
                Guid.NewGuid);
            sameSlotReload.OnNewGame();
            Guid sameSlotId = sameSlotReload.CampaignId.Value;
            sameSlotReload.BeforeSaveLoad(sameSlot, sameSlot);
            sameSlotReload.ResetState();
            sameSlotReload.LoadData(CreatePayload(sameSlotId));
            sameSlotReload.OnSaveLoaded();
            context.Assert(
                sameSlotReload.CampaignId == sameSlotId,
                "Campaign identity: Accept matching identity when reloading the same save");

            SaveManager sameSlotSaveManager = new SaveManager();
            sameSlotSaveManager.RegisterSystem(sameSlotReload);
            sameSlotSaveManager.LoadSave(sameSlot);
            sameSlotReload.OnSaveLoaded();
            JObject missingIdentityEnvelope = JObject.Parse(File.ReadAllText(sameSlot.FullSidecarPath));
            ((JObject)missingIdentityEnvelope["systems"]).Remove("AIModels");
            File.WriteAllText(sameSlot.FullSidecarPath, missingIdentityEnvelope.ToString());
            sameSlotSaveManager.LoadSave(sameSlot);
            sameSlotReload.OnSaveLoaded();
            context.Assert(
                sameSlotReload.CampaignId == sameSlotId &&
                sameSlotReload.SaveData()["CampaignId"].Value<string>() == sameSlotId.ToString("D"),
                "Campaign identity: Restore the established identity when the same-slot payload is missing");
        }

        private static void RunMainMenuReload(TestRunner.TestContext context, string testDirectory)
        {
            string identityDirectory = Path.Combine(testDirectory, "campaign_menu_reload");
            Directory.CreateDirectory(identityDirectory);
            SaveIdentity identity = new SaveIdentity(1, "savegame", identityDirectory);
            Guid campaignId = Guid.NewGuid();

            CampaignIdentityManager campaign = CreateCampaignManager(
                () => PlayerCompanyIdentityValidator.Validate(100000, 100000, true, true, true),
                () => campaignId);
            MGT2_OverhaulMod.Core.ModManager modManager = new MGT2_OverhaulMod.Core.ModManager();
            modManager.RegisterSystem(campaign);
            modManager.Initialize();

            MGT2_OverhaulMod.Core.Lifecycle.GameLifecycleCoordinator lifecycle =
                new MGT2_OverhaulMod.Core.Lifecycle.GameLifecycleCoordinator(modManager);
            lifecycle.OnMainMenuLoaded();
            lifecycle.OnNewGameCreated();
            Guid? createdId = campaign.CampaignId;
            PersistenceResult saveResult = lifecycle.OnGameSaved(identity);
            lifecycle.OnSessionEnded();
            lifecycle.OnMainMenuLoaded();

            context.Assert(
                saveResult.IsSuccess && campaign.CampaignId == createdId,
                "Campaign identity: Main-menu return preserves established campaign identity");

            PersistenceResult loadResult = lifecycle.OnSaveLoaded(identity);
            context.Assert(
                loadResult.IsSuccess && campaign.CampaignId == createdId && createdId == campaignId,
                "Campaign identity: Reload after main-menu return restores the same campaign GUID");

            modManager.Shutdown();
        }

        private static CampaignIdentityManager CreateCampaignManager(
            Func<PlayerCompanyIdentityValidationResult> companyResolver,
            Func<Guid> guidFactory)
        {
            return new CampaignIdentityManager(companyResolver, guidFactory);
        }

        private static JObject CreatePayload(Guid campaignId)
        {
            return new JObject
            {
                ["PayloadVersion"] = CampaignIdentityManager.CurrentPayloadVersion,
                ["CampaignId"] = campaignId.ToString("D")
            };
        }
    }
}
