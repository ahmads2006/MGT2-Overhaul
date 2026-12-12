using System;
using System.Collections;
using System.Reflection;

namespace MGT2_OverhaulMod.Systems.StockMarket.Valuation
{
    /// <summary>
    /// Production implementation of <see cref="IVanillaCompanyDataProvider"/> interacting with vanilla
    /// <c>publisherScript</c> instances.
    /// Provides safe reflection-based dispatch and optional delegate overrides, ensuring zero hard
    /// compile-time coupling between domain logic and game binaries.
    /// </summary>
    public sealed class VanillaCompanyDataProvider : IVanillaCompanyDataProvider, IVanillaAcquisitionSynchronizer
    {
        private const long FallbackDefaultFirmenwert = 30_000_000L;
        private const float FallbackDefaultReputation = 2.5f;

        private readonly Func<int, long> _firmenwertResolver;
        private readonly Func<int, float> _reputationResolver;
        private readonly Func<int, bool> _isPlayerResolver;
        private readonly Func<int, bool> _isActiveResolver;

        public VanillaCompanyDataProvider(
            Func<int, long> firmenwertResolver = null,
            Func<int, float> reputationResolver = null,
            Func<int, bool> isPlayerResolver = null,
            Func<int, bool> isActiveResolver = null)
        {
            _firmenwertResolver = firmenwertResolver;
            _reputationResolver = reputationResolver;
            _isPlayerResolver = isPlayerResolver;
            _isActiveResolver = isActiveResolver;
        }

        /// <inheritdoc />
        public long GetFirmenwert(int companyId)
        {
            if (_firmenwertResolver != null)
                return _firmenwertResolver(companyId);

            object publisher = ResolvePublisherScript(companyId);
            if (publisher != null)
            {
                try
                {
                    MethodInfo method = publisher.GetType().GetMethod("GetFirmenwert", BindingFlags.Public | BindingFlags.Instance);
                    if (method != null)
                    {
                        object result = method.Invoke(publisher, null);
                        if (result is long val)
                            return Math.Max(0L, val);
                        if (result is int valInt)
                            return Math.Max(0L, (long)valInt);
                    }

                    // Fallback to cached field if method not available
                    FieldInfo field = publisher.GetType().GetField("firmenwert", BindingFlags.Public | BindingFlags.Instance);
                    if (field != null)
                    {
                        object fieldVal = field.GetValue(publisher);
                        if (fieldVal is long fLong)
                            return Math.Max(0L, fLong);
                    }
                }
                catch
                {
                    // Fall through to default baseline
                }
            }

            return FallbackDefaultFirmenwert;
        }

        /// <inheritdoc />
        public float GetReputation(int companyId)
        {
            if (_reputationResolver != null)
                return _reputationResolver(companyId);

            object publisher = ResolvePublisherScript(companyId);
            if (publisher != null)
            {
                try
                {
                    FieldInfo field = publisher.GetType().GetField("stars", BindingFlags.Public | BindingFlags.Instance);
                    if (field != null)
                    {
                        object val = field.GetValue(publisher);
                        if (val is float fVal)
                            return Math.Max(0f, Math.Min(5f, fVal));
                    }
                }
                catch
                {
                    // Fall through to default neutral
                }
            }

            return FallbackDefaultReputation;
        }

        /// <inheritdoc />
        public bool IsPlayerCompany(int companyId)
        {
            if (_isPlayerResolver != null)
                return _isPlayerResolver(companyId);

            object publisher = ResolvePublisherScript(companyId);
            if (publisher != null)
            {
                try
                {
                    FieldInfo field = publisher.GetType().GetField("isPlayer", BindingFlags.Public | BindingFlags.Instance);
                    if (field != null)
                    {
                        object val = field.GetValue(publisher);
                        if (val is bool bVal)
                            return bVal;
                    }
                }
                catch
                {
                    // Fall through
                }
            }

            return companyId == 0;
        }

        /// <inheritdoc />
        public bool IsCompanyActive(int companyId)
        {
            if (_isActiveResolver != null)
                return _isActiveResolver(companyId);

            object publisher = ResolvePublisherScript(companyId);
            if (publisher != null)
            {
                try
                {
                    // Check isUnlocked and !tf_geschlossen
                    FieldInfo unlockedField = publisher.GetType().GetField("isUnlocked", BindingFlags.Public | BindingFlags.Instance);
                    FieldInfo closedField = publisher.GetType().GetField("tf_geschlossen", BindingFlags.Public | BindingFlags.Instance);

                    bool isUnlocked = unlockedField == null || (bool)unlockedField.GetValue(publisher);
                    bool isClosed = closedField != null && (bool)closedField.GetValue(publisher);

                    return isUnlocked && !isClosed;
                }
                catch
                {
                    // Fall through
                }
            }

            return true;
        }

        /// <inheritdoc />
        public bool TrySetPlayerCompanyOwner(int companyId, int playerOwnerId, out string errorReason)
        {
            if (companyId < 0)
            {
                errorReason = $"Invalid vanilla company ID {companyId}.";
                return false;
            }

            if (playerOwnerId < 0)
            {
                errorReason = $"Invalid player owner ID {playerOwnerId}.";
                return false;
            }

            object publisher = ResolvePublisherScript(companyId);
            if (publisher == null)
            {
                errorReason = $"Vanilla publisher reference for company {companyId} is unavailable.";
                return false;
            }

            try
            {
                Type type = publisher.GetType();
                FieldInfo playerField = type.GetField("isPlayer", BindingFlags.Public | BindingFlags.Instance);
                if (playerField == null || !(playerField.GetValue(publisher) is bool isPlayer))
                {
                    errorReason = $"Vanilla publisher {companyId} has no valid player-company flag.";
                    return false;
                }

                if (isPlayer)
                {
                    errorReason = $"Vanilla company {companyId} is already the player's own company, not an NPC acquisition target.";
                    return false;
                }

                FieldInfo ownerField = type.GetField("ownerID", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo setter = type.GetMethod("SetAsTochterfirma", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(int) }, null);
                if (ownerField == null || setter == null)
                {
                    errorReason = $"Vanilla publisher {companyId} lacks the verified ownership field or setter.";
                    return false;
                }

                if (!(ownerField.GetValue(publisher) is int currentOwnerId))
                {
                    errorReason = $"Vanilla publisher {companyId} has an invalid owner ID.";
                    return false;
                }

                if (currentOwnerId != playerOwnerId)
                    setter.Invoke(publisher, new object[] { playerOwnerId });

                if (!(ownerField.GetValue(publisher) is int updatedOwnerId) || updatedOwnerId != playerOwnerId)
                {
                    errorReason = $"Vanilla publisher {companyId} did not retain player owner ID {playerOwnerId}.";
                    return false;
                }

                errorReason = null;
                return true;
            }
            catch (TargetInvocationException ex)
            {
                errorReason = $"Vanilla ownership setter failed: {(ex.InnerException ?? ex).Message}";
                return false;
            }
            catch (Exception ex)
            {
                errorReason = $"Unable to synchronize vanilla ownership: {ex.Message}";
                return false;
            }
        }

        private static object ResolvePublisherScript(int companyId)
        {
            try
            {
                Type goType = Type.GetType("UnityEngine.GameObject, UnityEngine.CoreModule")
                           ?? Type.GetType("UnityEngine.GameObject, UnityEngine");
                if (goType == null) return null;

                MethodInfo findMethod = goType.GetMethod("Find", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                if (findMethod == null) return null;

                object mainObj = findMethod.Invoke(null, new object[] { "Main" });
                if (mainObj == null) return null;

                MethodInfo getComp = goType.GetMethod("GetComponent", new[] { typeof(string) });
                object mainScript = getComp?.Invoke(mainObj, new object[] { "mainScript" });
                if (mainScript == null) return null;

                FieldInfo pubArrayField = mainScript.GetType().GetField("arrayPublisherScripts", BindingFlags.Public | BindingFlags.Instance);
                if (pubArrayField == null) return null;

                IEnumerable array = pubArrayField.GetValue(mainScript) as IEnumerable;
                if (array == null) return null;

                foreach (object item in array)
                {
                    if (item == null) continue;
                    FieldInfo myIdField = item.GetType().GetField("myID", BindingFlags.Public | BindingFlags.Instance);
                    if (myIdField != null && myIdField.GetValue(item) is int id && id == companyId)
                    {
                        return item;
                    }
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
