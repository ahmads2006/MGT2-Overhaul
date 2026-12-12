using System;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Persistence;
using MGT2_OverhaulMod.Systems.AIModels;
using MGT2_OverhaulMod.Systems.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIStudioRuntimeCompositionTests
    {
        public static void Run(TestRunner.TestContext context)
        {
            var campaignId = Guid.Parse("daeb6ec4-b9f2-4c28-89ce-b2b9a2c6de76");
            const int companyId = 421;
            PlayerCompanyContextResult playerContext =
                PlayerCompanyContextResult.AvailableFor(campaignId, companyId);
            AIModelCatalog catalog =
                AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault());
            var modelManager = new AIModelManager(
                () => playerContext,
                catalog,
                new AIModelPrerequisiteChecker(null),
                new AIResearchDepartmentManager());
            var identity = new CampaignIdentityManager(
                () => PlayerCompanyIdentityValidationResult.AvailableFor(companyId),
                () => campaignId);
            identity.AttachModelManager(modelManager);
            identity.OnNewGame();
            var contextProvider = new FixedContextProvider(playerContext);

            AIStudioRuntimeComposition composition =
                AIStudioRuntimeComposition.Create(
                    identity,
                    contextProvider,
                    modelManager,
                    catalog);
            AIStudioAssignmentManager assignments = composition.Assignments;
            bool productionResolverSelected =
                composition.ProjectResolver is VanillaAIStudioProjectResolver &&
                ReferenceEquals(
                    assignments,
                    identity.AttachedAIStudioAssignmentManager);
            var modManager = new ModManager();
            modManager.RegisterSystem(identity);
            modManager.RegisterSystem(modelManager);
            bool singleSaveOwner = modManager.Saves.RegisteredSystemCount == 1 &&
                identity.SaveKey == CampaignIdentityManagerSaveKey;

            JToken payload = identity.SaveData();
            bool aiStudioPersistsInExistingPayload =
                (int)payload["ModelData"]["StateVersion"] == 8 &&
                payload["ModelData"]["AIStudio"] != null;

            identity.LoadData(payload);
            bool stableAfterLoad =
                ReferenceEquals(
                    assignments,
                    identity.AttachedAIStudioAssignmentManager) &&
                identity.LastAIStudioRestorationResult?.Succeeded == true;
            identity.OnNewGame();
            bool stableAcrossSessionReset =
                ReferenceEquals(assignments, composition.Assignments) &&
                ReferenceEquals(
                    assignments,
                    identity.AttachedAIStudioAssignmentManager) &&
                identity.SaveData()["ModelData"]["AIStudio"] != null;

            context.Assert(
                productionResolverSelected &&
                singleSaveOwner &&
                aiStudioPersistsInExistingPayload &&
                stableAfterLoad &&
                stableAcrossSessionReset,
                "AI Studio runtime: compose one production resolver/manager, retain AIModels persistence ownership, and reuse manager across session resets");
        }

        private const string CampaignIdentityManagerSaveKey = "AIModels";

        private sealed class FixedContextProvider : IPlayerCompanyContextProvider
        {
            private readonly PlayerCompanyContextResult _context;

            public FixedContextProvider(PlayerCompanyContextResult context)
            {
                _context = context;
            }

            public PlayerCompanyContextResult Resolve()
            {
                return _context;
            }
        }
    }
}
