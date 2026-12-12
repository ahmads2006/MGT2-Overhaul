using System;
using System.Reflection;

namespace MGT2_OverhaulMod.Systems.StockMarket.Trading
{
    /// <summary>
    /// Production implementation of <see cref="IStockFinancialService"/> interacting with vanilla <c>mainScript</c>.
    /// Uses reflection and delegate overrides for decoupled execution and testability.
    /// </summary>
    public sealed class VanillaStockFinancialService : IStockFinancialService
    {
        private readonly Func<long> _moneyResolver;
        private readonly Action<long, int> _payAction;
        private readonly Action<long, int> _earnAction;
        private readonly Func<int> _playerDevIdResolver;
        private readonly Action<int, long, bool> _capitalCreditAction;

        public VanillaStockFinancialService(
            Func<long> moneyResolver = null,
            Action<long, int> payAction = null,
            Action<long, int> earnAction = null,
            Func<int> playerDevIdResolver = null,
            Action<int, long, bool> capitalCreditAction = null)
        {
            _moneyResolver = moneyResolver;
            _payAction = payAction;
            _earnAction = earnAction;
            _playerDevIdResolver = playerDevIdResolver;
            _capitalCreditAction = capitalCreditAction;
        }

        public long GetPlayerMoney()
        {
            if (_moneyResolver != null)
                return _moneyResolver();

            var ms = ResolveMainScript();
            if (ms != null)
            {
                try
                {
                    FieldInfo field = ms.GetType().GetField("money", BindingFlags.Public | BindingFlags.Instance);
                    if (field != null && field.GetValue(ms) is long moneyVal)
                    {
                        return moneyVal;
                    }
                }
                catch
                {
                    // Fall through
                }
            }

            return 0L;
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
                try
                {
                    MethodInfo method = ms.GetType().GetMethod("Pay", BindingFlags.Public | BindingFlags.Instance);
                    method?.Invoke(ms, new object[] { amount, category });
                }
                catch
                {
                    // Fall through
                }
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
                try
                {
                    MethodInfo method = ms.GetType().GetMethod("Earn", BindingFlags.Public | BindingFlags.Instance);
                    method?.Invoke(ms, new object[] { amount, category });
                }
                catch
                {
                    // Fall through
                }
            }
        }

        public int GetPlayerDeveloperId()
        {
            if (_playerDevIdResolver != null)
                return _playerDevIdResolver();

            var ms = ResolveMainScript();
            if (ms != null)
            {
                try
                {
                    FieldInfo field = ms.GetType().GetField("myID", BindingFlags.Public | BindingFlags.Instance);
                    if (field != null && field.GetValue(ms) is int id)
                    {
                        return id;
                    }
                }
                catch
                {
                    // Fall through
                }
            }

            return 1;
        }

        public void CreditCompanyCapital(int companyId, long amount, bool isPlayerOwned)
        {
            if (amount <= 0) return;

            if (_capitalCreditAction != null)
            {
                _capitalCreditAction(companyId, amount, isPlayerOwned);
                return;
            }

            if (isPlayerOwned)
            {
                // Credit company capital to player studio funds under Category 1 (Investment income)
                Earn(amount, 1);
            }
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
    }
}

