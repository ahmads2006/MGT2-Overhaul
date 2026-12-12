using System;
using HarmonyLib;
using MGT2_OverhaulMod.Core.Events;

namespace MGT2_OverhaulMod.Patches.Sales
{
    /// <summary>
    /// Non-invasive snapshot observer around <c>gameScript.SellGame()</c>.
    /// Captures cumulative sales counters before execution and calculates exact delta values post-execution.
    /// Publishes <see cref="GameSalesRecordedEvent"/> and <see cref="DigitalSalesRecordedEvent"/> without
    /// modifying vanilla sales, demand curves, revenue totals, or physical inventory.
    /// </summary>
    [HarmonyPatch(typeof(gameScript))]
    public static class GameSalesPatch
    {
        /// <summary>
        /// Lightweight pre-execution state snapshot.
        /// </summary>
        public struct SalesSnapshot
        {
            public long SellsTotal;
            public long SellsTotalOnline;
            public long UmsatzTotal;
        }

        /// <summary>
        /// Reads baseline cumulative sales counters immediately prior to vanilla sales calculations.
        /// </summary>
        [HarmonyPatch(nameof(gameScript.SellGame))]
        [HarmonyPrefix]
        public static void SellGame_Prefix(gameScript __instance, out SalesSnapshot __state)
        {
            if (__instance == null)
            {
                __state = default;
                return;
            }

            __state = new SalesSnapshot
            {
                SellsTotal = __instance.sellsTotal,
                SellsTotalOnline = __instance.sellsTotalOnline,
                UmsatzTotal = __instance.umsatzTotal
            };
        }

        /// <summary>
        /// Inspects newly recorded sales numbers after vanilla execution completes,
        /// derives exact integer deltas, and dispatches domain events.
        /// </summary>
        [HarmonyPatch(nameof(gameScript.SellGame))]
        [HarmonyPostfix]
        public static void SellGame_Postfix(gameScript __instance, SalesSnapshot __state)
        {
            if (__instance == null) return;

            try
            {
                long deltaTotal = __instance.sellsTotal - __state.SellsTotal;
                long deltaDigital = __instance.sellsTotalOnline - __state.SellsTotalOnline;
                long deltaUmsatz = __instance.umsatzTotal - __state.UmsatzTotal;

                // Ignore observations with zero or negative sales deltas
                if (deltaTotal <= 0 && deltaDigital <= 0)
                    return;

                int gameId = __instance.myID;
                int weekNumber = __instance.weeksOnMarket;
                int year = __instance.mS_ != null ? __instance.mS_.year : 1976;
                int month = __instance.mS_ != null ? __instance.mS_.month : 1;

                // Digital selling price from verkaufspreis[3] (with standard fallback)
                int digitalPrice = 0;
                if (__instance.verkaufspreis != null && __instance.verkaufspreis.Length > 3)
                    digitalPrice = __instance.verkaufspreis[3];
                if (digitalPrice <= 0 && __instance.verkaufspreis != null && __instance.verkaufspreis.Length > 0)
                    digitalPrice = __instance.verkaufspreis[0];

                // 1. Publish aggregate sales event if total units sold > 0
                if (deltaTotal > 0)
                {
                    long netRevenue = deltaUmsatz;
                    var salesEvt = new GameSalesRecordedEvent(gameId, deltaTotal, deltaUmsatz, netRevenue, weekNumber, year, month);
                    Plugin.ModManager?.Events?.Publish(salesEvt);
                }

                // 2. Publish digital-specific sales event if digital units sold > 0
                if (deltaDigital > 0)
                {
                    decimal grossDigitalRevenue = deltaDigital * digitalPrice;
                    var digitalEvt = new DigitalSalesRecordedEvent(gameId, deltaDigital, grossDigitalRevenue, digitalPrice, weekNumber, year, month);
                    Plugin.ModManager?.Events?.Publish(digitalEvt);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[GameSalesPatch] Unexpected error calculating sales delta: {ex}");
            }
        }
    }
}

