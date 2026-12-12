using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using UnityEngine;
using UnityEngine.UI;

namespace MGT2_RoomDiagnosticProbe
{
    [BepInPlugin(PluginGuid, "MGT2 Room Diagnostic Probe", "0.1.0")]
    [BepInProcess("Mad Games Tycoon 2.exe")]
    public sealed class RoomDiagnosticProbePlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.ahmad.mgt2.roomdiagnosticprobe";

        private static ManualLogSource ProbeLog;
        private static ConfigEntry<bool> ProbeEnabled;
        private static ConfigEntry<bool> RoomTypeMenuDiagnosticsEnabled;
        private static ConfigEntry<bool> AIDepartmentPrototypeEnabled;
        private Harmony _harmony;

        internal static bool IsEnabled => ProbeEnabled != null && ProbeEnabled.Value;
        internal static bool IsRoomTypeMenuDiagnosticsEnabled =>
            RoomTypeMenuDiagnosticsEnabled != null && RoomTypeMenuDiagnosticsEnabled.Value;
        internal static bool IsAIDepartmentPrototypeEnabled =>
            AIDepartmentPrototypeEnabled != null && AIDepartmentPrototypeEnabled.Value;
        internal static ManualLogSource ProbeLogger => ProbeLog;

        private void Awake()
        {
            ProbeLog = Logger;
            ProbeEnabled = Config.Bind(
                "RoomDiagnosticProbe",
                "Enabled",
                true,
                "Enable read-only room diagnostics. Disable to silence the probe.");
            RoomTypeMenuDiagnosticsEnabled = Config.Bind(
                "RoomDiagnosticProbe",
                "LogRoomTypeMenuHierarchy",
                true,
                "Log the room-type dropdown hierarchy when it is opened.");
            AIDepartmentPrototypeEnabled = Config.Bind(
                "RoomDiagnosticProbe",
                "EnableAIDepartmentBuildPrototype",
                false,
                "Add the temporary AI Research Department room-build option.");

            _harmony = new Harmony(PluginGuid);
            RoomPatchRegistry.Install(_harmony);
            Logger.LogInfo(IsAIDepartmentPrototypeEnabled
                ? "Room diagnostic probe loaded with the temporary AI department build prototype enabled."
                : "Room diagnostic probe loaded; the temporary AI department build prototype is disabled.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }

    internal static class Probe
    {
        private static readonly HashSet<string> OnceKeys = new HashSet<string>(StringComparer.Ordinal);
        private static readonly object OnceLock = new object();

        internal static void Observe(string method, Action action)
        {
            if (!RoomDiagnosticProbePlugin.IsEnabled)
                return;

            try
            {
                action();
            }
            catch (Exception ex)
            {
                RoomDiagnosticProbePlugin.ProbeLogger?.LogError($"[RoomProbe] {method} observation failed: {ex}");
            }
        }

        internal static void Log(string message)
        {
            if (RoomDiagnosticProbePlugin.IsEnabled)
                RoomDiagnosticProbePlugin.ProbeLogger?.LogInfo("[RoomProbe] " + message);
        }

        internal static void LogOnce(string key, string message)
        {
            if (!RoomDiagnosticProbePlugin.IsEnabled)
                return;

            lock (OnceLock)
            {
                if (OnceKeys.Add(key))
                    RoomDiagnosticProbePlugin.ProbeLogger?.LogInfo("[RoomProbe] " + message);
            }
        }

        internal static void Warn(string message)
        {
            RoomDiagnosticProbePlugin.ProbeLogger?.LogWarning("[RoomProbe] " + message);
        }

        internal static T Field<T>(object instance, string name, T fallback = default(T))
        {
            if (instance == null)
                return fallback;

            FieldInfo field = AccessTools.Field(instance.GetType(), name);
            if (field == null)
                return fallback;

            object value = field.GetValue(instance);
            return value is T typed ? typed : fallback;
        }

        internal static string ObjectName(UnityEngine.Object value)
        {
            return value == null ? "<null>" : value.name;
        }

        internal static void LogRoom(string eventName, roomScript room)
        {
            if (room == null)
            {
                Log($"{eventName}: room=<null>");
                return;
            }

            Log($"{eventName}: roomId={room.myID}, type={room.typ}, name='{room.myName}', " +
                $"gameObject='{ObjectName(room.gameObject)}', employees={room.GetMitarbeiter()}, " +
                $"workstations={room.GetArbeitsplaetze()}");
        }

        internal static void LogRooms(string eventName)
        {
            GameObject[] roomObjects = GameObject.FindGameObjectsWithTag("Room");
            if (roomObjects == null)
            {
                Log($"{eventName}: room collection=<null>");
                return;
            }

            Log($"{eventName}: roomCount={roomObjects.Length}");
            foreach (GameObject gameObject in roomObjects)
            {
                if (gameObject == null)
                    continue;

                roomScript room = gameObject.GetComponent<roomScript>();
                if (room != null)
                    LogRoom(eventName, room);
            }
        }

        internal static void LogHierarchy(Transform root, int depth, int maxDepth, int maxNodes, ref int count)
        {
            if (root == null || count >= maxNodes)
                return;

            count++;
            Log($"BuildMenuHierarchy: depth={depth}, object='{root.name}', active={root.gameObject.activeSelf}");
            if (depth >= maxDepth)
                return;

            for (int i = 0; i < root.childCount && count < maxNodes; i++)
                LogHierarchy(root.GetChild(i), depth + 1, maxDepth, maxNodes, ref count);
        }

        internal static void LogRoomTypeMenuHierarchy(GameObject root)
        {
            if (root == null)
            {
                Log("RoomTypeMenuHierarchy: root=<null>");
                return;
            }

            Log($"RoomTypeMenuHierarchy: root='{root.name}', activeSelf={root.activeSelf}, " +
                $"activeInHierarchy={root.activeInHierarchy}, parent='{ObjectName(root.transform.parent)}'");

            int count = 0;
            LogRoomTypeMenuNode(root.transform, 0, 10, 300, ref count);
            Log($"RoomTypeMenuHierarchy: capturedNodes={count}");
        }

        private static void LogRoomTypeMenuNode(
            Transform node,
            int depth,
            int maxDepth,
            int maxNodes,
            ref int count)
        {
            if (node == null || count >= maxNodes)
                return;

            count++;
            GameObject gameObject = node.gameObject;
            RectTransform rect = node as RectTransform;
            string rectInfo = rect == null
                ? string.Empty
                : $", anchoredPosition=({rect.anchoredPosition.x:0.##},{rect.anchoredPosition.y:0.##}), " +
                  $"size=({rect.rect.width:0.##},{rect.rect.height:0.##})";
            string parentName = node.parent == null ? "<none>" : node.parent.name;
            string components = string.Join(", ", gameObject.GetComponents<Component>()
                .Where(component => component != null)
                .Select(component => component.GetType().FullName)
                .ToArray());
            string label = gameObject.GetComponent<Text>()?.text;
            if (string.IsNullOrWhiteSpace(label))
                label = gameObject.GetComponent<TextMesh>()?.text;
            label = string.IsNullOrWhiteSpace(label)
                ? string.Empty
                : $", label='{label.Replace("\r", " ").Replace("\n", " ").Trim()}'";

            Log($"RoomTypeMenuNode: depth={depth}, name='{gameObject.name}', parent='{parentName}', " +
                $"activeSelf={gameObject.activeSelf}, activeInHierarchy={gameObject.activeInHierarchy}, " +
                $"children={node.childCount}{rectInfo}{label}, components=[{components}]");

            Button button = gameObject.GetComponent<Button>();
            if (button != null)
                LogButtonListeners(gameObject, button);

            if (depth >= maxDepth)
                return;

            for (int i = 0; i < node.childCount && count < maxNodes; i++)
                LogRoomTypeMenuNode(node.GetChild(i), depth + 1, maxDepth, maxNodes, ref count);
        }

        private static void LogButtonListeners(GameObject gameObject, Button button)
        {
            int listenerCount = button.onClick.GetPersistentEventCount();
            Log($"RoomTypeMenuButton: object='{gameObject.name}', interactable={button.interactable}, " +
                $"persistentListeners={listenerCount}, runtimeListeners=not exposed by UnityEvent API");

            for (int i = 0; i < listenerCount; i++)
            {
                UnityEngine.Object target = button.onClick.GetPersistentTarget(i);
                Log($"RoomTypeMenuListener: object='{gameObject.name}', index={i}, " +
                    $"target='{ObjectName(target)}', targetType='{target?.GetType().FullName ?? "<null>"}', " +
                    $"method='{button.onClick.GetPersistentMethodName(i)}'");
            }
        }
    }

    internal static class RoomPatchRegistry
    {
        private sealed class PatchTarget
        {
            internal readonly Type DeclaringType;
            internal readonly string Name;
            internal readonly string[] ParameterSignatures;
            internal readonly Type ReturnType;
            internal readonly Type PatchType;
            internal readonly string Prefix;
            internal readonly string Postfix;

            internal PatchTarget(
                Type declaringType,
                string name,
                Type returnType,
                string[] parameterSignatures,
                Type patchType,
                string prefix = null,
                string postfix = null)
            {
                DeclaringType = declaringType;
                Name = name;
                ParameterSignatures = parameterSignatures;
                ReturnType = returnType;
                PatchType = patchType;
                Prefix = prefix;
                Postfix = postfix;
            }
        }

        private static readonly PatchTarget[] Targets =
        {
            new PatchTarget(typeof(GUI_MainButtons), "BUTTON_BuildRoom", typeof(void),
                Signatures(), typeof(RoomTypeMenuOpenedPatch), postfix: "Postfix"),
            new PatchTarget(typeof(GUI_Main), "DROPDOWN_BuildRoom", typeof(void),
                Signatures(typeof(int)), typeof(BuildMenuOpenedPatch),
                prefix: "Prefix", postfix: "Postfix"),
            new PatchTarget(typeof(Menu_BuildRoom), "BUTTON_SelectRoom", typeof(void),
                Signatures(typeof(int)), typeof(RoomSelectionPatch), postfix: "Postfix"),
            new PatchTarget(typeof(Menu_BuildRoom), "Close_DesignRoom", typeof(void),
                Signatures(), typeof(RoomDesignClosedPatch), prefix: "Prefix"),
            new PatchTarget(typeof(GUI_MainButtons), "CloseRoomMenuWithClick", typeof(void),
                Signatures(), typeof(RoomMenuClosedPatch), postfix: "Postfix"),
            new PatchTarget(typeof(Menu_BuildRoom), "BUTTON_AcceptRoomDesign", typeof(void),
                Signatures(), typeof(RoomBuildAcceptedPatch), prefix: "Prefix"),
            new PatchTarget(typeof(buildRoomScript), "CreateRoom", typeof(void),
                Signatures(typeof(int), typeof(int)), typeof(RoomConstructionPatch),
                prefix: "Prefix", postfix: "Postfix"),
            new PatchTarget(typeof(roomScript), "Start", typeof(void),
                Signatures(), typeof(RoomInitializedPatch), postfix: "Postfix"),
            new PatchTarget(typeof(objectScript), "IsCorrectRoomForThisObject", typeof(bool),
                Signatures(typeof(Vector3)), typeof(FurnitureCompatibilityPatch), postfix: "Postfix"),
            new PatchTarget(typeof(roomScript), "UpdateListInventar", typeof(void),
                Signatures(), typeof(WorkstationCapacityPatch), postfix: "Postfix"),
            new PatchTarget(typeof(characterScript), "UpdateMyRoom", typeof(void),
                Signatures(), typeof(EmployeeRoomAssignmentPatch), postfix: "Postfix"),
            new PatchTarget(typeof(characterScript), "UpdateWork", typeof(void),
                Signatures(), typeof(EmployeeWorkRoomPatch), postfix: "Postfix"),
            new PatchTarget(typeof(characterScript), "WORK_Forschung", typeof(bool),
                Signatures(typeof(roomScript)), typeof(VanillaResearchWorkPatch), prefix: "Prefix"),
            new PatchTarget(typeof(savegameScript), "SaveRooms", typeof(void),
                new[] { "ES3Writer, Assembly-CSharp-firstpass" }, typeof(RoomsSavedPatch), postfix: "Postfix"),
            new PatchTarget(typeof(savegameScript), "LoadRooms", typeof(void),
                new[] { "ES3Reader, Assembly-CSharp-firstpass", TypeSignature(typeof(string)) },
                typeof(RoomsLoadedPatch), postfix: "Postfix"),
            new PatchTarget(typeof(copyRoomScript), "InitCopyRoom", typeof(void),
                Signatures(typeof(roomScript)), typeof(RoomCopyStartedPatch), prefix: "Prefix"),
            new PatchTarget(typeof(copyRoomScript), "InitMoveRoom", typeof(void),
                Signatures(typeof(roomScript)), typeof(RoomMoveStartedPatch), prefix: "Prefix"),
            new PatchTarget(typeof(copyRoomScript), "CreateRoom_CopyRoom", typeof(void),
                Signatures(), typeof(RoomCopiedPatch), postfix: "Postfix"),
            new PatchTarget(typeof(copyRoomScript), "CreateRoom_MoveRoom", typeof(void),
                Signatures(), typeof(RoomMovedPatch), postfix: "Postfix"),
            new PatchTarget(typeof(roomButtonScript), "BUTTON_RedesignRoom", typeof(void),
                Signatures(), typeof(RoomRedesignPatch), prefix: "Prefix"),
            new PatchTarget(typeof(roomButtonScript), "BUTTON_DemolishRoom", typeof(void),
                Signatures(), typeof(RoomDemolitionStartedPatch), prefix: "Prefix"),
            new PatchTarget(typeof(roomScript), "OnDestroy", typeof(void),
                Signatures(), typeof(RoomDestroyedPatch), prefix: "Prefix")
        };

        private static readonly MethodInfo FinalizerMethod =
            typeof(RoomMethodExceptionPatch).GetMethod(
                "Finalizer",
                BindingFlags.NonPublic | BindingFlags.Static);

        private static string[] Signatures(params Type[] parameterTypes)
        {
            return parameterTypes.Select(TypeSignature).ToArray();
        }

        private static string TypeSignature(Type type)
        {
            return $"{type.FullName}, {type.Assembly.GetName().Name}";
        }

        internal static void Install(Harmony harmony)
        {
            int resolved = 0;
            int skipped = 0;
            int failed = 0;

            foreach (PatchTarget target in Targets)
            {
                string targetName = $"{target.DeclaringType.Name}.{target.Name}";
                try
                {
                    MethodInfo[] matches = target.DeclaringType.GetMethods(
                            BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
                            BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                        .Where(method =>
                            method.Name == target.Name &&
                            method.GetParameters().Select(parameter => TypeSignature(parameter.ParameterType))
                                .SequenceEqual(target.ParameterSignatures, StringComparer.Ordinal))
                        .ToArray();

                    if (matches.Length != 1)
                    {
                        skipped++;
                        string reason = matches.Length == 0
                            ? "exact method signature not found"
                            : "exact method signature is ambiguous";
                        Probe.Warn($"Skipped {targetName}: {reason}.");
                        continue;
                    }

                    MethodInfo original = matches[0];
                    if (original.ReturnType != target.ReturnType)
                    {
                        skipped++;
                        Probe.Warn($"Skipped {targetName}: return type mismatch (expected {target.ReturnType.Name}, found {original.ReturnType.Name}).");
                        continue;
                    }

                    MethodInfo prefix = FindPatchMethod(target.PatchType, target.Prefix);
                    MethodInfo postfix = FindPatchMethod(target.PatchType, target.Postfix);
                    if (FinalizerMethod == null)
                        throw new MissingMethodException(typeof(RoomMethodExceptionPatch).FullName, "Finalizer");

                    harmony.Patch(
                        original,
                        prefix == null ? null : new HarmonyMethod(prefix),
                        postfix == null ? null : new HarmonyMethod(postfix),
                        null,
                        new HarmonyMethod(FinalizerMethod),
                        null);
                    resolved++;
                }
                catch (Exception ex)
                {
                    failed++;
                    Probe.Warn($"Failed {targetName}: {ex.GetType().Name}: {ex.Message}");
                }
            }

            RoomDiagnosticProbePlugin.ProbeLogger?.LogInfo(
                $"[RoomProbe] Patch startup summary: resolved={resolved}, skipped={skipped}, failed={failed}, total={Targets.Length}.");
        }

        private static MethodInfo FindPatchMethod(Type patchType, string name)
        {
            if (name == null)
                return null;

            MethodInfo[] matches = patchType.GetMethods(
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Where(method => method.Name == name)
                .ToArray();
            if (matches.Length != 1)
                throw new MissingMethodException(
                    patchType.FullName,
                    matches.Length == 0 ? name : $"{name} (ambiguous)");
            return matches[0];
        }
    }

    internal static class RoomMethodExceptionPatch
    {
        private static Exception Finalizer(MethodBase __originalMethod, Exception __exception)
        {
            if (__exception != null)
            {
                AIDepartmentPrototype.OnMethodException(__originalMethod);
                Probe.Observe("room method finalizer", () =>
                    Probe.Log($"VanillaMethodException: method={__originalMethod?.DeclaringType?.Name}.{__originalMethod?.Name}, " +
                        $"exception={__exception.GetType().Name}: {__exception.Message}"));
            }

            return __exception;
        }
    }

    internal static class BuildMenuOpenedPatch
    {
        private static void Prefix(int i)
        {
            AIDepartmentPrototype.OnVanillaRoomTypeCallback();
            Probe.Observe("GUI_Main.DROPDOWN_BuildRoom prefix", () =>
                Probe.Log($"RoomTypeCallbackArgument: method=GUI_Main.DROPDOWN_BuildRoom, argument={i}"));
        }

        private static void Postfix(GUI_Main __instance, int i)
        {
            Probe.Observe(nameof(GUI_Main.DROPDOWN_BuildRoom), () =>
            {
                Probe.Log($"BuildMenuOpened: menuArgument={i}");
                GameObject[] objects = Probe.Field(__instance, "uiObjects", Array.Empty<GameObject>());
                if (objects.Length <= 19 || objects[19] == null)
                {
                    Probe.Log("BuildMenuHierarchy: build-menu object uiObjects[19] unavailable");
                    return;
                }

                Menu_BuildRoom menu = objects[19].GetComponent<Menu_BuildRoom>();
                if (menu == null)
                {
                    Probe.Log($"BuildMenuHierarchy: component missing on '{objects[19].name}'");
                    return;
                }

                GameObject[] menuObjects = Probe.Field(menu, "uiObjects", Array.Empty<GameObject>());
                int count = 0;
                Probe.Log($"BuildMenuHierarchy: roomType={Probe.Field<int>(menu, "roomTyp")}, uiObjectCount={menuObjects.Length}");
                Probe.LogHierarchy(objects[19].transform, 0, 4, 80, ref count);
            });
        }
    }

    internal static class RoomTypeMenuOpenedPatch
    {
        private static void Postfix(GUI_MainButtons __instance)
        {
            Probe.Observe(nameof(GUI_MainButtons.BUTTON_BuildRoom), () =>
            {
                GameObject[] objects = Probe.Field(__instance, "uiObjects", Array.Empty<GameObject>());
                if (objects.Length <= 4 || objects[4] == null)
                {
                    Probe.Log("RoomTypeMenuHierarchy: GUI_MainButtons.uiObjects[4] unavailable");
                    return;
                }

                GameObject root = objects[4];
                if (!root.activeSelf)
                    return;

                AIDepartmentPrototype.EnsureOption(root);
                if (RoomDiagnosticProbePlugin.IsRoomTypeMenuDiagnosticsEnabled)
                    Probe.LogRoomTypeMenuHierarchy(root);
            });
        }
    }

    internal static class RoomSelectionPatch
    {
        private static void Postfix(Menu_BuildRoom __instance, int i)
        {
            AIDepartmentPrototype.OnVanillaRoomTypeSelected(
                i,
                Probe.Field<int>(__instance, "roomTyp"));
            Probe.Observe(nameof(Menu_BuildRoom.BUTTON_SelectRoom), () =>
                Probe.Log($"RoomSelected: argumentType={i}, selectedType={Probe.Field<int>(__instance, "roomTyp")}"));
        }
    }

    internal static class RoomDesignClosedPatch
    {
        private static void Prefix()
        {
            AIDepartmentPrototype.OnDesignMenuClosed();
        }
    }

    internal static class RoomMenuClosedPatch
    {
        private static void Postfix(GUI_MainButtons __instance)
        {
            AIDepartmentPrototype.OnRoomMenuCloseCheck(__instance);
        }
    }

    internal static class RoomBuildAcceptedPatch
    {
        private static void Prefix(Menu_BuildRoom __instance)
        {
            Probe.Observe(nameof(Menu_BuildRoom.BUTTON_AcceptRoomDesign), () =>
            {
                object builder = Probe.Field<object>(__instance, "buildRoomScript_");
                Probe.Log($"RoomBuildAccepted: selectedType={Probe.Field<int>(__instance, "roomTyp")}, " +
                    $"replaceRoomId={Probe.Field(builder, "replaceRoomID", -1)}, " +
                    $"roomPrefab='{Probe.ObjectName(Probe.Field<GameObject>(builder, "roomMainObject"))}'");
            });
        }
    }

    internal static class RoomConstructionPatch
    {
        private static void Prefix(buildRoomScript __instance, int typ_, int price)
        {
            AIDepartmentPrototype.OnCreateRoomPrefix(__instance, typ_);
            Probe.Observe(nameof(buildRoomScript.CreateRoom), () =>
                Probe.Log($"RoomConstructionPrefix: type={typ_}, price={price}, " +
                    $"prefab='{Probe.ObjectName(Probe.Field<GameObject>(__instance, "roomMainObject"))}', " +
                    $"replaceRoomId={Probe.Field(__instance, "replaceRoomID", -1)}"));
        }

        private static void Postfix(buildRoomScript __instance, int typ_)
        {
            AIDepartmentPrototype.OnCreateRoomPostfix(
                typ_,
                Probe.Field(__instance, "replaceRoomID", -1));
            Probe.Observe(nameof(buildRoomScript.CreateRoom), () => Probe.LogRooms($"RoomConstructionPostfix(type={typ_})"));
        }
    }

    internal static class RoomInitializedPatch
    {
        private static void Postfix(roomScript __instance)
        {
            Probe.Observe("roomScript.Start", () =>
            {
                WorkstationCapacityPatch.Reset(__instance);
                Probe.LogRoom("RoomInitialized", __instance);
            });
        }
    }

    internal static class FurnitureCompatibilityPatch
    {
        private static void Postfix(objectScript __instance, Vector3 pos, bool __result)
        {
            Probe.Observe("objectScript.IsCorrectRoomForThisObject", () =>
            {
                mapScript map = Probe.Field<mapScript>(__instance, "mapS_");
                roomScript room = null;
                if (map != null && map.mapRoomID != null && map.mapRoomScript != null)
                {
                    int x = Mathf.RoundToInt(pos.x);
                    int z = Mathf.RoundToInt(pos.z);
                    if (x >= 0 && z >= 0 && x < map.mapRoomID.GetLength(0) && z < map.mapRoomID.GetLength(1))
                        room = map.mapRoomScript[x, z];
                }

                int roomId = room == null ? -1 : room.myID;
                int roomType = room == null ? -1 : room.typ;
                int objectId = Probe.Field(__instance, "myID", -1);
                Probe.LogOnce(
                    $"furniture:{objectId}:{roomId}:{roomType}:{__result}",
                    $"FurnitureCompatibility: objectId={objectId}, object='{Probe.ObjectName(__instance.gameObject)}', " +
                    $"position=({pos.x:0.##},{pos.y:0.##},{pos.z:0.##}), allowed={__result}, " +
                    $"roomId={roomId}, roomType={roomType}");
            });
        }
    }

    internal static class WorkstationCapacityPatch
    {
        private static readonly object CapacityLock = new object();
        private static readonly Dictionary<string, int> LastCapacityByRoom =
            new Dictionary<string, int>(StringComparer.Ordinal);

        private static void Postfix(roomScript __instance)
        {
            Probe.Observe(nameof(roomScript.UpdateListInventar), () => LogCapacityIfChanged(__instance));
        }

        internal static void Reset(roomScript room)
        {
            if (room == null)
                return;

            string key = GetRoomKey(room);
            lock (CapacityLock)
                LastCapacityByRoom.Remove(key);
        }

        private static void LogCapacityIfChanged(roomScript room)
        {
            if (room == null)
                return;

            int capacity = room.GetArbeitsplaetze();
            string key = GetRoomKey(room);
            lock (CapacityLock)
            {
                if (LastCapacityByRoom.TryGetValue(key, out int previousCapacity) &&
                    previousCapacity == capacity)
                    return;

                LastCapacityByRoom[key] = capacity;
            }

            Probe.Log($"WorkstationCapacityUpdated: roomId={room.myID}, type={room.typ}, " +
                $"name='{room.myName}', gameObject='{Probe.ObjectName(room.gameObject)}', " +
                $"employees={room.GetMitarbeiter()}, workstations={capacity}");
        }

        private static string GetRoomKey(roomScript room)
        {
            return $"{room.myID}:{room.typ}";
        }
    }

    internal static class EmployeeRoomAssignmentPatch
    {
        private static void Postfix(characterScript __instance)
        {
            Probe.Observe("characterScript.UpdateMyRoom", () =>
            {
                roomScript room = Probe.Field<roomScript>(__instance, "roomS_");
                int employeeId = Probe.Field(__instance, "myID", -1);
                int roomId = Probe.Field(__instance, "roomID", -1);
                Probe.LogOnce(
                    $"assignment:{employeeId}:{roomId}:{(room == null ? -1 : room.typ)}",
                    $"EmployeeRoomAssignment: employeeId={employeeId}, roomId={roomId}, " +
                    $"resolvedRoomId={(room == null ? -1 : room.myID)}, roomType={(room == null ? -1 : room.typ)}");
            });
        }
    }

    internal static class EmployeeWorkRoomPatch
    {
        private static void Postfix(characterScript __instance)
        {
            Probe.Observe("characterScript.UpdateWork", () =>
            {
                roomScript room = Probe.Field<roomScript>(__instance, "roomS_");
                if (room == null)
                    return;

                int employeeId = Probe.Field(__instance, "myID", -1);
                Probe.LogOnce(
                    $"work:{employeeId}:{room.myID}:{room.typ}",
                    $"EmployeeWorkRoomObserved: employeeId={employeeId}, roomId={room.myID}, roomType={room.typ}");
            });
        }
    }

    internal static class VanillaResearchWorkPatch
    {
        private static void Prefix(characterScript __instance, roomScript rS_)
        {
            Probe.Observe("characterScript.WORK_Forschung", () =>
            {
                int employeeId = Probe.Field(__instance, "myID", -1);
                Probe.LogOnce(
                    $"vanillaResearch:{employeeId}:{(rS_ == null ? -1 : rS_.myID)}",
                    $"VanillaResearchWorkInvoked: employeeId={employeeId}, roomId={(rS_ == null ? -1 : rS_.myID)}, " +
                    $"roomType={(rS_ == null ? -1 : rS_.typ)}");
            });
        }
    }

    internal static class RoomsSavedPatch
    {
        private static void Postfix()
        {
            Probe.Observe("savegameScript.SaveRooms", () => Probe.LogRooms("SaveRoomsPostfix"));
        }
    }

    internal static class RoomsLoadedPatch
    {
        private static void Postfix()
        {
            Probe.Observe("savegameScript.LoadRooms", () => Probe.LogRooms("LoadRoomsPostfix"));
        }
    }

    internal static class RoomCopyStartedPatch
    {
        private static void Prefix(roomScript script_)
        {
            Probe.Observe(nameof(copyRoomScript.InitCopyRoom), () =>
            {
                AIDepartmentPrototype.OnCopyStarted(script_);
                Probe.LogRoom("RoomCopyStarted", script_);
            });
        }
    }

    internal static class RoomMoveStartedPatch
    {
        private static void Prefix(roomScript script_)
        {
            Probe.Observe(nameof(copyRoomScript.InitMoveRoom), () =>
            {
                AIDepartmentPrototype.OnMoveStarted(script_);
                Probe.LogRoom("RoomMoveStarted", script_);
            });
        }
    }

    internal static class RoomCopiedPatch
    {
        private static void Postfix()
        {
            Probe.Observe("copyRoomScript.CreateRoom_CopyRoom", () =>
            {
                AIDepartmentPrototype.OnCopyCompleted();
                Probe.LogRooms("RoomCopyCompleted");
            });
        }
    }

    internal static class RoomMovedPatch
    {
        private static void Postfix()
        {
            Probe.Observe("copyRoomScript.CreateRoom_MoveRoom", () =>
            {
                AIDepartmentPrototype.OnMoveCompleted();
                Probe.LogRooms("RoomMoveCompleted");
            });
        }
    }

    internal static class RoomRedesignPatch
    {
        private static void Prefix(roomButtonScript __instance)
        {
            Probe.Observe(nameof(roomButtonScript.BUTTON_RedesignRoom), () =>
            {
                roomScript room = Probe.Field<roomScript>(__instance, "rS_");
                AIDepartmentPrototype.OnRedesignStarted(room);
                Probe.LogRoom("RoomRedesignStarted", room);
            });
        }
    }

    internal static class RoomDemolitionStartedPatch
    {
        private static void Prefix(roomButtonScript __instance)
        {
            Probe.Observe(nameof(roomButtonScript.BUTTON_DemolishRoom), () =>
                Probe.LogRoom("RoomDemolitionStarted", Probe.Field<roomScript>(__instance, "rS_")));
        }
    }

    internal static class RoomDestroyedPatch
    {
        private static void Prefix(roomScript __instance)
        {
            Probe.Observe("roomScript.OnDestroy", () =>
            {
                WorkstationCapacityPatch.Reset(__instance);
                Probe.LogRoom("RoomOnDestroy", __instance);
            });
        }
    }

    internal static class AIDepartmentPrototype
    {
        private const int ResearchRoomType = 2;
        private const string OptionName = "Option_AIResearchDepartment";
        private const string OptionLabel = "AI Research Department";

        private static bool DispatchingAISelection;
        private static int CopySourceRoomId = -1;
        private static HashSet<int> RoomIdsBeforeCopy;
        private static int MoveSourceRoomId = -1;
        private static HashSet<int> RoomIdsBeforeMove;
        private static int SelectionCount;

        internal static void EnsureOption(GameObject root)
        {
            if (!RoomDiagnosticProbePlugin.IsEnabled ||
                !RoomDiagnosticProbePlugin.IsAIDepartmentPrototypeEnabled ||
                root == null)
                return;

            Transform existingOption = root.transform.Find(OptionName);
            if (existingOption != null)
            {
                Button existingButton = existingOption.GetComponent<Button>();
                if (existingButton == null || existingButton.onClick.GetPersistentEventCount() != 0)
                    Probe.Warn($"Existing AI department option '{OptionName}' has an invalid independent button.");
                return;
            }

            Transform researchOption = root.transform.Find("Option3");
            if (researchOption == null)
            {
                Probe.Warn("AI department option not added: vanilla Research Room row 'Option3' was not found.");
                return;
            }

            Button researchButton = researchOption.GetComponent<Button>();
            if (researchButton == null)
            {
                Probe.Warn("AI department option not added: vanilla Research Room row has no Button component.");
                return;
            }

            GUI_Main callbackTarget = null;
            for (int i = 0; i < researchButton.onClick.GetPersistentEventCount(); i++)
            {
                if (researchButton.onClick.GetPersistentMethodName(i) != "DROPDOWN_BuildRoom")
                    continue;

                callbackTarget = researchButton.onClick.GetPersistentTarget(i) as GUI_Main;
                if (callbackTarget != null)
                    break;
            }

            if (callbackTarget == null)
            {
                Probe.Warn("AI department option not added: Option3's vanilla GUI_Main callback target was not found.");
                return;
            }

            GameObject option = UnityEngine.Object.Instantiate(
                researchOption.gameObject,
                researchOption.parent,
                false);
            option.name = OptionName;
            option.SetActive(false);
            option.transform.SetSiblingIndex(researchOption.GetSiblingIndex() + 1);

            Button inheritedButton = option.GetComponent<Button>();
            if (inheritedButton == null)
            {
                UnityEngine.Object.Destroy(option);
                Probe.Warn("AI department option not added: cloned Research Room row has no Button component.");
                return;
            }

            Button.Transition transition = inheritedButton.transition;
            ColorBlock colors = inheritedButton.colors;
            SpriteState spriteState = inheritedButton.spriteState;
            AnimationTriggers animationTriggers = inheritedButton.animationTriggers;
            Navigation navigation = inheritedButton.navigation;
            bool interactable = inheritedButton.interactable;
            inheritedButton.enabled = false;
            UnityEngine.Object.DestroyImmediate(inheritedButton);

            foreach (MonoBehaviour behaviour in option.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null)
                    continue;

                string componentName = behaviour.GetType().Name;
                if (componentName == "tooltip" || componentName == "setText" || componentName == "setFont")
                    UnityEngine.Object.DestroyImmediate(behaviour);
            }

            Text label = option.GetComponentInChildren<Text>(true);
            if (label == null)
            {
                UnityEngine.Object.Destroy(option);
                Probe.Warn("AI department option not added: cloned Research Room row has no UI Text component.");
                return;
            }

            label.text = OptionLabel;
            Button button = option.AddComponent<Button>();
            button.transition = transition;
            button.colors = colors;
            button.spriteState = spriteState;
            button.animationTriggers = animationTriggers;
            button.navigation = navigation;
            button.interactable = interactable;
            button.targetGraphic = option.GetComponent<Graphic>();
            button.onClick.AddListener(() => SelectAIDepartment(callbackTarget));

            int persistentListeners = button.onClick.GetPersistentEventCount();
            if (persistentListeners != 0)
            {
                UnityEngine.Object.Destroy(option);
                Probe.Warn($"AI department option not added: fresh button unexpectedly has {persistentListeners} persistent listeners.");
                return;
            }

            option.SetActive(true);
            LayoutRebuilder.MarkLayoutForRebuild(root.transform as RectTransform);
            Probe.Log($"AIDepartmentOptionAdded: label='{OptionLabel}', parent='{root.name}', " +
                $"siblingIndex={option.transform.GetSiblingIndex()}, persistentListeners={persistentListeners}, " +
                "runtimeHandlersAdded=1, originalResearchRowPreserved=true");
        }

        private static void SelectAIDepartment(GUI_Main callbackTarget)
        {
            if (callbackTarget == null)
            {
                Probe.Warn("AI department selection aborted: vanilla GUI_Main callback target is unavailable.");
                ClearPendingSelection("missing vanilla callback target");
                return;
            }

            AIResearchDepartmentManager manager = MGT2_OverhaulMod.Plugin.AIResearchDepartments;
            if (manager == null)
            {
                Probe.Warn("AI department selection aborted: persistent department manager is unavailable.");
                return;
            }

            SelectionCount++;
            manager.BeginAIDepartmentSelection();
            DispatchingAISelection = true;
            Probe.Log($"AIDepartmentOptionClicked: selection={SelectionCount}, callbackArgument={ResearchRoomType}, " +
                "selectionContextEstablished=true, persistentListeners=0, runtimeHandlerInvocations=1");
            try
            {
                callbackTarget.DROPDOWN_BuildRoom(ResearchRoomType);
            }
            catch
            {
                ClearPendingSelection("vanilla callback threw");
                throw;
            }
            finally
            {
                DispatchingAISelection = false;
            }
        }

        internal static void OnVanillaRoomTypeCallback()
        {
            if (DispatchingAISelection)
            {
                Probe.Log("AIDepartmentSelectionContext: preservedDuringVerifiedVanillaCallback=true");
                return;
            }

            ClearPendingSelection("a different vanilla room selection started");
        }

        internal static void OnVanillaRoomTypeSelected(int argument, int selectedType)
        {
            AIResearchDepartmentManager manager = MGT2_OverhaulMod.Plugin.AIResearchDepartments;
            if (manager == null || !manager.HasPendingAISelection)
                return;

            if (!manager.ObserveVanillaRoomSelection(argument, selectedType))
            {
                Probe.Log($"AIDepartmentSelectionCleared: reason='vanilla callback selected unexpected type {argument}/{selectedType}'");
                return;
            }

            Probe.Log($"AIDepartmentRoomSelected: callbackArgument={argument}, selectedType={selectedType}, " +
                "selectionContextPending=true");
        }

        internal static void OnCreateRoomPrefix(buildRoomScript builder, int roomType)
        {
            AIResearchDepartmentManager manager = MGT2_OverhaulMod.Plugin.AIResearchDepartments;
            if (manager == null || !manager.HasPendingAISelection)
                return;

            int replacementRoomId = Probe.Field(builder, "replaceRoomID", -1);
            try
            {
                List<DepartmentRoomSnapshot> existingRooms = GetCurrentRoomSnapshots();
                if (!manager.BeginConstruction(roomType, replacementRoomId, existingRooms))
                {
                    Probe.Log($"AIDepartmentConstructionSkipped: requestedType={roomType}, " +
                        $"replaceRoomId={replacementRoomId}, markerApplied=false");
                    Probe.Log("AIDepartmentSelectionCleared: reason='construction was not a new Research Room'");
                    return;
                }

                Probe.Log($"AIDepartmentConstructionStarted: physicalType={roomType}, replaceRoomId={replacementRoomId}, " +
                    $"existingRoomCount={existingRooms.Count}");
            }
            catch (Exception ex)
            {
                manager.CancelPendingSelection();
                RoomDiagnosticProbePlugin.ProbeLogger?.LogError(
                    $"[RoomProbe] AI department construction snapshot failed: {ex}");
            }
        }

        internal static void OnCreateRoomPostfix(int roomType, int replacementRoomId)
        {
            AIResearchDepartmentManager manager = MGT2_OverhaulMod.Plugin.AIResearchDepartments;
            if (manager == null)
                return;

            try
            {
                OnRedesignCompleted(roomType, replacementRoomId);
                if (!manager.HasPendingAISelection)
                    return;

                IReadOnlyList<int> registeredRoomIds =
                    manager.CompleteConstruction(roomType, GetCurrentRoomSnapshots());
                if (registeredRoomIds.Count == 1)
                {
                    int roomId = registeredRoomIds[0];
                    Probe.Log($"AIDepartmentConstructionResult: selection=AI, roomId={roomId}, " +
                        $"physicalType={ResearchRoomType}, identityRegistered=true, " +
                        $"trackedDepartmentCount={manager.Count}");
                }
                else
                {
                    Probe.Warn("AI department construction did not produce exactly one new type-2 room; no identity was registered.");
                }
            }
            catch (Exception ex)
            {
                RoomDiagnosticProbePlugin.ProbeLogger?.LogError(
                    $"[RoomProbe] AI department construction result inspection failed: {ex}");
                manager.CancelPendingSelection();
            }
        }

        internal static void OnDesignMenuClosed()
        {
            ClearPendingSelection("design menu closed or construction accepted");
            AIResearchDepartmentManager manager = MGT2_OverhaulMod.Plugin.AIResearchDepartments;
            if (manager != null && manager.HasPendingRedesign)
            {
                try
                {
                    manager.CancelPendingRedesign(GetCurrentRoomSnapshots());
                }
                catch (Exception ex)
                {
                    RoomDiagnosticProbePlugin.ProbeLogger?.LogError(
                        $"[RoomProbe] AI department redesign cancellation inspection failed: {ex}");
                    manager.AbandonPendingRedesign();
                }
            }
        }

        internal static void OnRoomMenuCloseCheck(GUI_MainButtons buttons)
        {
            AIResearchDepartmentManager manager = MGT2_OverhaulMod.Plugin.AIResearchDepartments;
            if (manager == null || !manager.HasPendingAISelection)
                return;

            GUI_Main guiMain = Probe.Field<GUI_Main>(buttons, "guiMain_");
            GameObject[] objects = Probe.Field(guiMain, "uiObjects", Array.Empty<GameObject>());
            if (objects.Length <= 19 || objects[19] == null || !objects[19].activeInHierarchy)
                ClearPendingSelection("room menu closed");
        }

        internal static void OnMethodException(MethodBase method)
        {
            AIResearchDepartmentManager manager = MGT2_OverhaulMod.Plugin.AIResearchDepartments;
            if (manager == null || method == null)
                return;

            if (manager.HasPendingAISelection &&
                (method.DeclaringType == typeof(GUI_Main) ||
                 method.DeclaringType == typeof(Menu_BuildRoom) ||
                 method.DeclaringType == typeof(buildRoomScript)))
                ClearPendingSelection($"exception in {method.DeclaringType.Name}.{method.Name}");

            if (manager.HasPendingRedesign && method.DeclaringType == typeof(buildRoomScript))
                CancelRedesignAfterFailure(manager);

            if (method.DeclaringType == typeof(copyRoomScript))
                ClearCopyOrMoveAfterFailure(manager, method.Name);
        }

        private static void ClearCopyOrMoveAfterFailure(
            AIResearchDepartmentManager manager,
            string methodName)
        {
            if (methodName.IndexOf("Copy", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                CopySourceRoomId = -1;
                RoomIdsBeforeCopy = null;
                return;
            }

            if (methodName.IndexOf("Move", StringComparison.OrdinalIgnoreCase) < 0 ||
                MoveSourceRoomId == -1)
                return;

            try
            {
                HashSet<int> currentRoomIds = GetCurrentRoomIds();
                manager.CompleteMove(
                    MoveSourceRoomId,
                    currentRoomIds.Contains(MoveSourceRoomId) ? MoveSourceRoomId : (int?)null,
                    currentRoomIds.Contains(MoveSourceRoomId) ? ResearchRoomType : 0);
            }
            catch (Exception ex)
            {
                manager.AbandonMoveTracking(MoveSourceRoomId);
                RoomDiagnosticProbePlugin.ProbeLogger?.LogError(
                    $"[RoomProbe] AI department move failure inspection failed: {ex}");
            }
            finally
            {
                MoveSourceRoomId = -1;
                RoomIdsBeforeMove = null;
            }
        }

        internal static void OnCopyStarted(roomScript room)
        {
            AIResearchDepartmentManager manager = MGT2_OverhaulMod.Plugin.AIResearchDepartments;
            CopySourceRoomId = manager != null && room != null && manager.IsAIDepartment(room.myID)
                ? room.myID
                : -1;
            RoomIdsBeforeCopy = GetCurrentRoomIds();
        }

        internal static void OnCopyCompleted()
        {
            AIResearchDepartmentManager manager = MGT2_OverhaulMod.Plugin.AIResearchDepartments;
            try
            {
                if (manager == null || CopySourceRoomId == -1 || RoomIdsBeforeCopy == null)
                    return;

                List<roomScript> copiedRooms = GetCurrentRooms()
                    .Where(room => room.typ == ResearchRoomType &&
                        !RoomIdsBeforeCopy.Contains(room.myID))
                    .ToList();
                if (copiedRooms.Count == 1 &&
                    manager.RegisterCopiedDepartment(CopySourceRoomId, copiedRooms[0].myID, copiedRooms[0].typ))
                    Probe.Log($"AIDepartmentCopyIdentityRegistered: sourceRoomId={CopySourceRoomId}, copiedRoomId={copiedRooms[0].myID}");
                else
                    Probe.Warn("AI department copy was ambiguous; no copied identity was registered.");
            }
            finally
            {
                CopySourceRoomId = -1;
                RoomIdsBeforeCopy = null;
            }
        }

        internal static void OnMoveStarted(roomScript room)
        {
            AIResearchDepartmentManager manager = MGT2_OverhaulMod.Plugin.AIResearchDepartments;
            MoveSourceRoomId = manager != null && room != null && manager.BeginMove(room.myID)
                ? room.myID : -1;
            RoomIdsBeforeMove = GetCurrentRoomIds();
        }

        internal static void OnMoveCompleted()
        {
            AIResearchDepartmentManager manager = MGT2_OverhaulMod.Plugin.AIResearchDepartments;
            try
            {
                if (manager == null || MoveSourceRoomId == -1 || RoomIdsBeforeMove == null)
                    return;

                List<roomScript> movedRooms = GetCurrentRooms()
                    .Where(room => room.typ == ResearchRoomType &&
                        !RoomIdsBeforeMove.Contains(room.myID))
                    .ToList();
                HashSet<int> currentRoomIds = GetCurrentRoomIds();
                if (currentRoomIds.Contains(MoveSourceRoomId))
                {
                    manager.CompleteMove(MoveSourceRoomId, MoveSourceRoomId, ResearchRoomType);
                    Probe.Log($"AIDepartmentMoveIdentityPreserved: roomId={MoveSourceRoomId}");
                }
                else if (movedRooms.Count == 1 &&
                    manager.CompleteMove(MoveSourceRoomId, movedRooms[0].myID, movedRooms[0].typ))
                    Probe.Log($"AIDepartmentMoveIdentityTransferred: oldRoomId={MoveSourceRoomId}, newRoomId={movedRooms[0].myID}");
                else
                {
                    manager.CompleteMove(MoveSourceRoomId, null, 0);
                    Probe.Warn($"AI department move did not identify one replacement room; removed stale identity for roomId={MoveSourceRoomId}.");
                }
            }
            finally
            {
                MoveSourceRoomId = -1;
                RoomIdsBeforeMove = null;
            }
        }

        internal static void OnRedesignStarted(roomScript room)
        {
            AIResearchDepartmentManager manager = MGT2_OverhaulMod.Plugin.AIResearchDepartments;
            if (manager == null || room == null || !manager.IsAIDepartment(room.myID))
                return;

            manager.BeginRedesign(room.myID, GetCurrentRoomSnapshots());
            Probe.Log($"AIDepartmentRedesignIdentityRetainedPending: roomId={room.myID}");
        }

        internal static void OnRedesignCompleted(int physicalRoomType, int replacementRoomId)
        {
            AIResearchDepartmentManager manager = MGT2_OverhaulMod.Plugin.AIResearchDepartments;
            if (manager == null || !manager.HasPendingRedesign)
                return;

            bool retained = manager.CompleteRedesign(
                replacementRoomId,
                physicalRoomType,
                GetCurrentRoomSnapshots());
            Probe.Log($"AIDepartmentRedesignIdentityResult: replacementRoomId={replacementRoomId}, " +
                $"physicalType={physicalRoomType}, identityRetained={retained}");
        }

        private static void CancelRedesignAfterFailure(AIResearchDepartmentManager manager)
        {
            try
            {
                manager.CancelPendingRedesign(GetCurrentRoomSnapshots());
            }
            catch (Exception ex)
            {
                RoomDiagnosticProbePlugin.ProbeLogger?.LogError(
                    $"[RoomProbe] AI department redesign failure inspection failed: {ex}");
                manager.AbandonPendingRedesign();
            }
        }

        private static List<roomScript> GetCurrentRooms()
        {
            GameObject[] roomObjects = GameObject.FindGameObjectsWithTag("Room");
            if (roomObjects == null)
                throw new InvalidOperationException("Unity returned a null Room-tagged object collection.");

            return roomObjects
                .Where(gameObject => gameObject != null)
                .Select(gameObject => gameObject.GetComponent<roomScript>())
                .Where(room => room != null)
                .ToList();
        }

        private static List<DepartmentRoomSnapshot> GetCurrentRoomSnapshots()
        {
            return GetCurrentRooms()
                .Select(room => new DepartmentRoomSnapshot(room.myID, room.typ))
                .ToList();
        }

        private static HashSet<int> GetCurrentRoomIds()
        {
            return new HashSet<int>(GetCurrentRooms().Select(room => room.myID));
        }

        private static void ClearPendingSelection(string reason)
        {
            AIResearchDepartmentManager manager = MGT2_OverhaulMod.Plugin.AIResearchDepartments;
            if (manager == null || !manager.HasPendingAISelection)
                return;

            manager.CancelPendingSelection();
            Probe.Log($"AIDepartmentSelectionCleared: reason='{reason}'");
        }
    }
}
