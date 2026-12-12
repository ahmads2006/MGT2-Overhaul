using System.Reflection;
using HarmonyLib;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;

namespace MGT2_OverhaulMod.Patches.AIResearch
{
    [HarmonyPatch]
    public static class AIResearchDepartmentDemolitionPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(roomScript), "Demolish", System.Type.EmptyTypes);
        }

        [HarmonyPrefix]
        public static void Prefix(roomScript __instance, out int __state)
        {
            __state = __instance != null ? __instance.myID : -1;
            if (__state >= 0)
                Plugin.AIResearchWork?.EndDepartmentSessions(__state);
        }

        [HarmonyPostfix]
        public static void Postfix(int __state)
        {
            if (__state < 0)
                return;

            AIResearchDepartmentManager manager = Plugin.AIResearchDepartments;
            if (manager == null)
                return;

            try
            {
                if (!AIResearchDepartmentRoomProvider.GetLoadedRooms().Any(room => room.RoomId == __state) &&
                    manager.RemoveDepartment(__state))
                    Plugin.Log?.LogInfo($"[AIResearchDepartments] Removed department identity for demolished room {__state}.");
            }
            catch (System.Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchDepartments] Could not verify demolition of room {__state}; identity was retained: {ex}");
            }
        }
    }
}
