using System;
using HarmonyLib;

namespace MGT2_OverhaulMod.Patches.Lifecycle
{
    /// <summary>
    /// Detects completed in-game week (day) and month calendar transitions.
    /// </summary>
    /// <remarks>
    /// <para><b>Targets:</b></para>
    /// <list type="bullet">
    ///   <item><c>mainScript.WochenUpdates()</c> — instance, <c>void</c>, no parameters. Dispatches weekly game logic.</item>
    ///   <item><c>mainScript.MonatlicheUpdates()</c> — instance, <c>void</c>, no parameters. Dispatches monthly game logic.</item>
    /// </list>
    /// <para><b>Call chain (verified via IL analysis of <c>UpdateTime</c>):</b></para>
    /// <code>
    ///   mainScript.Update()
    ///     → mainScript.UpdateTime()          [called when dayTimer expires]
    ///       → mainScript.UpdateWeatherEffects()
    ///       → mainScript.Autosave()          [conditional]
    ///       → mainScript.WochenUpdates()     [weekly: sales, trends, employees]
    ///       → mainScript.MonatlicheUpdates() [conditional: monthly: costs, awards]
    /// </code>
    /// <para><b>Hook type: Postfix on both methods.</b></para>
    /// <para><b>Rationale:</b> By the time each Postfix fires, the game engine has fully applied all
    /// weekly/monthly state changes — including incrementing <c>mainScript.week</c>,
    /// <c>mainScript.month</c>, and <c>mainScript.year</c>. Reading these values in the Postfix
    /// therefore captures the <i>new</i> calendar state after the transition, not a stale value.</para>
    /// <para><b>Calendar field semantics (verified):</b></para>
    /// <list type="bullet">
    ///   <item><c>mainScript.week</c> (public <c>int</c>) — the in-game "week" counter, functioning as the
    ///   day-granularity index. MGT2 time advances in weekly steps (not individual days).</item>
    ///   <item><c>mainScript.month</c> (public <c>int</c>) — current in-game month (1–12).</item>
    ///   <item><c>mainScript.year</c> (public <c>int</c>) — current in-game year.</item>
    /// </list>
    /// <para><b>Dispatch ordering:</b> <c>WochenUpdates</c> is always called before
    /// <c>MonatlicheUpdates</c> within the same <c>UpdateTime</c> invocation. Therefore
    /// <c>OnDayPassed</c> is always dispatched before <c>OnMonthPassed</c>. This ordering is
    /// deterministic and guaranteed by the IL structure of <c>UpdateTime</c>.</para>
    /// <para><b>Year rollover:</b> When a year increments, <c>month</c> returns to 1 and <c>year</c>
    /// is already incremented before <c>MonatlicheUpdates</c> runs. Subscribers can detect year
    /// transitions by observing <c>OnMonthPassed(month: 1, year: newYear)</c>.</para>
    /// <para><b>Duplicate prevention:</b> The <see cref="Core.Lifecycle.GameLifecycleCoordinator"/>
    /// deduplicates by (day, month, year) and (month, year) respectively. Unity frame-level noise
    /// cannot cause duplicate callbacks because <c>UpdateTime</c> only calls <c>WochenUpdates</c>
    /// when <c>dayTimer</c> expires — not every frame.</para>
    /// <para><b>Safety:</b> Exceptions in the coordinator are caught in this patch and logged.
    /// They never propagate back to <c>Update()</c>.</para>
    /// </remarks>
    [HarmonyPatch(typeof(mainScript))]
    public static class TimeProgressionPatch
    {
        /// <summary>
        /// Fires after each completed week (day) transition in the game calendar.
        /// Reads the new calendar state from the <c>mainScript</c> instance fields.
        /// </summary>
        [HarmonyPatch(nameof(mainScript.WochenUpdates))]
        [HarmonyPostfix]
        public static void WochenUpdates_Postfix(mainScript __instance)
        {
            if (__instance == null) return;

            try
            {
                Plugin.Lifecycle?.OnDayPassed(__instance.week, __instance.month, __instance.year);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[TimeProgressionPatch] Unexpected error during weekly tick dispatch: {ex}");
            }
        }

        /// <summary>
        /// Fires after each completed month rollover in the game calendar.
        /// Reads the new calendar state from the <c>mainScript</c> instance fields.
        /// </summary>
        [HarmonyPatch(nameof(mainScript.MonatlicheUpdates))]
        [HarmonyPostfix]
        public static void MonatlicheUpdates_Postfix(mainScript __instance)
        {
            if (__instance == null) return;

            try
            {
                Plugin.Lifecycle?.OnMonthPassed(__instance.month, __instance.year);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[TimeProgressionPatch] Unexpected error during monthly rollover dispatch: {ex}");
            }
        }
    }
}
