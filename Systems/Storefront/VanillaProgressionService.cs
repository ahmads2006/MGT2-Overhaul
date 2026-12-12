using System;
using System.Reflection;

namespace MGT2_OverhaulMod.Systems.Storefront
{
    /// <summary>
    /// Production implementation of <see cref="IProgressionService"/> interacting with vanilla
    /// <c>mainScript</c> and <c>unlockScript</c>.
    /// Provides reflection-based dispatch and optional delegate overrides, ensuring zero hard
    /// compile-time coupling between domain logic and game binaries.
    /// </summary>
    public sealed class VanillaProgressionService : IProgressionService
    {
        /// <summary>The calendar year when digital sales/storefronts become available in MGT2.</summary>
        public const int DigitalEraUnlockYear = 2003;

        /// <summary>The calendar month (February) when digital sales/storefronts become available.</summary>
        public const int DigitalEraUnlockMonth = 2;

        /// <summary>Vanilla unlock array index for online/digital sales.</summary>
        public const int DigitalEraVanillaUnlockId = 59;

        private readonly Func<bool> _unlockedOverride;
        private readonly Func<int, int, bool> _dateUnlockedOverride;
        private readonly Func<int> _yearResolver;
        private readonly Func<int> _monthResolver;

        public VanillaProgressionService(
            Func<bool> unlockedOverride = null,
            Func<int, int, bool> dateUnlockedOverride = null,
            Func<int> yearResolver = null,
            Func<int> monthResolver = null)
        {
            _unlockedOverride = unlockedOverride;
            _dateUnlockedOverride = dateUnlockedOverride;
            _yearResolver = yearResolver;
            _monthResolver = monthResolver;
        }

        private static object ResolveMainScript()
        {
            try
            {
                Type goType = Type.GetType("UnityEngine.GameObject, UnityEngine.CoreModule")
                           ?? Type.GetType("UnityEngine.GameObject, UnityEngine");
                if (goType == null) return null;

                MethodInfo findMethod = goType.GetMethod("Find", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                if (findMethod == null) return null;

                object mainObj = findMethod.Invoke(null, new object[] { "Main" });
                if (mainObj != null)
                {
                    MethodInfo getComp = goType.GetMethod("GetComponent", new[] { typeof(string) });
                    return getComp?.Invoke(mainObj, new object[] { "mainScript" });
                }
                return null;
            }
            catch
            {
                return null;
            }
        }

        /// <inheritdoc />
        public bool IsDigitalStorefrontUnlocked(int year, int month)
        {
            if (_dateUnlockedOverride != null)
                return _dateUnlockedOverride(year, month);

            return year > DigitalEraUnlockYear || (year == DigitalEraUnlockYear && month >= DigitalEraUnlockMonth);
        }

        /// <inheritdoc />
        public bool IsDigitalStorefrontUnlocked()
        {
            if (_unlockedOverride != null)
                return _unlockedOverride();

            var ms = ResolveMainScript();
            if (ms != null)
            {
                try
                {
                    // Check vanilla unlockScript.Get(59)
                    var unlockField = ms.GetType().GetField("unlock_", BindingFlags.Public | BindingFlags.Instance);
                    var unlockObj = unlockField?.GetValue(ms);
                    if (unlockObj != null)
                    {
                        var getMethod = unlockObj.GetType().GetMethod("Get", new[] { typeof(int) });
                        if (getMethod != null)
                        {
                            object res = getMethod.Invoke(unlockObj, new object[] { DigitalEraVanillaUnlockId });
                            if (res is bool isUnlocked)
                                return isUnlocked;
                        }
                    }
                }
                catch
                {
                    // Fall back to calendar fields if reflection on unlockScript fails
                }

                int year = GetCurrentYear();
                int month = GetCurrentMonth();
                return IsDigitalStorefrontUnlocked(year, month);
            }

            // Headless/fallback: check date resolvers
            return IsDigitalStorefrontUnlocked(GetCurrentYear(), GetCurrentMonth());
        }

        /// <inheritdoc />
        public int GetCurrentYear()
        {
            if (_yearResolver != null)
                return _yearResolver();

            var ms = ResolveMainScript();
            if (ms != null)
            {
                try
                {
                    var field = ms.GetType().GetField("year", BindingFlags.Public | BindingFlags.Instance);
                    if (field != null && field.GetValue(ms) is int y)
                        return y;
                }
                catch { }
            }

            return 1976;
        }

        /// <inheritdoc />
        public int GetCurrentMonth()
        {
            if (_monthResolver != null)
                return _monthResolver();

            var ms = ResolveMainScript();
            if (ms != null)
            {
                try
                {
                    var field = ms.GetType().GetField("month", BindingFlags.Public | BindingFlags.Instance);
                    if (field != null && field.GetValue(ms) is int m)
                        return m;
                }
                catch { }
            }

            return 1;
        }
    }
}

