using System;
using HarmonyLib;
using MGT2_OverhaulMod.Core.Persistence;

namespace MGT2_OverhaulMod.Patches.Lifecycle
{
    /// <summary>
    /// Detects when an existing save has been fully deserialized by the vanilla engine.
    /// </summary>
    /// <remarks>
    /// <para><b>Target:</b> <c>savegameScript.Load(int i)</c></para>
    /// <para><b>Verified signature:</b> <c>void Load(int i)</c> — instance, one <c>int</c> parameter
    /// (slot index). No overloads.</para>
    /// <para><b>Hook type: Postfix.</b> All of <c>Load</c>'s work (ES3Reader deserialization, room
    /// and character data restoration) is complete before the Postfix fires. The vanilla save data
    /// is fully in memory. Reading game state is safe.</para>
    /// <para><b>Slot identity:</b> The parameter <c>i</c> is the raw slot index (0 = autosave,
    /// 1+ = manual slots). The <c>isMultiplayer</c> flag is read from <c>savegameScript.mS_</c>
    /// (a private field accessible via Harmony's <c>___fieldName</c> injection convention).
    /// Together they determine whether the prefix is <c>"savegame"</c> or <c>"mp"</c>, matching the
    /// vanilla ES3 file naming: <c>savegame{i}.sav</c> / <c>mp{i}.sav</c> (confirmed via IL string
    /// literals in <c>GetSavegameTitle</c>).</para>
    /// <para><b>Multiplayer saves:</b> <c>savegameScript.mS_</c> is private; Harmony injects its value
    /// as <c>___mS_</c> (3 underscores stripped → field name <c>mS_</c>). <c>mS_.multiplayer</c> is
    /// a public field of type <c>bool</c>.</para>
    /// <para><b>Null safety:</b> <c>___mS_</c> is null-checked before accessing <c>multiplayer</c>
    /// to handle cases where <c>FindScripts</c> has not yet run.</para>
    /// <para><b>Safety:</b> A failed sidecar rehydration is logged but never propagates to the caller.
    /// The vanilla save is always fully loaded regardless of mod behavior.</para>
    /// </remarks>
    [HarmonyPatch(typeof(savegameScript), nameof(savegameScript.Load))]
    public static class SaveLoadPatch
    {
        [HarmonyPrefix]
        public static void Prefix()
        {
            try
            {
                Plugin.AIResearchUI?.CloseForSessionEnd();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[SaveLoadPatch] Could not close AI Research UI before loading: {ex}");
            }
        }

        [HarmonyPostfix]
        public static void Postfix(int i, mainScript ___mS_)
        {
            try
            {
                bool isMultiplayer = ___mS_?.multiplayer ?? false;
                var identity = SaveIdentity.FromSlot(i, isMultiplayer);
                Plugin.Lifecycle?.OnSaveLoaded(identity);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[SaveLoadPatch] Unexpected error during post-load sidecar rehydration for slot {i}: {ex}");
            }
        }
    }
}
