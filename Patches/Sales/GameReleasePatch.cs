using System;
using HarmonyLib;
using MGT2_OverhaulMod.Core.Events;

namespace MGT2_OverhaulMod.Patches.Sales
{
    /// <summary>
    /// Observes game market release transitions via <c>gameScript.SetOnMarket()</c>.
    /// Dispatches <see cref="GameReleasedEvent"/> to the mod's decoupled event pipeline.
    /// Strictly non-invasive: does not replace or modify vanilla release execution.
    /// </summary>
    [HarmonyPatch(typeof(gameScript))]
    public static class GameReleasePatch
    {
        /// <summary>
        /// Captures whether the game was already on the market before <c>SetOnMarket()</c> executes.
        /// </summary>
        [HarmonyPatch(nameof(gameScript.SetOnMarket))]
        [HarmonyPrefix]
        public static void SetOnMarket_Prefix(gameScript __instance, out bool __state)
        {
            __state = (__instance != null && !__instance.isOnMarket);
        }

        /// <summary>
        /// Inspects the post-execution state. If the game transitioned from unreleased to on-market,
        /// publishes a single <see cref="GameReleasedEvent"/>.
        /// </summary>
        [HarmonyPatch(nameof(gameScript.SetOnMarket))]
        [HarmonyPostfix]
        public static void SetOnMarket_Postfix(gameScript __instance, bool __state)
        {
            if (__instance == null || !__state || !__instance.isOnMarket) return;

            try
            {
                int gameId = __instance.myID;
                string gameTitle = __instance.GetNameSimple();
                int devId = __instance.developerID;
                int pubId = __instance.publisherID;
                int releaseYear = __instance.mS_ != null ? __instance.mS_.year : 1976;
                int releaseMonth = __instance.mS_ != null ? __instance.mS_.month : 1;
                bool isPlayer = __instance.IsMyGame();

                var evt = new GameReleasedEvent(gameId, gameTitle, devId, pubId, releaseYear, releaseMonth, isPlayer);
                Plugin.ModManager?.Events?.Publish(evt);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[GameReleasePatch] Unexpected error publishing GameReleasedEvent: {ex}");
            }
        }
    }
}

