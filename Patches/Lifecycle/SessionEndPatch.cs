using System;
using HarmonyLib;

namespace MGT2_OverhaulMod.Patches.Lifecycle
{
    /// <summary>
    /// Detects when a gameplay session is terminated by the player.
    /// Contains two independent patches targeting different exit paths.
    /// </summary>
    public static class SessionEndPatch
    {
        /// <summary>
        /// Fires before the player confirms "Return to Main Menu" in the in-game pause menu.
        /// </summary>
        /// <remarks>
        /// <para><b>Target:</b> <c>Menu_BackToMainMenu.BUTTON_Yes()</c></para>
        /// <para><b>Verified signature:</b> <c>void BUTTON_Yes()</c> — instance, no parameters.</para>
        /// <para><b>Hook type: Prefix.</b></para>
        /// <para><b>Rationale for Prefix:</b> The active save context is cleared <i>before</i> the
        /// vanilla "return to menu" logic runs. This ensures that if any vanilla teardown path
        /// unexpectedly triggers a save or load check, it will not find a stale identity.
        /// The mod does not perform a save during session end; this is only a context clear.</para>
        /// <para><b>The BUTTON_Yes method:</b> Confirmed to exist via assembly reflection.
        /// <c>Menu_BackToMainMenu</c> also has <c>BUTTON_Abbrechen</c> (cancel). Only <c>BUTTON_Yes</c>
        /// confirms the transition.</para>
        /// </remarks>
        [HarmonyPatch(typeof(Menu_BackToMainMenu), nameof(Menu_BackToMainMenu.BUTTON_Yes))]
        [HarmonyPrefix]
        public static void BackToMainMenu_Prefix()
        {
            try
            {
                Plugin.Lifecycle?.OnSessionEnded();
                Plugin.AIResearchWork?.EndAllSessions();
                Plugin.AIResearchUI?.CloseForSessionEnd();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[SessionEndPatch] Unexpected error during BackToMainMenu transition: {ex}");
            }
        }

        /// <summary>
        /// Fires before the player confirms "Quit Game" from the in-game pause menu.
        /// </summary>
        /// <remarks>
        /// <para><b>Target:</b> <c>Menu_CloseGame.BUTTON_Yes()</c></para>
        /// <para><b>Verified signature:</b> <c>void BUTTON_Yes()</c> — instance, no parameters.</para>
        /// <para><b>Hook type: Prefix.</b> Same rationale as <c>BackToMainMenu_Prefix</c>.</para>
        /// <para><b>Distinction from plugin shutdown:</b> This fires when the player quits the game
        /// process entirely. <c>Plugin.OnDestroy</c> (which calls <c>Lifecycle.OnShutdown</c> and
        /// <c>ModManager.Shutdown</c>) will also fire during process teardown. The coordinator handles
        /// this gracefully: <c>OnSessionEnded</c> clears context, then <c>OnShutdown</c> transitions
        /// to <see cref="Core.Lifecycle.SessionState.ShuttingDown"/> and suppresses further dispatches.</para>
        /// </remarks>
        [HarmonyPatch(typeof(Menu_CloseGame), nameof(Menu_CloseGame.BUTTON_Yes))]
        [HarmonyPrefix]
        public static void CloseGame_Prefix()
        {
            try
            {
                Plugin.Lifecycle?.OnSessionEnded();
                Plugin.AIResearchWork?.EndAllSessions();
                Plugin.AIResearchUI?.CloseForSessionEnd();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[SessionEndPatch] Unexpected error during CloseGame transition: {ex}");
            }
        }

        /// <summary>
        /// Secondary safeguard: fires after <c>GUI_Main.Awake()</c> runs.
        /// If the start menu is active, transitions state to <see cref="Core.Lifecycle.SessionState.MainMenu"/>.
        /// </summary>
        /// <remarks>
        /// <para><b>Target:</b> <c>GUI_Main.Awake()</c></para>
        /// <para><b>Verified signature:</b> <c>void Awake()</c> — instance, no parameters.
        /// <c>GUI_Main</c> has <c>IsStartMenuActive()</c> instance method returning <c>bool</c>.</para>
        /// <para><b>Hook type: Postfix.</b></para>
        /// <para><b>Purpose:</b> Handles the edge case where the player returns to the main menu via
        /// a Unity scene reload that bypasses the explicit <c>BUTTON_Yes</c> confirmation UI — for
        /// example, if the game internally calls a scene transition. This ensures the coordinator
        /// always reaches <see cref="Core.Lifecycle.SessionState.MainMenu"/> when the start menu is
        /// visible.</para>
        /// <para><b>Active game sessions:</b> If <c>CurrentState</c> is <c>InGame</c> when this fires,
        /// <c>OnMainMenuLoaded</c> will call <c>EndSessionInternal</c> to clear the save context before
        /// transitioning. This prevents stale identity from leaking.</para>
        /// <para><b>No-op during loading:</b> <c>GUI_Main.Awake</c> fires once when the scene that
        /// contains <c>GUI_Main</c> is loaded. If <c>IsStartMenuActive()</c> returns <c>false</c>
        /// (game is loading a save or already in-game), the call to <c>OnMainMenuLoaded</c> is
        /// skipped entirely.</para>
        /// </remarks>
        [HarmonyPatch(typeof(GUI_Main), "Awake")]
        [HarmonyPostfix]
        public static void GuiMain_Awake_Postfix(GUI_Main __instance)
        {
            try
            {
                if (__instance != null && __instance.IsStartMenuActive())
                {
                    Plugin.Lifecycle?.OnMainMenuLoaded();
                    Plugin.AIResearchWork?.EndAllSessions();
                    Plugin.AIResearchUI?.CloseForSessionEnd();
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[SessionEndPatch] Unexpected error during GUI_Main.Awake check: {ex}");
            }
        }
    }
}
