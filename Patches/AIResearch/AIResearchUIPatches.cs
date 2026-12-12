using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using MGT2_OverhaulMod.Systems.AIResearch.UI;

namespace MGT2_OverhaulMod.Patches.AIResearch
{
    [HarmonyPatch]
    public static class AIResearchUIEntryPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(roomButtonScript), "BUTTON_Forschung", new[] { typeof(int) });
        }

        [HarmonyPrefix]
        public static bool Prefix(roomButtonScript __instance, int __0)
        {
            bool blockVanilla = false;
            try
            {
                if (__instance == null)
                    return true;

                roomScript room = AccessTools.Field(typeof(roomButtonScript), "rS_")?.GetValue(__instance) as roomScript;
                if (room == null)
                    return true;

                AIResearchDepartmentManager departments = Plugin.AIResearchDepartments;
                if (departments == null)
                    return true;

                AIResearchUIRoute route = AIResearchUIRouter.Resolve(departments, room.myID, room.typ);
                if (route == AIResearchUIRoute.Vanilla)
                    return true;

                blockVanilla = true;
                if (route == AIResearchUIRoute.BlockedInvalidIdentity)
                {
                    departments.ResolveIdentity(room.myID, room.typ, out _, out string reason);
                    Plugin.Log?.LogError(
                        $"[AIResearchUI] Blocked research UI entry for room {room.myID}: invalid department identity: {reason}");
                    return false;
                }

                GUI_Main guiMain = AccessTools.Field(typeof(roomButtonScript), "guiMain_")?
                    .GetValue(__instance) as GUI_Main;
                AIResearchUIService ui = Plugin.AIResearchUI;
                string error = "The game menu or AI Research UI service is unavailable.";
                if (guiMain == null || ui == null ||
                    !ui.TryOpen(guiMain, room.myID, room.typ, out error))
                {
                    Plugin.Log?.LogError(
                        $"[AIResearchUI] Failed to open AI Research UI for room {room.myID}; vanilla research UI remains blocked. {error}");
                    return false;
                }

                return false;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchUI] Research UI routing failed: {ex}");
                return !blockVanilla;
            }
        }
    }

    [HarmonyPatch]
    public static class AIResearchMenuLifecyclePatches
    {
        [HarmonyPatch(typeof(GUI_Main), "OpenMenu")]
        [HarmonyPrefix]
        public static void OpenMenuPrefix(GUI_Main __instance)
        {
            try
            {
                Plugin.AIResearchUI?.OnExternalMenuOpening(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchUI] Failed to close the panel before another game menu opened: {ex}");
            }
        }

        [HarmonyPatch(typeof(GUI_Main), "CloseMenu")]
        [HarmonyPrefix]
        public static void CloseMenuPrefix(GUI_Main __instance)
        {
            try
            {
                Plugin.AIResearchUI?.OnGameMenuClosing(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchUI] Failed to close the panel with the game menu: {ex}");
            }
        }
    }

    [HarmonyPatch]
    public static class AIResearchDepartmentRoomLifecyclePatches
    {
        private static int _copySourceRoomId = -1;
        private static int _moveSourceRoomId = -1;
        private static int _redesignSourceRoomId = -1;
        private static int[] _roomIdsBeforeCopy;
        private static int[] _roomIdsBeforeMove;

        [HarmonyPatch(typeof(copyRoomScript), "InitCopyRoom", new[] { typeof(roomScript) })]
        [HarmonyPrefix]
        public static void CopyStarted(roomScript script_)
        {
            try
            {
                AIResearchDepartmentManager manager = Plugin.AIResearchDepartments;
                _copySourceRoomId = manager != null && script_ != null && manager.IsAIDepartment(script_.myID)
                    ? script_.myID
                    : -1;
                _roomIdsBeforeCopy = AIResearchDepartmentRoomProvider.GetLoadedRooms()
                    .Select(room => room.RoomId)
                    .ToArray();
            }
            catch (Exception ex)
            {
                _copySourceRoomId = -1;
                _roomIdsBeforeCopy = null;
                Plugin.Log?.LogError($"[AIResearchDepartments] Could not capture room-copy identity context: {ex}");
            }
        }

        [HarmonyPatch(typeof(copyRoomScript), "CreateRoom_CopyRoom")]
        [HarmonyPostfix]
        public static void CopyCompleted()
        {
            try
            {
                AIResearchDepartmentManager manager = Plugin.AIResearchDepartments;
                if (manager == null || _copySourceRoomId < 0 || _roomIdsBeforeCopy == null)
                    return;

                var previousIds = new System.Collections.Generic.HashSet<int>(_roomIdsBeforeCopy);
                DepartmentRoomSnapshot[] created = AIResearchDepartmentRoomProvider.GetLoadedRooms()
                    .Where(room => room.PhysicalRoomType == AIResearchDepartmentManager.ResearchRoomPhysicalType &&
                        !previousIds.Contains(room.RoomId))
                    .ToArray();
                if (created.Length == 1 &&
                    manager.RegisterCopiedDepartment(
                        _copySourceRoomId,
                        created[0].RoomId,
                        created[0].PhysicalRoomType))
                {
                    Plugin.Log?.LogInfo(
                        $"[AIResearchDepartments] Registered copied department {created[0].RoomId}; selection starts empty.");
                }
                else
                {
                    Plugin.Log?.LogWarning("[AIResearchDepartments] Room copy was ambiguous; no copied identity was registered.");
                }
            }

            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchDepartments] Could not register copied department identity: {ex}");
            }
            finally
            {
                _copySourceRoomId = -1;
                _roomIdsBeforeCopy = null;
            }
        }

        [HarmonyPatch(typeof(copyRoomScript), "CreateRoom_CopyRoom")]
        [HarmonyFinalizer]
        public static Exception CopyFinalizer(Exception __exception)
        {
            if (__exception != null)
            {
                _copySourceRoomId = -1;
                _roomIdsBeforeCopy = null;
            }
            return __exception;
        }

        [HarmonyPatch(typeof(copyRoomScript), "InitMoveRoom", new[] { typeof(roomScript) })]
        [HarmonyPrefix]
        public static void MoveStarted(roomScript script_)
        {
            try
            {
                AIResearchDepartmentManager manager = Plugin.AIResearchDepartments;
                _moveSourceRoomId = manager != null && script_ != null && manager.BeginMove(script_.myID)
                    ? script_.myID
                    : -1;
                _roomIdsBeforeMove = AIResearchDepartmentRoomProvider.GetLoadedRooms()
                    .Select(room => room.RoomId)
                    .ToArray();
            }
            catch (Exception ex)
            {
                if (_moveSourceRoomId >= 0)
                    Plugin.AIResearchDepartments?.AbandonMoveTracking(_moveSourceRoomId);
                _moveSourceRoomId = -1;
                _roomIdsBeforeMove = null;
                Plugin.Log?.LogError($"[AIResearchDepartments] Could not capture room-move identity context: {ex}");
            }
        }

        [HarmonyPatch(typeof(copyRoomScript), "CreateRoom_MoveRoom")]
        [HarmonyPostfix]
        public static void MoveCompleted()
        {
            CompleteMove();
        }

        [HarmonyPatch(typeof(copyRoomScript), "CreateRoom_MoveRoom")]
        [HarmonyFinalizer]
        public static Exception MoveFinalizer(Exception __exception)
        {
            if (__exception != null)
                CompleteMove();
            return __exception;
        }

        [HarmonyPatch(typeof(copyRoomScript), "Close")]
        [HarmonyPostfix]
        public static void RoomCopyMoveClosed()
        {
            if (_moveSourceRoomId >= 0)
                CompleteMove();
            else
            {
                _copySourceRoomId = -1;
                _roomIdsBeforeCopy = null;
            }
        }

        [HarmonyPatch(typeof(roomButtonScript), "BUTTON_RedesignRoom")]
        [HarmonyPrefix]
        public static void RedesignStarted(roomButtonScript __instance)
        {
            try
            {
                AIResearchDepartmentManager manager = Plugin.AIResearchDepartments;
                roomScript room = AccessTools.Field(typeof(roomButtonScript), "rS_")?
                    .GetValue(__instance) as roomScript;
                _redesignSourceRoomId = manager != null && room != null && manager.IsAIDepartment(room.myID)
                    ? room.myID
                    : -1;
                if (_redesignSourceRoomId >= 0 &&
                    !manager.BeginRedesign(
                        _redesignSourceRoomId,
                        AIResearchDepartmentRoomProvider.GetLoadedRooms()))
                    _redesignSourceRoomId = -1;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchDepartments] Could not track department redesign: {ex}");
                _redesignSourceRoomId = -1;
            }
        }

        [HarmonyPatch(typeof(buildRoomScript), "CreateRoom", new[] { typeof(int), typeof(int) })]
        [HarmonyPostfix]
        public static void RedesignCompleted(int __0, int __1)
        {
            CompleteRedesign(__0, __1);
        }

        [HarmonyPatch(typeof(buildRoomScript), "CreateRoom", new[] { typeof(int), typeof(int) })]
        [HarmonyFinalizer]
        public static Exception RedesignFinalizer(Exception __exception, int __0, int __1)
        {
            if (__exception != null)
                CompleteRedesign(__0, __1);
            return __exception;
        }

        [HarmonyPatch(typeof(Menu_BuildRoom), "Close_DesignRoom")]
        [HarmonyPostfix]
        public static void RedesignMenuClosed()
        {
            AIResearchDepartmentManager manager = Plugin.AIResearchDepartments;
            if (manager == null || !manager.HasPendingRedesign)
                return;
            try
            {
                manager.CancelPendingRedesign(AIResearchDepartmentRoomProvider.GetLoadedRooms());
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchDepartments] Could not reconcile department redesign cancellation: {ex}");
                manager.AbandonPendingRedesign();
            }
            finally
            {
                _redesignSourceRoomId = -1;
            }
        }

        private static void CompleteMove()
        {
            int sourceRoomId = _moveSourceRoomId;
            try
            {
                AIResearchDepartmentManager manager = Plugin.AIResearchDepartments;
                if (manager == null || sourceRoomId < 0 || _roomIdsBeforeMove == null)
                    return;

                DepartmentRoomSnapshot[] currentRooms = AIResearchDepartmentRoomProvider.GetLoadedRooms().ToArray();
                if (currentRooms.Any(room => room.RoomId == sourceRoomId))
                {
                    manager.CompleteMove(
                        sourceRoomId,
                        sourceRoomId,
                        AIResearchDepartmentManager.ResearchRoomPhysicalType);
                }
                else
                {
                    var previousIds = new System.Collections.Generic.HashSet<int>(_roomIdsBeforeMove);
                    DepartmentRoomSnapshot[] replacements = currentRooms
                        .Where(room => room.PhysicalRoomType == AIResearchDepartmentManager.ResearchRoomPhysicalType &&
                            !previousIds.Contains(room.RoomId))
                        .ToArray();
                    if (replacements.Length == 1)
                        manager.CompleteMove(sourceRoomId, replacements[0].RoomId, replacements[0].PhysicalRoomType);
                    else
                        manager.CompleteMove(sourceRoomId, null, 0);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchDepartments] Could not reconcile moved department identity: {ex}");
                if (sourceRoomId >= 0)
                    Plugin.AIResearchDepartments?.AbandonMoveTracking(sourceRoomId);
            }
            finally
            {
                _moveSourceRoomId = -1;
                _roomIdsBeforeMove = null;
            }
        }

        private static void CompleteRedesign(int physicalRoomType, int replacementRoomId)
        {
            int sourceRoomId = _redesignSourceRoomId;
            try
            {
                AIResearchDepartmentManager manager = Plugin.AIResearchDepartments;
                if (manager == null || sourceRoomId < 0 || !manager.HasPendingRedesign)
                    return;

                bool retained = manager.CompleteRedesign(
                    replacementRoomId,
                    physicalRoomType,
                    AIResearchDepartmentRoomProvider.GetLoadedRooms());
                if (!retained)
                    Plugin.Log?.LogWarning(
                        $"[AIResearchDepartments] Redesign did not preserve department identity for room {sourceRoomId}.");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchDepartments] Could not reconcile redesigned department identity: {ex}");
                try
                {
                    Plugin.AIResearchDepartments?.CancelPendingRedesign(
                        AIResearchDepartmentRoomProvider.GetLoadedRooms());
                }
                catch (Exception cleanupException)
                {
                    Plugin.Log?.LogError($"[AIResearchDepartments] Redesign cleanup failed: {cleanupException}");
                    Plugin.AIResearchDepartments?.AbandonPendingRedesign();
                }
            }
            finally
            {
                _redesignSourceRoomId = -1;
            }
        }
    }
}
