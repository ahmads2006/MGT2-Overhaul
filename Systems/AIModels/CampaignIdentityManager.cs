using System;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Core.Persistence;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class CampaignIdentityManager :
        IModSystem,
        IModSaveData,
        ISaveLoadLifecycleParticipant
    {
        public const int LegacyPayloadVersion = 1;
        public const int CurrentPayloadVersion = 2;
        private readonly object _lock = new object();
        private readonly Func<PlayerCompanyIdentityValidationResult> _companyResolver;
        private readonly Func<Guid> _guidFactory;
        private AIModelManager _modelManager;
        private AIStudioAssignmentManager _aiStudioAssignments;
        private JToken _preservedAIStudioPayload;
        private AIStudioRestorationResult _lastAIStudioRestorationResult;

        private Guid? _campaignId;
        private Guid? _boundCampaignId;
        private SaveIdentity _boundSaveIdentity;
        private SaveIdentity _pendingLoadIdentity;
        private JToken _invalidPayload;
        private JToken _preservedPayload;
        private JToken _sameSavePreservedPayload;
        private AIModelManager.AIModelManagerState _preLoadModelState;
        private AIModelManager.PreparedPublication _preLoadModelPublication;
        private AIStudioAssignmentManager.PreparedPublication _preLoadStudioPublication;
        private Guid? _preLoadCampaignId;
        private JToken _preLoadPreservedPayload;
        private JToken _preLoadAIStudioPayload;
        private bool _preLoadSnapshotAvailable;
        private bool _identityMissing = true;
        private bool _loadAllowsLegacyGeneration = true;
        private Guid? _expectedCampaignIdForSameSave;
        private bool _sameSaveLoadGuard;

        public CampaignIdentityManager(
            Func<PlayerCompanyIdentityValidationResult> companyResolver = null,
            Func<Guid> guidFactory = null)
        {
            _companyResolver = companyResolver ?? VanillaPlayerCompanyIdentityResolver.Resolve;
            _guidFactory = guidFactory ?? Guid.NewGuid;
        }

        public string Id => "AIModels.CampaignIdentity";
        public string Name => "AI Model Campaign Identity";
        public int Priority => -10;
        public string SaveKey => "AIModels";

        public Guid? CampaignId
        {
            get
            {
                lock (_lock)
                    return _campaignId;
            }
        }

        public AIStudioRestorationResult LastAIStudioRestorationResult
        {
            get
            {
                lock (_lock)
                    return _lastAIStudioRestorationResult;
            }
        }

        internal AIStudioAssignmentManager AttachedAIStudioAssignmentManager
        {
            get
            {
                lock (_lock)
                    return _aiStudioAssignments;
            }
        }

        public void AttachModelManager(AIModelManager modelManager)
        {
            if (modelManager == null)
                throw new ArgumentNullException(nameof(modelManager));
            lock (_lock)
            {
                if (_modelManager != null && !ReferenceEquals(_modelManager, modelManager))
                    throw new InvalidOperationException("An AI model manager is already attached.");
                _modelManager = modelManager;
            }
        }

        public void AttachAIStudioAssignmentManager(
            AIStudioAssignmentManager assignmentManager)
        {
            if (assignmentManager == null)
                throw new ArgumentNullException(nameof(assignmentManager));
            lock (_lock)
            {
                if (_aiStudioAssignments != null &&
                    !ReferenceEquals(_aiStudioAssignments, assignmentManager))
                    throw new InvalidOperationException(
                        "An AI Studio assignment manager is already attached.");
                _aiStudioAssignments = assignmentManager;
            }
        }

        public void Initialize()
        {
        }

        public void OnNewGame()
        {
            lock (_lock)
            {
                _expectedCampaignIdForSameSave = null;
                _sameSaveLoadGuard = false;
                _boundCampaignId = null;
                _boundSaveIdentity = null;
                _pendingLoadIdentity = null;
                _invalidPayload = null;
                _preservedPayload = null;
                _sameSavePreservedPayload = null;
                _preservedAIStudioPayload = null;
                _lastAIStudioRestorationResult = null;
                ClearPreLoadSnapshot_NoLock();
                _identityMissing = false;
                _loadAllowsLegacyGeneration = true;
                if (!_campaignId.HasValue)
                    _campaignId = CreateCampaignId();
                _boundCampaignId = _campaignId;
                ResetRuntimeState_NoLock();
            }
        }

        public void OnSaveLoaded()
        {
            lock (_lock)
            {
                if (_invalidPayload != null)
                {
                    _expectedCampaignIdForSameSave = null;
                    _sameSaveLoadGuard = false;
                    _pendingLoadIdentity = null;
                    return;
                }

                if (_campaignId.HasValue)
                {
                    if (_modelManager != null && _loadAllowsLegacyGeneration)
                    {
                        // Model state is staged and validated in LoadData before it is published.
                    }
                    BindToSave_NoLock(_pendingLoadIdentity);
                    _expectedCampaignIdForSameSave = null;
                    _sameSaveLoadGuard = false;
                    _pendingLoadIdentity = null;
                    return;
                }

                if (_identityMissing && _sameSaveLoadGuard)
                {
                    Plugin.Log?.LogError(
                        "[CampaignIdentityManager] Missing campaign identity conflicts with the identity already established for this save. Failing closed.");
                    JToken preservedPayload = _sameSavePreservedPayload?.DeepClone();
                    if (preservedPayload != null)
                    {
                        LoadData(preservedPayload);
                    }
                    if (!_campaignId.HasValue && _expectedCampaignIdForSameSave.HasValue)
                    {
                        _preservedPayload = preservedPayload ?? CreatePayload(
                            _expectedCampaignIdForSameSave.Value,
                            _modelManager != null ? _modelManager.SaveState() : null);
                        _boundCampaignId = _expectedCampaignIdForSameSave;
                    }
                    if (_campaignId.HasValue)
                        BindToSave_NoLock(_pendingLoadIdentity);
                    _sameSavePreservedPayload = null;
                    _expectedCampaignIdForSameSave = null;
                    _sameSaveLoadGuard = false;
                    _pendingLoadIdentity = null;
                    return;
                }

                if (!_loadAllowsLegacyGeneration)
                {
                    Plugin.Log?.LogError(
                        "[CampaignIdentityManager] The sidecar load failed; campaign identity cannot be initialized from an unavailable payload.");
                    _expectedCampaignIdForSameSave = null;
                    _sameSaveLoadGuard = false;
                    _pendingLoadIdentity = null;
                    return;
                }

                PlayerCompanyIdentityValidationResult company;
                try
                {
                    company = _companyResolver();
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[CampaignIdentityManager] Could not verify player company while initializing legacy campaign identity: {ex}");
                    company = null;
                }

                if (company == null || !company.IsAvailable || !company.CompanyId.HasValue)
                {
                    Plugin.Log?.LogWarning(
                        $"[CampaignIdentityManager] Campaign identity remains unavailable because player company context is not verified ({company?.Status.ToString() ?? "missing result"}).");
                    _expectedCampaignIdForSameSave = null;
                    _sameSaveLoadGuard = false;
                    _pendingLoadIdentity = null;
                    return;
                }

                _campaignId = CreateCampaignId();
                _boundCampaignId = _campaignId;
                _preservedPayload = null;
                BindToSave_NoLock(_pendingLoadIdentity);
                _identityMissing = false;
                _expectedCampaignIdForSameSave = null;
                _sameSaveLoadGuard = false;
                Plugin.Log?.LogInfo($"[CampaignIdentityManager] Established campaign identity for a legacy save: {_campaignId.Value:D}.");
            }
        }

        public void OnDayPassed(int day, int month, int year)
        {
        }

        public void OnMonthPassed(int month, int year)
        {
        }

        public void OnSave()
        {
        }

        public void OnShutdown()
        {
        }

        public JToken SaveData()
        {
            lock (_lock)
            {
                if (_invalidPayload != null)
                    return _invalidPayload.DeepClone();

                if (_preservedPayload != null)
                    return _preservedPayload.DeepClone();

                if (!_campaignId.HasValue)
                    return null;

                _aiStudioAssignments?.RefreshProjectLifecycleState();
                return CreatePayload(
                    _campaignId.Value,
                    _modelManager != null
                        ? _modelManager.SaveState(
                            _aiStudioAssignments,
                            _preservedAIStudioPayload)
                        : null);
            }
        }

        public void LoadData(JToken data)
        {
            lock (_lock)
            {
                _lastAIStudioRestorationResult = null;
                _invalidPayload = null;

                if (data == null)
                {
                    _campaignId = null;
                    _preservedAIStudioPayload = null;
                    _preservedPayload = _sameSaveLoadGuard &&
                        _sameSavePreservedPayload != null
                        ? _sameSavePreservedPayload.DeepClone()
                        : null;
                    _identityMissing = true;
                    ResetRuntimeState_NoLock();
                    return;
                }

                _preservedPayload = null;
                _identityMissing = false;

                if (!(data is JObject payload) ||
                    !TryGetPayloadVersion(payload, out int payloadVersion) ||
                    (payloadVersion != CurrentPayloadVersion &&
                     payloadVersion != LegacyPayloadVersion) ||
                    payload["CampaignId"]?.Type != JTokenType.String ||
                    !Guid.TryParseExact((string)payload["CampaignId"], "D", out Guid campaignId) ||
                    campaignId == Guid.Empty)
                {
                    RejectPayload_NoLock(data, "Payload is malformed or has an unsupported version.");
                    return;
                }

                if (_sameSaveLoadGuard &&
                    _expectedCampaignIdForSameSave.HasValue &&
                    _expectedCampaignIdForSameSave.Value != campaignId)
                {
                    RejectPayload_NoLock(data, "Campaign identity conflicts with the identity already established for this save.");
                    return;
                }

                AIModelManager.AIModelManagerState stagedModelState = null;
                try
                {
                    if (_modelManager != null)
                    {
                        int companyId = 0;
                        if (payloadVersion == CurrentPayloadVersion)
                        {
                            PlayerCompanyIdentityValidationResult company =
                                _companyResolver();
                            if (company == null || !company.IsAvailable ||
                                !company.CompanyId.HasValue || company.CompanyId.Value <= 0)
                            {
                                RejectPayload_NoLock(
                                    data,
                                    "Player company identity is unavailable while loading AI model data.");
                                return;
                            }
                            companyId = company.CompanyId.Value;
                            if (!_modelManager.TryStageLoad(
                                payload["ModelData"],
                                campaignId,
                                companyId,
                                out stagedModelState,
                                out string modelDataError,
                                _aiStudioAssignments,
                                out AIStudioRestorationResult studioRestoration))
                            {
                                _lastAIStudioRestorationResult = studioRestoration;
                                RejectPayload_NoLock(
                                    data,
                                    modelDataError ?? "AI model data was rejected.");
                                return;
                            }
                            _lastAIStudioRestorationResult = studioRestoration;
                        }
                        else
                        {
                            stagedModelState = AIModelManager.EmptyState(
                                _modelManager.DefaultComputeCapacity);
                            _lastAIStudioRestorationResult =
                                AIStudioRestorationResult.Success();
                        }
                    }

                    if (stagedModelState != null)
                        PublishState_NoLock(stagedModelState);
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError(
                        $"[CampaignIdentityManager] AIModels candidate construction failed; active state was retained: {ex}");
                    RejectPayload_NoLock(
                        data,
                        "AI model data could not be staged or published.");
                    return;
                }

                _campaignId = campaignId;
                _boundCampaignId = campaignId;
                _preservedAIStudioPayload = null;
                _preservedPayload = null;
                _sameSavePreservedPayload = null;
                _identityMissing = false;
                _expectedCampaignIdForSameSave = null;
                _sameSaveLoadGuard = false;
                ClearPreLoadSnapshot_NoLock();
            }
        }

        public void ResetState()
        {
            lock (_lock)
            {
                _campaignId = null;
                _invalidPayload = null;
                _preservedPayload = null;
                _preservedAIStudioPayload = null;
                _lastAIStudioRestorationResult = null;
                _identityMissing = true;
                _loadAllowsLegacyGeneration = true;
                if (!_sameSaveLoadGuard)
                    _sameSavePreservedPayload = null;
                ResetRuntimeState_NoLock();
            }
        }

        public void BeforeSaveLoad(SaveIdentity targetIdentity, SaveIdentity currentIdentity)
        {
            lock (_lock)
            {
                _pendingLoadIdentity = targetIdentity;
                _sameSaveLoadGuard =
                    targetIdentity != null &&
                    ((currentIdentity != null && targetIdentity.Equals(currentIdentity)) ||
                     (_boundSaveIdentity != null && targetIdentity.Equals(_boundSaveIdentity))) &&
                    (_campaignId.HasValue || _boundCampaignId.HasValue);
                _expectedCampaignIdForSameSave = _sameSaveLoadGuard
                    ? (_campaignId ?? _boundCampaignId)
                    : null;
                _preLoadCampaignId = _campaignId;
                _preLoadPreservedPayload = _preservedPayload?.DeepClone();
                _preLoadAIStudioPayload = _preservedAIStudioPayload?.DeepClone();
                _preLoadModelState = _modelManager != null
                    ? _modelManager.CaptureRollbackState(
                        _aiStudioAssignments,
                        out _preLoadModelPublication)
                    : null;
                _preLoadStudioPublication = _aiStudioAssignments != null
                    ? _aiStudioAssignments.PreparePublication(
                        _preLoadModelState?.AIStudioState ??
                            _aiStudioAssignments.CaptureState())
                    : null;
                _preLoadSnapshotAvailable = true;
                _sameSavePreservedPayload = _sameSaveLoadGuard &&
                    _campaignId.HasValue
                    ? CreatePayload(
                        _campaignId.Value,
                        _modelManager != null && _preLoadModelState != null
                            ? AIModelManagerPersistence.Serialize(
                                _preLoadModelState.WithAIStudio(
                                    _preLoadModelState.AIStudioState,
                                    _preservedAIStudioPayload))
                            : null)
                    : null;
            }
        }

        public void SaveCompleted(SaveIdentity identity, bool succeeded)
        {
            if (!succeeded || identity == null)
                return;

            lock (_lock)
            {
                if (_campaignId.HasValue)
                    BindToSave_NoLock(identity);
                else if (_preservedPayload != null && _boundCampaignId.HasValue)
                    _boundSaveIdentity = identity;
            }
        }

        public void SaveLoadCompleted(SaveIdentity identity, PersistenceResult result)
        {
            lock (_lock)
            {
                if (result != null &&
                    !result.IsSuccess &&
                    result.Status != PersistenceStatus.SidecarNotFound)
                {
                    RestorePreLoadSnapshot_NoLock();
                }
                ClearPreLoadSnapshot_NoLock();
                _loadAllowsLegacyGeneration =
                    result != null &&
                    (result.IsSuccess || result.Status == PersistenceStatus.SidecarNotFound);
            }
        }

        private Guid CreateCampaignId()
        {
            Guid campaignId = _guidFactory();
            if (campaignId == Guid.Empty)
                throw new InvalidOperationException("Campaign identity generator returned an empty GUID.");
            return campaignId;
        }

        private void RejectPayload_NoLock(JToken data, string reason)
        {
            _invalidPayload = data?.DeepClone();
            _identityMissing = false;
            RestorePreLoadSnapshot_NoLock();
            Plugin.Log?.LogError(
                $"[CampaignIdentityManager] {reason} The candidate was rejected; active AIModels state was retained.");
        }

        private void PublishState_NoLock(AIModelManager.AIModelManagerState state)
        {
            AIModelManager.PreparedPublication modelPublication =
                _modelManager?.PreparePublication(state);
            AIStudioAssignmentManager.PreparedPublication studioPublication =
                _aiStudioAssignments?.PreparePublication(state.AIStudioState);
            PublishPrepared_NoLock(modelPublication, studioPublication);
        }

        private void ResetRuntimeState_NoLock()
        {
            AIModelManager.PreparedPublication modelPublication = _modelManager != null
                ? _modelManager.PreparePublication(
                    AIModelManager.EmptyState(_modelManager.DefaultComputeCapacity))
                : null;
            AIStudioAssignmentManager.PreparedPublication studioPublication =
                _aiStudioAssignments?.PreparePublication(
                    AIStudioAssignmentManager.AIStudioAssignmentState.Empty);
            PublishPrepared_NoLock(modelPublication, studioPublication);
        }

        private void PublishPrepared_NoLock(
            AIModelManager.PreparedPublication modelPublication,
            AIStudioAssignmentManager.PreparedPublication studioPublication)
        {
            if (_modelManager != null && _aiStudioAssignments != null)
            {
                lock (_modelManager.SyncRoot)
                {
                    lock (_aiStudioAssignments.SyncRoot)
                    {
                        if (modelPublication != null)
                            _modelManager.PublishPrepared_NoLock(modelPublication);
                        _aiStudioAssignments.PublishPrepared_NoLock(studioPublication);
                    }
                }
                return;
            }

            if (_modelManager != null && modelPublication != null)
            {
                lock (_modelManager.SyncRoot)
                    _modelManager.PublishPrepared_NoLock(modelPublication);
            }
            if (_aiStudioAssignments != null && studioPublication != null)
            {
                lock (_aiStudioAssignments.SyncRoot)
                    _aiStudioAssignments.PublishPrepared_NoLock(studioPublication);
            }
        }

        private void RestorePreLoadSnapshot_NoLock()
        {
            if (!_preLoadSnapshotAvailable)
                return;

            try
            {
                PublishPrepared_NoLock(
                    _preLoadModelPublication,
                    _preLoadStudioPublication);
                _campaignId = _preLoadCampaignId;
                _preservedPayload = _preLoadPreservedPayload?.DeepClone();
                _preservedAIStudioPayload = _preLoadAIStudioPayload?.DeepClone();
                _identityMissing = !_campaignId.HasValue;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError(
                    $"[CampaignIdentityManager] Could not restore the captured pre-load AIModels state: {ex}");
            }
        }

        private void ClearPreLoadSnapshot_NoLock()
        {
            _preLoadModelState = null;
            _preLoadModelPublication = null;
            _preLoadStudioPublication = null;
            _preLoadCampaignId = null;
            _preLoadPreservedPayload = null;
            _preLoadAIStudioPayload = null;
            _preLoadSnapshotAvailable = false;
        }

        private void BindToSave_NoLock(SaveIdentity identity)
        {
            if (identity == null || !_campaignId.HasValue)
                return;

            _boundCampaignId = _campaignId;
            _boundSaveIdentity = identity;
        }

        private static JObject CreatePayload(Guid campaignId, JObject modelData)
        {
            var payload = new JObject
            {
                ["PayloadVersion"] = CurrentPayloadVersion,
                ["CampaignId"] = campaignId.ToString("D")
            };
            if (modelData != null)
                payload["ModelData"] = modelData;
            return payload;
        }

        private static bool TryGetPayloadVersion(JObject payload, out int version)
        {
            version = 0;
            JToken versionToken = payload["PayloadVersion"];
            return versionToken?.Type == JTokenType.Integer &&
                int.TryParse(
                    versionToken.ToString(),
                    System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out version);
        }
    }
}
