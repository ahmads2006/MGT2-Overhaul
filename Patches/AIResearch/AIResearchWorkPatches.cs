using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using HarmonyLib;
using MGT2_OverhaulMod.Systems.AIModels;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using MGT2_OverhaulMod.Systems.AIResearch.Work;

namespace MGT2_OverhaulMod.Patches.AIResearch
{
    [HarmonyPatch]
    public static class AIResearchUpdateWorkPatch
    {
        private static int _taskPrerequisiteBypassTranspilerInstalled;

        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(characterScript), "UpdateWork", Type.EmptyTypes);
        }

        internal static bool TaskPrerequisiteBypassTranspilerInstalled =>
            Volatile.Read(ref _taskPrerequisiteBypassTranspilerInstalled) == 1;

        [HarmonyPriority(Priority.First)]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(
            IEnumerable<CodeInstruction> instructions,
            ILGenerator generator)
        {
            IEnumerable<CodeInstruction> result = AIResearchUpdateWorkTranspiler.Transpile(
                instructions,
                AccessTools.Method(
                    typeof(AIResearchUpdateWorkPatch),
                    nameof(ShouldBypassVanillaTaskPrerequisites)),
                out bool installed);
            Interlocked.Exchange(ref _taskPrerequisiteBypassTranspilerInstalled, installed ? 1 : 0);
            if (!installed)
            {
                Plugin.Log?.LogError(
                    "[AIResearchWork] Could not verify the UpdateWork task gates, stack-safe insertion point, and downstream scheduler checks; the AI scheduling bypass is disabled.");
            }
            else
            {
                Plugin.Log?.LogInfo(
                    "[AIResearchWork] UpdateWork AI bypass is inserted before room/task loads and branches after only taskID/taskGameObject gates; workstation and availability checks remain in the game scheduler.");
            }
            return result;
        }

        public static bool ShouldBypassVanillaTaskPrerequisites(characterScript employee)
        {
            if (employee == null)
                return false;

            try
            {
                AIResearchWorkService service = Plugin.AIResearchWork;
                roomScript room = employee.roomS_;
                AIResearchDepartmentManager departments = Plugin.AIResearchDepartments;
                if (service == null ||
                    room == null ||
                    room.typ != AIResearchDepartmentManager.ResearchRoomPhysicalType ||
                    employee.roomID != room.myID ||
                    !AIResearchWorkService.IsValidProfession(employee.beruf) ||
                    !AIResearchWorkForschungPatch.ProductivityApisAvailable ||
                    AIResearchWorkPatchValidation.HasForeignUpdateWorkTranspilers() ||
                    !service.CanScheduleDirectAIWork)
                {
                    return false;
                }

                if (departments == null)
                    return false;

                DepartmentIdentityResolution identity = departments.ResolveIdentity(
                    room.myID,
                    room.typ,
                    out AIResearchDepartmentRecord department,
                    out _);
                return identity == DepartmentIdentityResolution.Valid &&
                    department?.PhysicalRoomType == AIResearchDepartmentManager.ResearchRoomPhysicalType &&
                    AIResearchWorkService.ShouldBypassVanillaResearchTaskPrerequisites(
                        validAIIdentity: true,
                        assignedToDepartment: true);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError(
                    $"[AIResearchWork] Could not validate the AI room before bypassing vanilla task prerequisites for employee {employee.myID}: {ex}");
                return false;
            }
        }

        [HarmonyPriority(Priority.First)]
        [HarmonyPrefix]
        public static bool Prefix(characterScript __instance, out AIResearchWorkService.WorkCycleToken __state)
        {
            __state = null;
            if (__instance == null)
                return true;

            AIResearchWorkService service = Plugin.AIResearchWork;
            int roomId = __instance.roomS_ != null ? __instance.roomS_.myID : __instance.roomID;
            int roomType = __instance.roomS_ != null ? __instance.roomS_.typ : -1;

            try
            {
                if (service == null)
                    return !AIResearchWorkService.ShouldFailClosedWithoutService(
                        roomId, roomType, Plugin.AIResearchDepartments);

                __state = service.BeginUpdateWorkCycle(
                    __instance.myID,
                    roomId,
                    roomType,
                    __instance.beruf,
                    __instance.roomID);

                if (!service.ShouldSkipUpdateWork(
                    roomId,
                    roomType,
                    AIResearchWorkPatchValidation.HasForeignUpdateWorkTranspilers()))
                    return true;

                __state.Dispose(false, roomId);
                __state = null;
                return false;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchWork] UpdateWork guard failed for employee {__instance.myID}; blocking physical type-2 room work: {ex}");
                service?.EndEmployeeSessionForEmployee(__instance.myID);
                return !AIResearchWorkService.ShouldFailClosedWithoutService(
                    roomId, roomType, Plugin.AIResearchDepartments);
            }
        }

        [HarmonyFinalizer]
        public static Exception Finalizer(
            characterScript __instance,
            AIResearchWorkService.WorkCycleToken __state,
            Exception __exception)
        {
            try
            {
                __state?.Dispose(__instance != null && __instance.iDoWork,
                    __instance != null ? __instance.roomID : -1);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchWork] Failed to close employee work-cycle scope: {ex}");
            }

            return __exception;
        }
    }

    [HarmonyPatch]
    public static class AIResearchWorkForschungPatch
    {
        private static int _invalidWorkDataWarningLogged;
        private static readonly MethodInfo GetCriticMethod = AccessTools.Method(
            typeof(characterScript),
            "GetCritic",
            new[] { typeof(int) });
        private static readonly MethodInfo GetWorkResultMethod = AccessTools.Method(
            typeof(characterScript),
            "GetWorkResult",
            new[] { typeof(float) });
        private static readonly MethodInfo LearnMethod = AccessTools.Method(
            typeof(characterScript),
            "Learn",
            Enumerable.Repeat(typeof(bool), 8).ToArray());

        internal static bool ProductivityApisAvailable =>
            GetCriticMethod != null &&
            GetWorkResultMethod != null &&
            LearnMethod != null;

        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(
                typeof(characterScript),
                "WORK_Forschung",
                new[] { typeof(roomScript) });
        }

        [HarmonyPriority(Priority.First)]
        [HarmonyPrefix]
        public static bool Prefix(
            characterScript __instance,
            roomScript __0,
            ref bool __result,
            out AIResearchWorkService.WorkFrameToken __state)
        {
            __state = null;
            int roomType = __0 != null ? __0.typ : -1;
            int roomId = __0 != null ? __0.myID : -1;

            try
            {
                AIResearchWorkService service = Plugin.AIResearchWork;
                if (service == null)
                {
                    if (AIResearchWorkService.ShouldFailClosedWithoutService(
                        roomId, roomType, Plugin.AIResearchDepartments))
                    {
                        __result = true;
                        return false;
                    }
                    return true;
                }

                bool assignedToRoom = __instance != null &&
                    __instance.roomID == roomId &&
                    __instance.roomS_ != null &&
                    __instance.roomS_.myID == roomId;
                int expectedEmployeeId = __instance != null ? __instance.myID : -1;
                Func<bool> revalidateAssignment = () =>
                    __instance != null &&
                    __0 != null &&
                    __instance.myID == expectedEmployeeId &&
                    AIResearchWorkService.IsValidProfession(__instance.beruf) &&
                    __instance.roomID == roomId &&
                    __instance.roomS_ != null &&
                    ReferenceEquals(__instance.roomS_, __0) &&
                    __instance.roomS_.myID == roomId &&
                    __instance.roomS_.typ == AIResearchDepartmentManager.ResearchRoomPhysicalType &&
                    __instance.iDoWork &&
                    __instance.objectUsingID != -1 &&
                    __instance.objectUsingS_ != null &&
                    __instance.objectUsingS_.isArbeitsplatz;
                __state = service.EnterResearchWork(
                    __instance != null ? __instance.myID : -1,
                    roomId,
                    roomType,
                    __instance != null ? __instance.beruf : -1,
                    assignedToRoom,
                    revalidateAssignment,
                    __instance != null ? __instance.roomID : -1);

                if (!service.ShouldRunWorkForschung(__state))
                {
                    __result = true;
                    __state.Dispose();
                    __state = null;
                    return false;
                }

                if (__state.Kind == AIResearchWorkFrameKind.Vanilla)
                    return true;

                bool workstationAllocated = __instance != null &&
                    __instance.objectUsingID != -1 &&
                    __instance.objectUsingS_ != null &&
                    __instance.objectUsingS_.isArbeitsplatz;
                if (!AIResearchWorkService.CanExecuteDirectAIWork(
                    __state.Kind,
                    assignedToRoom,
                    workstationAllocated,
                    __instance != null && __instance.iDoWork))
                {
                    __result = true;
                    __state.Dispose();
                    __state = null;
                    return false;
                }

                ProcessModelTrainingWork(
                    __instance,
                    roomId,
                    roomType,
                    assignedToRoom,
                    revalidateAssignment);

                if (!TryCalculateVanillaResearchWork(__instance, out float workAmount))
                {
                    if (Interlocked.Exchange(ref _invalidWorkDataWarningLogged, 1) == 0)
                    {
                        Plugin.Log?.LogWarning(
                            $"[AIResearchWork] No valid vanilla-equivalent research work amount for employee {expectedEmployeeId}; vanilla research remains suppressed.");
                    }
                    __result = true;
                    __state.Dispose();
                    __state = null;
                    return false;
                }

                service.TryPublishDirectWorkContribution(
                    workAmount,
                    expectedEmployeeId,
                    roomId,
                    () => LearnMethod.Invoke(
                        __instance,
                        new object[] { false, false, false, false, false, false, false, true }));
                __result = true;
                __state.Dispose();
                __state = null;
                return false;
            }
            catch (Exception ex)
            {
                __state?.Dispose();
                __state = null;
                Plugin.Log?.LogError($"[AIResearchWork] WORK_Forschung guard failed for room {roomId}; blocking physical type-2 research: {ex}");
                if (AIResearchWorkService.ShouldFailClosedWithoutService(
                    roomId, roomType, Plugin.AIResearchDepartments))
                {
                    __result = true;
                    return false;
                }

                return true;
            }
        }

        private static bool TryCalculateVanillaResearchWork(
            characterScript employee,
            out float workAmount)
        {
            workAmount = 0f;
            if (employee == null ||
                employee.objectUsingS_ == null ||
                !employee.objectUsingS_.isArbeitsplatz ||
                employee.s_forschen < 0f ||
                float.IsNaN(employee.s_forschen) ||
                float.IsInfinity(employee.s_forschen))
            {
                return false;
            }

            if (!ProductivityApisAvailable)
                return false;

            bool criticBonus = (bool)GetCriticMethod.Invoke(employee, new object[] { 0 });
            if (!AIResearchWorkService.TryCalculateBaseResearchWork(
                employee.s_forschen,
                employee.objectUsingS_.qualitaet,
                UnityEngine.Random.Range(0f, 1f),
                out float baseResearchWork))
            {
                return false;
            }
            float totalWork = (float)GetWorkResultMethod.Invoke(
                employee,
                new object[] { baseResearchWork });

            if (criticBonus)
            {
                float criticWork = UnityEngine.Random.Range(
                    0.1f,
                    employee.s_forschen * 0.1f);
                totalWork += (float)GetWorkResultMethod.Invoke(
                    employee,
                    new object[] { criticWork });
            }

            workAmount = AIResearchWorkService.ApplyProfessionProductivityFactor(
                totalWork,
                employee.beruf,
                Plugin.ResearcherProductivityMultiplier);
            return workAmount > 0f &&
                !float.IsNaN(workAmount) &&
                !float.IsInfinity(workAmount);
        }

        private static void ProcessModelTrainingWork(
            characterScript employee,
            int departmentId,
            int physicalRoomType,
            bool assignedToDepartment,
            Func<bool> revalidateAssignment)
        {
            AIModelTrainingContributionProcessor processor =
                Plugin.AIModelTrainingContributions;
            if (processor == null || employee == null || !assignedToDepartment)
                return;

            try
            {
                AIModelTrainingContributionResult result = processor.ProcessWorkContribution(
                    employee.myID,
                    employee.beruf,
                    departmentId,
                    physicalRoomType,
                    employee.roomID,
                    revalidateAssignment,
                    skillId => TryReadEmployeeSkill(employee, skillId));
                if (result.Status == AIModelTrainingRoutingStatus.InternalFailure)
                {
                    Plugin.Log?.LogError(
                        $"[AIModelTrainingContribution] Contribution was not processed for employee {employee.myID}: {result.Message}");
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError(
                    $"[AIModelTrainingContribution] Work callback integration failed for employee {employee.myID}; Phase 5 processing will continue: {ex}");
            }
        }

        private static decimal? TryReadEmployeeSkill(
            characterScript employee,
            string skillId)
        {
            if (employee == null || !AIModelSkillIds.IsSupported(skillId))
                return null;

            FieldInfo skillField = AccessTools.Field(typeof(characterScript), skillId);
            if (skillField == null || skillField.IsStatic)
                return null;
            object value = skillField.GetValue(employee);
            if (value is float floatValue)
            {
                if (float.IsNaN(floatValue) || float.IsInfinity(floatValue))
                    return null;
                try
                {
                    return Convert.ToDecimal(floatValue);
                }
                catch (OverflowException)
                {
                    return null;
                }
            }
            if (value is double doubleValue)
            {
                if (double.IsNaN(doubleValue) || double.IsInfinity(doubleValue))
                    return null;
                try
                {
                    return Convert.ToDecimal(doubleValue);
                }
                catch (OverflowException)
                {
                    return null;
                }
            }
            if (value is decimal decimalValue)
                return decimalValue;
            if (value is int intValue)
                return intValue;
            return null;
        }

        [HarmonyFinalizer]
        public static Exception Finalizer(
            AIResearchWorkService.WorkFrameToken __state,
            Exception __exception)
        {
            try
            {
                __state?.Dispose();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[AIResearchWork] Failed to clear WORK_Forschung context: {ex}");
            }

            return __exception;
        }
    }

    [HarmonyPatch]
    public static class AIResearchTaskWorkPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(taskForschung), "Work", new[] { typeof(float) });
        }

        [HarmonyPriority(Priority.First)]
        [HarmonyPrefix]
        public static bool Prefix(float __0)
        {
            AIResearchWorkService service = Plugin.AIResearchWork;
            if (service == null)
                return true;

            try
            {
                return !service.ShouldSuppressVanillaTaskWork;
            }
            catch (Exception ex)
            {
                bool isAIContext = service.ShouldSuppressVanillaTaskWork;
                Plugin.Log?.LogError($"[AIResearchWork] taskForschung.Work interception failed; {(isAIContext ? "suppressing" : "preserving")} vanilla call: {ex}");
                return !isAIContext;
            }
        }
    }

    internal static class AIResearchWorkPatchValidation
    {
        internal static bool HasForeignUpdateWorkTranspilers()
        {
            MethodBase target = AccessTools.Method(
                typeof(characterScript),
                "UpdateWork",
                Type.EmptyTypes);
            HarmonyLib.Patches patches = Harmony.GetPatchInfo(target);
            return patches?.Transpilers.Any(patch => patch.owner != Plugin.PluginGuid) == true;
        }

        internal static void Validate(Harmony harmony)
        {
            MethodBase updateWorkTarget = AccessTools.Method(
                typeof(characterScript),
                "UpdateWork",
                Type.EmptyTypes);
            bool updateWork = HasPatch(
                harmony,
                updateWorkTarget,
                typeof(AIResearchUpdateWorkPatch),
                nameof(AIResearchUpdateWorkPatch.Prefix)) &&
                HasPatch(
                    harmony,
                    updateWorkTarget,
                    typeof(AIResearchUpdateWorkPatch),
                    nameof(AIResearchUpdateWorkPatch.Finalizer));
            bool taskPrerequisiteBypass = HasPatch(
                harmony,
                updateWorkTarget,
                typeof(AIResearchUpdateWorkPatch),
                nameof(AIResearchUpdateWorkPatch.Transpiler)) &&
                AIResearchUpdateWorkPatch.TaskPrerequisiteBypassTranspilerInstalled &&
                !HasForeignUpdateWorkTranspilers();
            bool workForschung = HasPatch(
                harmony,
                AccessTools.Method(typeof(characterScript), "WORK_Forschung", new[] { typeof(roomScript) }),
                typeof(AIResearchWorkForschungPatch),
                nameof(AIResearchWorkForschungPatch.Prefix)) &&
                HasPatch(
                    harmony,
                    AccessTools.Method(typeof(characterScript), "WORK_Forschung", new[] { typeof(roomScript) }),
                    typeof(AIResearchWorkForschungPatch),
                    nameof(AIResearchWorkForschungPatch.Finalizer));
            bool taskWork = HasPatch(
                harmony,
                AccessTools.Method(typeof(taskForschung), "Work", new[] { typeof(float) }),
                typeof(AIResearchTaskWorkPatch),
                nameof(AIResearchTaskWorkPatch.Prefix));
            bool processorReady = Plugin.ModManager?.GetSystem<AIResearchProgressProcessor>()?.IsAvailable == true;

            Plugin.AIResearchWork?.SetPatchInstallationStatus(
                updateWork,
                workForschung,
                taskWork,
                taskPrerequisiteBypass);
            Plugin.Log?.LogInfo(
                $"[AIResearchWork] Harmony targets: characterScript.UpdateWork={(updateWork ? "installed" : "MISSING")}, " +
                $"AI task prerequisites={(taskPrerequisiteBypass ? "bypassed" : "MISSING")}, " +
                $"foreign UpdateWork transpilers={(HasForeignUpdateWorkTranspilers() ? "present; AI work blocked" : "none")}, " +
                $"characterScript.WORK_Forschung={(workForschung ? "installed" : "MISSING")}, " +
                $"taskForschung.Work(Single)={(taskWork ? "installed" : "MISSING")}; " +
                $"progress processor={(processorReady ? "ready" : "UNAVAILABLE")}.");

            bool productivityApisReady = AIResearchWorkForschungPatch.ProductivityApisAvailable;
            if (!updateWork || !taskPrerequisiteBypass || !workForschung || !taskWork ||
                !productivityApisReady || !processorReady)
                Plugin.Log?.LogError("[AIResearchWork] AI work pipeline is incomplete. AI department research will fail closed instead of advancing vanilla research.");
        }

        private static bool HasPatch(
            Harmony harmony,
            MethodBase target,
            Type patchType,
            string patchMethod)
        {
            if (harmony == null || target == null)
                return false;

            HarmonyLib.Patches patches = Harmony.GetPatchInfo(target);
            if (patches == null)
                return false;

            IEnumerable<Patch> allPatches = patches.Prefixes;
            allPatches = allPatches
                .Concat(patches.Postfixes)
                .Concat(patches.Transpilers)
                .Concat(patches.Finalizers);
            return allPatches.Any(patch =>
                        patch.owner == harmony.Id &&
                        patch.PatchMethod.DeclaringType == patchType &&
                        patch.PatchMethod.Name == patchMethod);
        }
    }
}
