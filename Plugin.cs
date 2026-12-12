using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Lifecycle;
using MGT2_OverhaulMod.Patches.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using MGT2_OverhaulMod.Systems.AIResearch.UI;
using MGT2_OverhaulMod.Systems.AIResearch.Work;
using MGT2_OverhaulMod.Systems.AIModels;
using MGT2_OverhaulMod.Systems.StockMarket;
using MGT2_OverhaulMod.Systems.Storefront;

namespace MGT2_OverhaulMod
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInProcess("Mad Games Tycoon 2.exe")]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.ahmad.mgt2.overhaulmod";
        public const string PluginName = "MGT2 Overhaul Mod";
        public const string PluginVersion = "1.0.0";

        internal static ManualLogSource Log { get; private set; }
        private static ConfigEntry<float> ResearcherProductivityMultiplierSetting { get; set; }
        private static ConfigEntry<float> AIModelBaseComputeCapacitySetting { get; set; }
        public static float ResearcherProductivityMultiplier =>
            ResearcherProductivityMultiplierSetting?.Value ?? 1.25f;
        public static ModManager ModManager { get; private set; }
        public static GameLifecycleCoordinator Lifecycle { get; private set; }
        public static StockMarketManager StockMarket => ModManager?.GetSystem<StockMarketManager>();
        public static StorefrontManager Storefront => ModManager?.GetSystem<StorefrontManager>();
        public static AIResearchManager AIResearch => ModManager?.GetSystem<AIResearchManager>();
        public static AIResearchDepartmentManager AIResearchDepartments =>
            ModManager?.GetSystem<AIResearchDepartmentManager>();
        public static AIResearchDepartmentSelectionManager AIResearchSelections =>
            ModManager?.GetSystem<AIResearchDepartmentSelectionManager>();
        public static AIResearchUIService AIResearchUI { get; private set; }
        public static AIResearchWorkService AIResearchWork =>
            ModManager?.GetSystem<AIResearchWorkService>();
        public static CampaignIdentityManager CampaignIdentity =>
            ModManager?.GetSystem<CampaignIdentityManager>();
        public static AIModelManager AIModels =>
            ModManager?.GetSystem<AIModelManager>();
        public static AIStudioAssignmentManager AIStudioAssignments { get; private set; }
        public static AIModelTrainingContributionProcessor AIModelTrainingContributions =>
            ModManager?.GetSystem<AIModelTrainingContributionProcessor>();
        public static AIModelDepartmentTaskWorkRouter AIModelDepartmentTaskRouter { get; private set; }
        public static AIModelTrainingProgressionProcessor AIModelTrainingProgression =>
            ModManager?.GetSystem<AIModelTrainingProgressionProcessor>();
        public static AIModelEvaluationService AIModelEvaluation { get; private set; }
        public static IPlayerCompanyContextProvider PlayerCompanyContext { get; private set; }

        private Harmony harmony;

        private void Awake()
        {
            Log = Logger;
            ResearcherProductivityMultiplierSetting = Config.Bind(
                "AI Research",
                "ResearcherProductivityMultiplier",
                1.25f,
                new ConfigDescription(
                    "Multiplier applied to final AI research work for Researcher-profession employees; all other professions use 1.0. Values above 1.0 preserve the profession advantage.",
                    new AcceptableValueRange<float>(1.01f, 3f)));
            AIModelBaseComputeCapacitySetting = Config.Bind(
                "AI Models",
                "BaseComputeCapacity",
                1f,
                new ConfigDescription(
                    "Provisional company compute capacity available each in-game week for AI model training. This is abstract capacity, not physical hardware.",
                    new AcceptableValueRange<float>(0.1f, 1000f)));
            Log.LogInfo($"{PluginName} v{PluginVersion} is initializing...");

            // 1. Initialize central system coordinator & lifecycle bridge
            ModManager = new ModManager();
            var campaignIdentity = new CampaignIdentityManager();
            ModManager.RegisterSystem(campaignIdentity);
            ModManager.RegisterSystem(new StorefrontManager());
            ModManager.RegisterSystem(new StockMarketManager());
            var departments = new AIResearchDepartmentManager(AIResearchDepartmentRoomProvider.GetLoadedRooms);
            var research = new AIResearchManager(events: ModManager.Events);
            var selections = new AIResearchDepartmentSelectionManager(departments, research);
            var work = new AIResearchWorkService(
                () => AIResearchDepartments,
                ModManager.Events,
                () => ModManager?.GetSystem<AIResearchProgressProcessor>(),
                () => selections);
            var progressProcessor = new AIResearchProgressProcessor(
                departments,
                selections,
                research,
                ModManager.Events,
                work.ContributionEpoch);
            var modelCatalog = AIModelCatalog.CreateDefault(AIResearchCatalog.CreateDefault());
            var modelPrerequisites = new AIModelPrerequisiteChecker(
                new AIResearchPrerequisiteAdapter(research));
            Func<AIModelGameDate> gameDateProvider = () =>
            {
                mainScript main = UnityEngine.GameObject.Find("Main")?
                    .GetComponent<mainScript>();
                return main != null
                    ? new AIModelGameDate(
                        Math.Max(1, main.year),
                        Math.Max(1, Math.Min(12, main.month)),
                        Math.Max(0, main.week))
                    : new AIModelGameDate(1, 1, 0);
            };
            var models = new AIModelManager(
                () => PlayerCompanyContext?.Resolve(),
                modelCatalog,
                modelPrerequisites,
                departments,
                gameDateProvider,
                Convert.ToDecimal(AIModelBaseComputeCapacitySetting.Value));
            campaignIdentity.AttachModelManager(models);
            AIModelDepartmentTaskRouter = new AIModelDepartmentTaskWorkRouter(
                models,
                departments);
            var trainingRouter = new AIModelTrainingWorkRouter(
                () => PlayerCompanyContext?.Resolve(),
                models,
                modelCatalog,
                AIModelDepartmentTaskRouter);
            var trainingContributions = new AIModelTrainingContributionProcessor(
                trainingRouter,
                models,
                gameDateProvider);
            var trainingProgression = new AIModelTrainingProgressionProcessor(
                models,
                new AIModelComputeCapacityService());
            AIModelEvaluation = new AIModelEvaluationService(
                models,
                dateProvider: gameDateProvider);
            ModManager.RegisterSystem(departments);
            ModManager.RegisterSystem(research);
            ModManager.RegisterSystem(selections);
            ModManager.RegisterSystem(progressProcessor);
            ModManager.RegisterSystem(work);
            ModManager.RegisterSystem(models);
            ModManager.RegisterSystem(trainingContributions);
            ModManager.RegisterSystem(trainingProgression);
            ModManager.Initialize();
            Lifecycle = new GameLifecycleCoordinator(ModManager);
            PlayerCompanyContext = new PlayerCompanyContextProvider(
                () => Lifecycle != null &&
                    (Lifecycle.CurrentState == SessionState.InGame ||
                     Lifecycle.CurrentState == SessionState.LoadingSave ||
                     Lifecycle.CurrentState == SessionState.Saving),
                VanillaPlayerCompanyIdentityResolver.Resolve,
                () => CampaignIdentity?.CampaignId);
            AIStudioAssignments = AIStudioRuntimeComposition.Create(
                campaignIdentity,
                PlayerCompanyContext,
                models,
                modelCatalog).Assignments;
            AIResearchUI = new AIResearchUIService(departments, selections, research, ModManager.Events);

            // 2. Initialize Harmony patches
            try
            {
                harmony = new Harmony(PluginGuid);
                harmony.PatchAll();
                Log.LogInfo($"{PluginName} Harmony patches applied successfully!");
                AIResearchWorkPatchValidation.Validate(harmony);
            }
            catch (System.Exception ex)
            {
                Log.LogError($"Failed to initialize Harmony patches: {ex}");
            }
        }

        private void OnDestroy()
        {
            // Safely teardown mod systems before unpatching Harmony hooks
            AIResearchUI?.Dispose();
            AIResearchUI = null;
            AIModelEvaluation = null;
            AIStudioAssignments = null;
            AIModelDepartmentTaskRouter = null;
            PlayerCompanyContext = null;
            Lifecycle?.OnShutdown();
            ModManager?.Shutdown();
            harmony?.UnpatchSelf();
        }
    }
}
