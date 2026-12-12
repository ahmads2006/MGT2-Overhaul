using System;
using HarmonyLib;

namespace MGT2_OverhaulMod.Patches.Lifecycle
{
    /// <summary>
    /// Detects when a new game campaign has been fully initialized by the engine.
    /// </summary>
    /// <remarks>
    /// <para><b>Target:</b> <c>mainScript.InitNewGame()</c></para>
    /// <para><b>Verified signature:</b> <c>void InitNewGame()</c> — instance, no parameters.</para>
    /// <para><b>Hook type: Postfix.</b> All of <c>InitNewGame</c>'s work (seeding game state, setting
    /// week/month/year, creating the player, setting up platforms) has completed by the time the
    /// Postfix fires. Reading calendar state is safe. This is the only method that creates a new
    /// campaign; opening the new-game configuration menu does NOT call it.</para>
    /// <para><b>IL verification:</b> <c>InitNewGame</c> calls <c>PlayerPrefs.SetInt</c>,
    /// <c>arbeitsmarkt.ArbeitsmarktUpdaten</c>, <c>mainScript.CreatePlayer</c>,
    /// <c>unlockScript.CheckUnlock</c>, and <c>platforms.UpdatePlatformSells</c> — confirming it
    /// performs full initialization rather than just toggling a UI state.</para>
    /// <para><b>Safety:</b> Any exception thrown by the coordinator is caught here and logged.
    /// The exception never propagates into <c>InitNewGame</c>'s caller.</para>
    /// </remarks>
    [HarmonyPatch(typeof(mainScript), nameof(mainScript.InitNewGame))]
    public static class NewGamePatch
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            try
            {
                Plugin.Lifecycle?.OnNewGameCreated();
                Plugin.AIResearchUI?.CloseForSessionEnd();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[NewGamePatch] Unexpected error in new-game lifecycle delegation: {ex}");
            }
        }
    }
}
