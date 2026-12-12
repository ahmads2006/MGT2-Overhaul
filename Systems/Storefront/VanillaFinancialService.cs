using System;
using System.Reflection;
using UnityEngine;

namespace MGT2_OverhaulMod.Systems.Storefront
{
    /// <summary>
    /// Production implementation of <see cref="IFinancialService"/> interacting with vanilla <c>mainScript</c>.
    /// Provides safe reflection-based dispatch and optional delegate overrides, ensuring zero hard
    /// compile-time coupling between domain logic and game binaries.
    /// </summary>
    public sealed class VanillaFinancialService : IFinancialService
    {
        private readonly Action<long, int> _payAction;
        private readonly Action<long, int> _earnAction;
        private readonly Func<int> _playerDevIdResolver;

        public VanillaFinancialService(
            Action<long, int> payAction = null,
            Action<long, int> earnAction = null,
            Func<int> playerDevIdResolver = null)
        {
            _payAction = payAction;
            _earnAction = earnAction;
            _playerDevIdResolver = playerDevIdResolver;
        }

        private object ResolveMainScript()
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

        public void Pay(long amount, int category)
        {
            if (amount <= 0) return;

            if (_payAction != null)
            {
                _payAction(amount, category);
                return;
            }

            var ms = ResolveMainScript();
            if (ms != null)
            {
                var method = ms.GetType().GetMethod("Pay", BindingFlags.Public | BindingFlags.Instance);
                method?.Invoke(ms, new object[] { amount, category });
            }
            else
            {
                Plugin.Log?.LogWarning($"[VanillaFinancialService] Unable to resolve mainScript to execute Pay({amount}, {category}).");
            }
        }

        public void Earn(long amount, int category)
        {
            if (amount <= 0) return;

            if (_earnAction != null)
            {
                _earnAction(amount, category);
                return;
            }

            var ms = ResolveMainScript();
            if (ms != null)
            {
                var method = ms.GetType().GetMethod("Earn", BindingFlags.Public | BindingFlags.Instance);
                method?.Invoke(ms, new object[] { amount, category });
            }
            else
            {
                Plugin.Log?.LogWarning($"[VanillaFinancialService] Unable to resolve mainScript to execute Earn({amount}, {category}).");
            }
        }

        public int GetPlayerDeveloperId()
        {
            if (_playerDevIdResolver != null)
            {
                return _playerDevIdResolver();
            }

            var ms = ResolveMainScript();
            if (ms != null)
            {
                var field = ms.GetType().GetField("myID", BindingFlags.Public | BindingFlags.Instance);
                if (field != null)
                {
                    return (int)field.GetValue(ms);
                }
            }

            return 1;
        }
    }
}
