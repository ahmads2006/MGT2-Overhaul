using System;
using System.Reflection;
using MGT2_OverhaulMod.Systems.AIResearch.Models;

namespace MGT2_OverhaulMod.Systems.AIResearch
{
    public sealed class VanillaResearchPrerequisiteAdapter : IVanillaResearchPrerequisiteAdapter
    {
        public VanillaUnlockStatus GetUnlockStatus(int vanillaUnlockId, out string reason)
        {
            if (vanillaUnlockId < 0)
            {
                reason = "Vanilla unlock ID cannot be negative.";
                return VanillaUnlockStatus.Unknown;
            }

            try
            {
                object unlock = ResolveUnlockScript();
                if (unlock == null)
                {
                    reason = "Vanilla unlockScript is unavailable.";
                    return VanillaUnlockStatus.Unknown;
                }

                MethodInfo getMethod = unlock.GetType().GetMethod(
                    "Get",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    new[] { typeof(int) },
                    null);
                if (getMethod == null || getMethod.ReturnType != typeof(bool))
                {
                    reason = "Vanilla unlockScript.Get(int) is unavailable or has an incompatible signature.";
                    return VanillaUnlockStatus.Unknown;
                }

                object value = getMethod.Invoke(unlock, new object[] { vanillaUnlockId });
                if (!(value is bool isUnlocked))
                {
                    reason = "Vanilla unlockScript.Get(int) returned no boolean value.";
                    return VanillaUnlockStatus.Unknown;
                }

                reason = null;
                return isUnlocked ? VanillaUnlockStatus.Unlocked : VanillaUnlockStatus.Locked;
            }
            catch (TargetInvocationException ex)
            {
                reason = $"Vanilla unlock lookup failed: {(ex.InnerException ?? ex).GetType().Name}.";
                return VanillaUnlockStatus.Unknown;
            }
            catch (Exception ex)
            {
                reason = $"Vanilla unlock lookup failed: {ex.GetType().Name}.";
                return VanillaUnlockStatus.Unknown;
            }
        }

        public bool TryGetCurrentDate(out ResearchDate currentDate)
        {
            currentDate = default(ResearchDate);
            try
            {
                object main = ResolveMainScript();
                if (main == null)
                    return false;

                FieldInfo yearField = main.GetType().GetField(
                    "year",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                FieldInfo monthField = main.GetType().GetField(
                    "month",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (yearField?.GetValue(main) is int year &&
                    monthField?.GetValue(main) is int month &&
                    year >= 1 && month >= 1 && month <= 12)
                {
                    currentDate = new ResearchDate(year, month);
                    return true;
                }
            }
            catch
            {
                return false;
            }

            return false;
        }

        private static object ResolveUnlockScript()
        {
            object main = ResolveMainScript();
            if (main == null)
                return null;

            FieldInfo unlockField = main.GetType().GetField(
                "unlock_",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return unlockField?.GetValue(main);
        }

        private static object ResolveMainScript()
        {
            Type gameObjectType = Type.GetType("UnityEngine.GameObject, UnityEngine.CoreModule")
                                  ?? Type.GetType("UnityEngine.GameObject, UnityEngine");
            if (gameObjectType == null)
                return null;

            MethodInfo find = gameObjectType.GetMethod(
                "Find",
                BindingFlags.Static | BindingFlags.Public,
                null,
                new[] { typeof(string) },
                null);
            MethodInfo getComponent = gameObjectType.GetMethod("GetComponent", new[] { typeof(string) });
            if (find == null || getComponent == null)
                return null;

            object mainObject = find.Invoke(null, new object[] { "Main" });
            return mainObject == null
                ? null
                : getComponent.Invoke(mainObject, new object[] { "mainScript" });
        }
    }
}
