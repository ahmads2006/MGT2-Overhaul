using HarmonyLib;

namespace MGT2_OverhaulMod.Patches
{
    /// <summary>
    /// Phase 1 infrastructure verification patch:
    /// Hooks into early game UI and core simulation lifecycle to confirm Harmony hook communication.
    /// </summary>
    [HarmonyPatch]
    public static class DiagnosticsPatch
    {
        // 1. Hook into UI initialization (runs on game launch / main menu)
        [HarmonyPatch(typeof(GUI_Main), "Awake")]
        [HarmonyPostfix]
        public static void GuiMain_Awake_Postfix()
        {
            Plugin.Log.LogInfo("[Hook Verified] GUI_Main.Awake() intercepted successfully - UI system is active!");
        }

        // 2. Hook into the core game engine & simulation lifecycle (runs when entering game loop)
        [HarmonyPatch(typeof(mainScript), "Start")]
        [HarmonyPostfix]
        public static void MainScript_Start_Postfix(mainScript __instance)
        {
            Plugin.Log.LogInfo($"[Hook Verified] mainScript.Start() intercepted! Game Build: {__instance.buildVersion}, In-Game Year: {__instance.year}");
        }
    }
}

