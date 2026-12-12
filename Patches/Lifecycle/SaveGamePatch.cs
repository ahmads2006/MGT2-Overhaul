using System;
using HarmonyLib;
using MGT2_OverhaulMod.Core.Persistence;

namespace MGT2_OverhaulMod.Patches.Lifecycle
{
    /// <summary>
    /// Detects when the vanilla engine has completed writing a save file to disk.
    /// </summary>
    /// <remarks>
    /// <para><b>Target:</b> <c>savegameScript.Save(int i)</c></para>
    /// <para><b>Verified signature:</b> <c>void Save(int i)</c> — instance, one <c>int</c> slot-index
    /// parameter. No overloads. Also covers <c>mainScript.Autosave()</c> which calls
    /// <c>savegameScript.Save</c> internally (confirmed via IL: <c>Autosave</c> → <c>Save(int)</c>).</para>
    /// <para><b>Hook type: Postfix.</b></para>
    /// <para><b>Rationale for Postfix over Prefix:</b> The sidecar must be written <i>after</i> the
    /// vanilla <c>.sav</c> file has been successfully written and the ES3Writer has flushed. Using a
    /// Postfix guarantees that a failed mod sidecar write can never interfere with the vanilla save.
    /// The trade-off is a small window where a process crash between vanilla save completion and
    /// sidecar write leaves the sidecar one save behind — this is acceptable since sidecar data is
    /// supplemental and the next save will update it.</para>
    /// <para><b>Slot identity:</b> The <c>i</c> parameter is the slot index. Combined with the
    /// <c>multiplayer</c> flag from <c>mS_</c>, it maps to <c>savegame{i}.sav</c> or <c>mp{i}.sav</c>.</para>
    /// <para><b>Multiplayer saves:</b> This patch covers both single-player <c>Save(int)</c> and the
    /// multiplayer flow because <c>SaveMultiplayer(int)</c> is a separate method. A separate patch
    /// for <c>SaveMultiplayer</c> is included below.</para>
    /// <para><b>Safety:</b> A failed sidecar write is logged. The exception is never re-thrown to the
    /// vanilla caller. The vanilla save result is never altered.</para>
    /// </remarks>
    [HarmonyPatch(typeof(savegameScript), nameof(savegameScript.Save))]
    public static class SaveGamePatch
    {
        [HarmonyPostfix]
        public static void Postfix(int i, mainScript ___mS_)
        {
            try
            {
                bool isMultiplayer = ___mS_?.multiplayer ?? false;
                var identity = SaveIdentity.FromSlot(i, isMultiplayer);
                Plugin.Lifecycle?.OnGameSaved(identity);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[SaveGamePatch] Unexpected error persisting sidecar for slot {i}: {ex}");
            }
        }
    }

    /// <summary>
    /// Detects when the vanilla engine has completed writing a multiplayer save file.
    /// </summary>
    /// <remarks>
    /// <para><b>Target:</b> <c>savegameScript.SaveMultiplayer(int i)</c></para>
    /// <para><b>Verified signature:</b> <c>void SaveMultiplayer(int i)</c> — instance, one <c>int</c>
    /// slot-index parameter. This is a separate method from <c>Save(int)</c> used in multiplayer sessions.</para>
    /// <para><b>Hook type: Postfix.</b> Same rationale as <see cref="SaveGamePatch"/>.</para>
    /// <para><c>isMultiplayer</c> is always <c>true</c> for this method — no field injection needed.</para>
    /// </remarks>
    [HarmonyPatch(typeof(savegameScript), nameof(savegameScript.SaveMultiplayer))]
    public static class SaveMultiplayerPatch
    {
        [HarmonyPostfix]
        public static void Postfix(int i)
        {
            try
            {
                var identity = SaveIdentity.FromSlot(i, isMultiplayer: true);
                Plugin.Lifecycle?.OnGameSaved(identity);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[SaveMultiplayerPatch] Unexpected error persisting sidecar for multiplayer slot {i}: {ex}");
            }
        }
    }
}
