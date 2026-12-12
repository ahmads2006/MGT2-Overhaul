using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIStudioAssignmentManager
    {
        private readonly object _lock = new object();
        private readonly AIStudioEligibilityValidator _validator;
        private Dictionary<AIStudioProjectKey, AIStudioProjectBinding> _bindings =
            new Dictionary<AIStudioProjectKey, AIStudioProjectBinding>();
        private Dictionary<AssignmentKey, AIStudioModelAssignment> _assignments =
            new Dictionary<AssignmentKey, AIStudioModelAssignment>();
        private int _assignmentSequence;

        public AIStudioAssignmentManager(AIStudioEligibilityValidator validator)
        {
            _validator = validator ??
                throw new ArgumentNullException(nameof(validator));
        }

        internal object SyncRoot => _lock;

        internal AIStudioAssignmentState CaptureState()
        {
            lock (_lock)
                return CaptureState_NoLock();
        }

        internal AIStudioAssignmentState CaptureState_NoLock()
        {
            return new AIStudioAssignmentState(
                _bindings.Values.ToArray(),
                _assignments.Values.ToArray(),
                _assignmentSequence);
        }

        internal void RefreshProjectLifecycleState()
        {
            AIStudioProjectBinding[] activeBindings;
            lock (_lock)
            {
                activeBindings = _bindings.Values
                    .Where(binding => binding.IsActive)
                    .ToArray();
            }

            foreach (AIStudioProjectBinding binding in activeBindings)
            {
                AIStudioProjectKey key = binding.Key;
                if (!_validator.TryValidateProject(
                    key.VanillaGameId,
                    requireInDevelopment: false,
                    out AIStudioProjectKey liveKey,
                    out AIStudioProjectResolution resolution,
                    out AIStudioOperationStatus status,
                    out string error))
                {
                    Plugin.Log?.LogWarning(
                        $"[AIStudioAssignmentManager] Could not refresh lifecycle for binding '{binding.BindingId}': " +
                        $"{status}: {error}");
                    continue;
                }

                if (liveKey != key)
                {
                    Plugin.Log?.LogWarning(
                        $"[AIStudioAssignmentManager] Project identity changed while refreshing binding '{binding.BindingId}'.");
                    continue;
                }

                if (resolution.Status == AIStudioProjectStatus.Released ||
                    resolution.Status == AIStudioProjectStatus.Shelved)
                {
                    MarkBindingInactive(key);
                }
            }
        }

        internal void ResetState()
        {
            lock (_lock)
            {
                _bindings = new Dictionary<AIStudioProjectKey, AIStudioProjectBinding>();
                _assignments = new Dictionary<AssignmentKey, AIStudioModelAssignment>();
                _assignmentSequence = 0;
            }
        }

        internal void PublishState(AIStudioAssignmentState state)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));

            PreparedPublication prepared = PreparePublication(state);
            lock (_lock)
                PublishPrepared_NoLock(prepared);
        }

        internal PreparedPublication PreparePublication(AIStudioAssignmentState state)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            return new PreparedPublication(
                state.Bindings.ToDictionary(binding => binding.Key),
                state.Assignments.ToDictionary(
                    assignment => new AssignmentKey(
                        assignment.ProjectKey,
                        assignment.WorkCategory)),
                state.AssignmentSequence);
        }

        internal void PublishPrepared_NoLock(PreparedPublication prepared)
        {
            _bindings = prepared.Bindings;
            _assignments = prepared.Assignments;
            _assignmentSequence = prepared.AssignmentSequence;
        }

        internal bool TryStageRestore(
            JToken token,
            Guid campaignId,
            int companyId,
            IReadOnlyCollection<AIModel> models,
            out AIStudioAssignmentState state,
            out AIStudioRestorationResult result)
        {
            state = AIStudioAssignmentState.Empty;
            result = null;
            if (token == null || token.Type == JTokenType.Null)
            {
                result = AIStudioRestorationResult.Success();
                return true;
            }

            if (!(token is JObject root) ||
                !TryReadInt(root, "StateVersion", out int schemaVersion) ||
                (schemaVersion != 1 && schemaVersion != 2) ||
                !TryReadInt(root, "AssignmentSequence", out int sequence) ||
                sequence < 0 ||
                !(root["ProjectBindings"] is JArray bindingTokens) ||
                !(root["ModelAssignments"] is JArray assignmentTokens))
            {
                result = AIStudioRestorationResult.Failure(
                    AIStudioRestorationStatus.MalformedPayload,
                    "AI Studio data is malformed or has an unsupported schema version.");
                return false;
            }

            if (campaignId == Guid.Empty || companyId <= 0 || models == null)
            {
                result = AIStudioRestorationResult.Failure(
                    AIStudioRestorationStatus.IdentityMismatch,
                    "AI Studio restore context or staged model collection is invalid.");
                return false;
            }

            var stagedBindings = new Dictionary<AIStudioProjectKey, AIStudioProjectBinding>();
            var bindingIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (JToken bindingToken in bindingTokens)
            {
                if (!(bindingToken is JObject bindingData) ||
                    !TryReadGuid(bindingData, "CampaignId", out Guid savedCampaignId) ||
                    !TryReadInt(bindingData, "OwnerCompanyId", out int savedCompanyId) ||
                    !TryReadInt(bindingData, "VanillaGameId", out int gameId) ||
                    !TryReadString(bindingData, "BindingId", out string bindingId) ||
                    !TryReadString(bindingData, "ProjectStatusSnapshot", out string statusName) ||
                    !Enum.TryParse(statusName, false, out AIStudioProjectStatus savedStatus) ||
                    !Enum.IsDefined(typeof(AIStudioProjectStatus), savedStatus) ||
                    savedStatus != AIStudioProjectStatus.InDevelopment)
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.MalformedPayload,
                        "AI Studio project binding contains malformed identity or status metadata.");
                    return false;
                }

                bool savedIsActive = true;
                if (schemaVersion >= 2 &&
                    !TryReadBool(bindingData, "IsActive", out savedIsActive))
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.MalformedPayload,
                        "AI Studio project binding is missing its lifecycle state.");
                    return false;
                }

                if (savedCampaignId != campaignId || savedCompanyId != companyId)
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.IdentityMismatch,
                        $"AI Studio binding for vanilla game {gameId} belongs to another campaign or company.");
                    return false;
                }

                AIStudioProjectKey key;
                try
                {
                    key = new AIStudioProjectKey(savedCampaignId, savedCompanyId, gameId);
                }
                catch (ArgumentException ex)
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.MalformedPayload,
                        $"AI Studio project binding identity is invalid: {ex.Message}");
                    return false;
                }

                if (!_validator.TryValidateProject(
                    gameId,
                    requireInDevelopment: false,
                    out AIStudioProjectKey liveKey,
                    out AIStudioProjectResolution liveResolution,
                    out AIStudioOperationStatus projectStatus,
                    out string projectError))
                {
                    result = AIStudioRestorationResult.Failure(
                        MapProjectStatus(projectStatus),
                        $"AI Studio binding '{bindingId}' failed live project validation: {projectError}");
                    return false;
                }
                if (liveKey != key)
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.IdentityMismatch,
                        $"AI Studio binding '{bindingId}' resolved to a different campaign/company/game identity.");
                    return false;
                }

                bool isActive = savedIsActive &&
                    liveResolution.Status == AIStudioProjectStatus.InDevelopment;
                var binding = new AIStudioProjectBinding(
                    key,
                    savedStatus,
                    isActive);
                if (!string.Equals(binding.BindingId, bindingId, StringComparison.Ordinal) ||
                    !bindingIds.Add(bindingId) ||
                    !stagedBindings.TryAddCompat(key, binding))
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.DuplicateIdentity,
                        $"AI Studio project binding identity '{bindingId}' is duplicated or conflicting.");
                    return false;
                }
            }

            var modelsById = new Dictionary<string, AIModel>(StringComparer.Ordinal);
            foreach (AIModel model in models)
            {
                if (model == null || !modelsById.TryAddCompat(model.ModelId, model))
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.ModelUnavailable,
                        "The staged AI model collection contains a null or duplicate model identity.");
                    return false;
                }
            }

            var stagedAssignments = new Dictionary<AssignmentKey, AIStudioModelAssignment>();
            var assignmentIds = new HashSet<string>(StringComparer.Ordinal);
            int largestAssignmentSequence = 0;
            foreach (JToken assignmentToken in assignmentTokens)
            {
                if (!(assignmentToken is JObject assignmentData) ||
                    !TryReadGuid(assignmentData, "CampaignId", out Guid savedCampaignId) ||
                    !TryReadInt(assignmentData, "OwnerCompanyId", out int savedCompanyId) ||
                    !TryReadInt(assignmentData, "VanillaGameId", out int gameId) ||
                    !TryReadString(assignmentData, "AssignmentId", out string assignmentId) ||
                    !TryReadString(assignmentData, "ModelId", out string modelId) ||
                    !TryReadString(assignmentData, "VersionId", out string versionId) ||
                    !TryReadString(assignmentData, "SpecializationId", out string specializationId) ||
                    !TryReadString(assignmentData, "WorkCategory", out string categoryName) ||
                    !Enum.TryParse(categoryName, false, out AIStudioWorkCategory workCategory) ||
                    !Enum.IsDefined(typeof(AIStudioWorkCategory), workCategory) ||
                    !TryReadInt(assignmentData, "Revision", out int revision) ||
                    revision <= 0)
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.MalformedPayload,
                        "AI Studio model assignment contains malformed identity, version, workflow, or revision data.");
                    return false;
                }

                if (savedCampaignId != campaignId || savedCompanyId != companyId)
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.IdentityMismatch,
                        $"AI Studio assignment '{assignmentId}' belongs to another campaign or company.");
                    return false;
                }

                if (!TryParseAssignmentSequence(assignmentId, out int assignmentSequence) ||
                    assignmentSequence > sequence ||
                    !assignmentIds.Add(assignmentId))
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.DuplicateIdentity,
                        $"AI Studio assignment identity '{assignmentId}' is invalid, duplicated, or beyond its sequence.");
                    return false;
                }
                largestAssignmentSequence = Math.Max(largestAssignmentSequence, assignmentSequence);

                AIStudioProjectKey key;
                try
                {
                    key = new AIStudioProjectKey(savedCampaignId, savedCompanyId, gameId);
                }
                catch (ArgumentException ex)
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.MalformedPayload,
                        $"AI Studio assignment project identity is invalid: {ex.Message}");
                    return false;
                }

                if (!stagedBindings.ContainsKey(key))
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.ProjectUnavailable,
                        $"AI Studio assignment '{assignmentId}' has no matching project binding.");
                    return false;
                }
                if (!modelsById.TryGetValue(modelId, out AIModel model))
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.ModelUnavailable,
                        $"AI Studio assignment '{assignmentId}' references missing model '{modelId}'.");
                    return false;
                }
                if (!_validator.TryValidateModelVersion(
                    model,
                    versionId,
                    workCategory,
                    PlayerCompanyContextResult.AvailableFor(campaignId, companyId),
                    out _,
                    out _,
                    out AIStudioOperationStatus modelStatus,
                    out string modelError))
                {
                    result = AIStudioRestorationResult.Failure(
                        MapModelStatus(modelStatus),
                        $"AI Studio assignment '{assignmentId}' failed exact-version validation: {modelError}");
                    return false;
                }
                if (!string.Equals(model.TypeId, specializationId, StringComparison.Ordinal))
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.UnsupportedWorkflow,
                        $"AI Studio assignment '{assignmentId}' specialization does not match model '{modelId}'.");
                    return false;
                }

                AIStudioModelAssignment assignment;
                try
                {
                    assignment = new AIStudioModelAssignment(
                        assignmentId,
                        key,
                        modelId,
                        versionId,
                        specializationId,
                        workCategory,
                        revision);
                }
                catch (ArgumentException ex)
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.MalformedPayload,
                        $"AI Studio assignment '{assignmentId}' is invalid: {ex.Message}");
                    return false;
                }

                if (!stagedAssignments.TryAddCompat(
                    new AssignmentKey(key, workCategory),
                    assignment))
                {
                    result = AIStudioRestorationResult.Failure(
                        AIStudioRestorationStatus.DuplicateIdentity,
                        $"AI Studio has more than one assignment for game {gameId} and workflow {workCategory}.");
                    return false;
                }
            }

            if (largestAssignmentSequence > sequence)
            {
                result = AIStudioRestorationResult.Failure(
                    AIStudioRestorationStatus.MalformedPayload,
                    "AI Studio assignment sequence is lower than a persisted assignment identity.");
                return false;
            }

            state = new AIStudioAssignmentState(
                stagedBindings.Values.ToArray(),
                stagedAssignments.Values.ToArray(),
                sequence);
            result = AIStudioRestorationResult.Success();
            return true;
        }

        internal static JObject SerializeState(AIStudioAssignmentState state)
        {
            state = state ?? AIStudioAssignmentState.Empty;
            return new JObject
            {
                ["StateVersion"] = 2,
                ["AssignmentSequence"] = state.AssignmentSequence,
                ["ProjectBindings"] = new JArray(state.Bindings
                    .OrderBy(binding => binding.CampaignId)
                    .ThenBy(binding => binding.OwnerCompanyId)
                    .ThenBy(binding => binding.VanillaGameId)
                    .Select(binding => new JObject
                    {
                        ["CampaignId"] = binding.CampaignId.ToString("D"),
                        ["OwnerCompanyId"] = binding.OwnerCompanyId,
                        ["VanillaGameId"] = binding.VanillaGameId,
                        ["BindingId"] = binding.BindingId,
                        ["ProjectStatusSnapshot"] = binding.ProjectStatusSnapshot.ToString(),
                        ["IsActive"] = binding.IsActive
                    })),
                ["ModelAssignments"] = new JArray(state.Assignments
                    .OrderBy(assignment => assignment.CampaignId)
                    .ThenBy(assignment => assignment.OwnerCompanyId)
                    .ThenBy(assignment => assignment.VanillaGameId)
                    .ThenBy(assignment => assignment.WorkCategory)
                    .Select(assignment => new JObject
                    {
                        ["CampaignId"] = assignment.CampaignId.ToString("D"),
                        ["OwnerCompanyId"] = assignment.OwnerCompanyId,
                        ["VanillaGameId"] = assignment.VanillaGameId,
                        ["AssignmentId"] = assignment.AssignmentId,
                        ["ModelId"] = assignment.ModelId,
                        ["VersionId"] = assignment.VersionId,
                        ["SpecializationId"] = assignment.SpecializationId,
                        ["WorkCategory"] = assignment.WorkCategory.ToString(),
                        ["Revision"] = assignment.Revision
                    }))
            };
        }

        private static bool TryParseAssignmentSequence(string assignmentId, out int sequence)
        {
            sequence = 0;
            const string prefix = "ai-studio-assignment-";
            return assignmentId != null &&
                assignmentId.StartsWith(prefix, StringComparison.Ordinal) &&
                int.TryParse(
                    assignmentId.Substring(prefix.Length),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out sequence) &&
                sequence > 0;
        }

        private static AIStudioRestorationStatus MapProjectStatus(AIStudioOperationStatus status)
        {
            if (status == AIStudioOperationStatus.IdentityMismatch)
                return AIStudioRestorationStatus.IdentityMismatch;
            if (status == AIStudioOperationStatus.ProjectNotEligible)
                return AIStudioRestorationStatus.ProjectNotEligible;
            return AIStudioRestorationStatus.ProjectUnavailable;
        }

        private static AIStudioRestorationStatus MapModelStatus(AIStudioOperationStatus status)
        {
            switch (status)
            {
                case AIStudioOperationStatus.IdentityMismatch:
                    return AIStudioRestorationStatus.IdentityMismatch;
                case AIStudioOperationStatus.VersionUnavailable:
                    return AIStudioRestorationStatus.VersionUnavailable;
                case AIStudioOperationStatus.UnsupportedWorkflow:
                    return AIStudioRestorationStatus.UnsupportedWorkflow;
                default:
                    return AIStudioRestorationStatus.ModelUnavailable;
            }
        }

        private static bool TryReadString(JObject data, string key, out string value)
        {
            value = null;
            if (data[key]?.Type != JTokenType.String)
                return false;
            value = (string)data[key];
            return !string.IsNullOrWhiteSpace(value);
        }

        private static bool TryReadInt(JObject data, string key, out int value)
        {
            value = 0;
            return data[key]?.Type == JTokenType.Integer &&
                int.TryParse(
                    data[key].ToString(),
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out value);
        }

        private static bool TryReadBool(JObject data, string key, out bool value)
        {
            value = false;
            if (data[key]?.Type != JTokenType.Boolean)
                return false;
            value = (bool)data[key];
            return true;
        }

        private static bool TryReadGuid(JObject data, string key, out Guid value)
        {
            value = Guid.Empty;
            return data[key]?.Type == JTokenType.String &&
                Guid.TryParseExact((string)data[key], "D", out value) &&
                value != Guid.Empty;
        }

        public AIStudioOperationResult<AIStudioProjectBinding> BindProject(int vanillaGameId)
        {
            if (!_validator.TryValidateProject(
                vanillaGameId,
                requireInDevelopment: false,
                out AIStudioProjectKey key,
                out AIStudioProjectResolution resolution,
                out AIStudioOperationStatus status,
                out string error))
            {
                return AIStudioOperationResult<AIStudioProjectBinding>.Failure(status, error);
            }

            if (resolution.Status != AIStudioProjectStatus.InDevelopment)
            {
                MarkBindingInactive(key);
                return AIStudioOperationResult<AIStudioProjectBinding>.Failure(
                    AIStudioOperationStatus.ProjectNotEligible,
                    $"The vanilla game project is {resolution.Status}, not in development.");
            }

            lock (_lock)
            {
                if (_bindings.ContainsKey(key))
                {
                    return AIStudioOperationResult<AIStudioProjectBinding>.Failure(
                        AIStudioOperationStatus.DuplicateBinding,
                        "This campaign, company, and vanilla game project is already bound.");
                }

                var binding = new AIStudioProjectBinding(key, resolution.Status);
                _bindings.Add(key, binding);
                return AIStudioOperationResult<AIStudioProjectBinding>.Success(binding);
            }
        }

        public AIStudioOperationResult<AIStudioModelAssignment> AssignModel(
            int vanillaGameId,
            AIStudioWorkCategory workCategory,
            string modelId,
            string versionId)
        {
            return AddOrReplace(
                vanillaGameId,
                workCategory,
                modelId,
                versionId,
                replacing: false);
        }

        public AIStudioOperationResult<AIStudioModelAssignment> ReplaceAssignment(
            int vanillaGameId,
            AIStudioWorkCategory workCategory,
            string modelId,
            string versionId)
        {
            return AddOrReplace(
                vanillaGameId,
                workCategory,
                modelId,
                versionId,
                replacing: true);
        }

        public AIStudioOperationResult<AIStudioModelAssignment> RemoveAssignment(
            int vanillaGameId,
            AIStudioWorkCategory workCategory)
        {
            if (!TryResolveBoundProject(
                vanillaGameId,
                requireInDevelopment: true,
                out AIStudioProjectKey key,
                out AIStudioOperationStatus status,
                out string error))
            {
                return AIStudioOperationResult<AIStudioModelAssignment>.Failure(status, error);
            }
            if (!Enum.IsDefined(typeof(AIStudioWorkCategory), workCategory))
            {
                return AIStudioOperationResult<AIStudioModelAssignment>.Failure(
                    AIStudioOperationStatus.InvalidInput,
                    "Workflow category is invalid.");
            }

            var assignmentKey = new AssignmentKey(key, workCategory);
            lock (_lock)
            {
                if (!_assignments.TryGetValue(assignmentKey, out AIStudioModelAssignment assignment))
                {
                    return AIStudioOperationResult<AIStudioModelAssignment>.Failure(
                        AIStudioOperationStatus.AssignmentMissing,
                        "The project has no assignment for this workflow.");
                }

                _assignments.Remove(assignmentKey);
                return AIStudioOperationResult<AIStudioModelAssignment>.Success(assignment);
            }
        }

        public AIStudioOperationResult<AIStudioModelAssignment> GetAssignment(
            int vanillaGameId,
            AIStudioWorkCategory workCategory)
        {
            if (!TryResolveBoundProject(
                vanillaGameId,
                requireInDevelopment: true,
                out AIStudioProjectKey key,
                out AIStudioOperationStatus status,
                out string error))
            {
                return AIStudioOperationResult<AIStudioModelAssignment>.Failure(status, error);
            }
            if (!Enum.IsDefined(typeof(AIStudioWorkCategory), workCategory))
            {
                return AIStudioOperationResult<AIStudioModelAssignment>.Failure(
                    AIStudioOperationStatus.InvalidInput,
                    "Workflow category is invalid.");
            }

            AIStudioModelAssignment assignment;
            lock (_lock)
            {
                if (!_assignments.TryGetValue(
                    new AssignmentKey(key, workCategory),
                    out assignment))
                {
                    return AIStudioOperationResult<AIStudioModelAssignment>.Failure(
                        AIStudioOperationStatus.AssignmentMissing,
                        "The project has no assignment for this workflow.");
                }
            }

            return TryValidateStoredAssignment(assignment, out AIStudioOperationStatus assignmentStatus, out string assignmentError)
                ? AIStudioOperationResult<AIStudioModelAssignment>.Success(assignment)
                : AIStudioOperationResult<AIStudioModelAssignment>.Failure(
                    assignmentStatus,
                    assignmentError);
        }

        public AIStudioOperationResult<IReadOnlyList<AIStudioModelAssignment>> GetAssignmentsForProject(
            int vanillaGameId)
        {
            if (!TryResolveBoundProject(
                vanillaGameId,
                requireInDevelopment: true,
                out AIStudioProjectKey key,
                out AIStudioOperationStatus status,
                out string error))
            {
                return AIStudioOperationResult<IReadOnlyList<AIStudioModelAssignment>>.Failure(status, error);
            }

            AIStudioModelAssignment[] assignments;
            lock (_lock)
            {
                assignments = _assignments
                    .Where(pair => pair.Key.ProjectKey == key)
                    .OrderBy(pair => pair.Key.WorkCategory)
                    .Select(pair => pair.Value)
                    .ToArray();
            }

            foreach (AIStudioModelAssignment assignment in assignments)
            {
                if (!TryValidateStoredAssignment(
                    assignment,
                    out AIStudioOperationStatus assignmentStatus,
                    out string assignmentError))
                {
                    return AIStudioOperationResult<IReadOnlyList<AIStudioModelAssignment>>.Failure(
                        assignmentStatus,
                        assignmentError);
                }
            }

            return AIStudioOperationResult<IReadOnlyList<AIStudioModelAssignment>>.Success(
                new ReadOnlyCollection<AIStudioModelAssignment>(assignments));
        }

        public AIStudioOperationResult<IReadOnlyList<AIStudioModelAssignment>> GetHistoricalAssignmentsForProject(
            int vanillaGameId)
        {
            if (!TryResolveBoundProject(
                vanillaGameId,
                requireInDevelopment: false,
                out AIStudioProjectKey key,
                out AIStudioOperationStatus status,
                out string error))
            {
                return AIStudioOperationResult<IReadOnlyList<AIStudioModelAssignment>>.Failure(
                    status,
                    error);
            }

            AIStudioModelAssignment[] assignments;
            lock (_lock)
            {
                assignments = _assignments
                    .Where(pair => pair.Key.ProjectKey == key)
                    .OrderBy(pair => pair.Key.WorkCategory)
                    .Select(pair => pair.Value)
                    .ToArray();
            }

            foreach (AIStudioModelAssignment assignment in assignments)
            {
                if (!TryValidateStoredAssignment(
                    assignment,
                    out AIStudioOperationStatus assignmentStatus,
                    out string assignmentError))
                {
                    return AIStudioOperationResult<IReadOnlyList<AIStudioModelAssignment>>.Failure(
                        assignmentStatus,
                        assignmentError);
                }
            }

            return AIStudioOperationResult<IReadOnlyList<AIStudioModelAssignment>>.Success(
                new ReadOnlyCollection<AIStudioModelAssignment>(assignments));
        }

        public AIStudioOperationResult<AIStudioProjectBinding> GetProjectBinding(int vanillaGameId)
        {
            if (!TryResolveBoundProject(
                vanillaGameId,
                requireInDevelopment: false,
                out AIStudioProjectKey key,
                out AIStudioOperationStatus status,
                out string error))
            {
                return AIStudioOperationResult<AIStudioProjectBinding>.Failure(status, error);
            }

            lock (_lock)
            {
                return _bindings.TryGetValue(key, out AIStudioProjectBinding binding)
                    ? AIStudioOperationResult<AIStudioProjectBinding>.Success(binding)
                    : AIStudioOperationResult<AIStudioProjectBinding>.Failure(
                        AIStudioOperationStatus.BindingMissing,
                        "The vanilla game project has no AI Studio binding.");
            }
        }

        private AIStudioOperationResult<AIStudioModelAssignment> AddOrReplace(
            int vanillaGameId,
            AIStudioWorkCategory workCategory,
            string modelId,
            string versionId,
            bool replacing)
        {
            if (!TryResolveBoundProject(
                vanillaGameId,
                requireInDevelopment: true,
                out AIStudioProjectKey key,
                out AIStudioOperationStatus projectStatus,
                out string projectError))
            {
                return AIStudioOperationResult<AIStudioModelAssignment>.Failure(
                    projectStatus,
                    projectError);
            }

            if (!_validator.TryValidateModelVersion(
                modelId,
                versionId,
                workCategory,
                PlayerCompanyContextResult.AvailableFor(key.CampaignId, key.OwnerCompanyId),
                out AIModel model,
                out AIModelVersion version,
                out AIStudioOperationStatus modelStatus,
                out string modelError))
            {
                return AIStudioOperationResult<AIStudioModelAssignment>.Failure(modelStatus, modelError);
            }

            var assignmentKey = new AssignmentKey(key, workCategory);
            lock (_lock)
            {
                if (!_bindings.TryGetValue(key, out AIStudioProjectBinding binding))
                {
                    return AIStudioOperationResult<AIStudioModelAssignment>.Failure(
                        AIStudioOperationStatus.BindingMissing,
                        "Bind the vanilla game project before assigning a model.");
                }
                if (!binding.IsActive)
                {
                    return AIStudioOperationResult<AIStudioModelAssignment>.Failure(
                        AIStudioOperationStatus.ProjectNotEligible,
                        "The AI Studio project binding is historical and cannot accept assignments.");
                }

                bool exists = _assignments.TryGetValue(
                    assignmentKey,
                    out AIStudioModelAssignment existing);
                if (!replacing && exists)
                {
                    return AIStudioOperationResult<AIStudioModelAssignment>.Failure(
                        AIStudioOperationStatus.AssignmentConflict,
                        "A model is already assigned to this project workflow; use explicit replacement.");
                }
                if (replacing && !exists)
                {
                    return AIStudioOperationResult<AIStudioModelAssignment>.Failure(
                        AIStudioOperationStatus.AssignmentMissing,
                        "There is no existing assignment to replace.");
                }
                if (exists &&
                    string.Equals(existing.ModelId, model.ModelId, StringComparison.Ordinal) &&
                    string.Equals(existing.VersionId, version.VersionId, StringComparison.Ordinal))
                {
                    return AIStudioOperationResult<AIStudioModelAssignment>.Failure(
                        AIStudioOperationStatus.AssignmentUnchanged,
                        "The requested model and exact version are already assigned.");
                }

                if (_assignmentSequence == int.MaxValue ||
                    (exists && existing.Revision == int.MaxValue))
                {
                    return AIStudioOperationResult<AIStudioModelAssignment>.Failure(
                        AIStudioOperationStatus.AssignmentIdentityExhausted,
                        "No further assignment identity or revision can be allocated.");
                }

                int revision = exists ? existing.Revision + 1 : 1;
                int nextSequence = _assignmentSequence + 1;
                var assignment = new AIStudioModelAssignment(
                    "ai-studio-assignment-" + nextSequence.ToString("D8", CultureInfo.InvariantCulture),
                    key,
                    model.ModelId,
                    version.VersionId,
                    model.TypeId,
                    workCategory,
                    revision);
                _assignments[assignmentKey] = assignment;
                _assignmentSequence = nextSequence;
                return AIStudioOperationResult<AIStudioModelAssignment>.Success(assignment);
            }
        }

        private bool TryResolveBoundProject(
            int vanillaGameId,
            bool requireInDevelopment,
            out AIStudioProjectKey key,
            out AIStudioOperationStatus status,
            out string error)
        {
            if (!_validator.TryValidateProject(
                vanillaGameId,
                requireInDevelopment: false,
                out key,
                out AIStudioProjectResolution resolution,
                out status,
                out error))
            {
                return false;
            }

            if (requireInDevelopment &&
                resolution.Status != AIStudioProjectStatus.InDevelopment)
            {
                MarkBindingInactive(key);
                status = AIStudioOperationStatus.ProjectNotEligible;
                error = $"The vanilla game project is {resolution.Status}, not in development.";
                return false;
            }

            lock (_lock)
            {
                if (!_bindings.TryGetValue(key, out AIStudioProjectBinding binding))
                {
                    status = AIStudioOperationStatus.BindingMissing;
                    error = "The vanilla game project has no AI Studio binding.";
                    return false;
                }

                if (resolution.Status == AIStudioProjectStatus.Released ||
                    resolution.Status == AIStudioProjectStatus.Shelved)
                {
                    binding = binding.MarkInactive();
                    _bindings[key] = binding;
                }

                if (requireInDevelopment && !binding.IsActive)
                {
                    status = AIStudioOperationStatus.ProjectNotEligible;
                    error = "The AI Studio project binding is historical and cannot be used as an active project.";
                    return false;
                }

                return true;
            }
        }

        private void MarkBindingInactive(AIStudioProjectKey key)
        {
            lock (_lock)
            {
                if (_bindings.TryGetValue(key, out AIStudioProjectBinding binding) &&
                    binding.IsActive)
                {
                    _bindings[key] = binding.MarkInactive();
                }
            }
        }

        private bool TryValidateStoredAssignment(
            AIStudioModelAssignment assignment,
            out AIStudioOperationStatus status,
            out string error)
        {
            if (!_validator.TryValidateModelVersion(
                assignment.ModelId,
                assignment.VersionId,
                assignment.WorkCategory,
                PlayerCompanyContextResult.AvailableFor(
                    assignment.CampaignId,
                    assignment.OwnerCompanyId),
                out AIModel model,
                out _,
                out status,
                out error))
            {
                return false;
            }

            if (!string.Equals(
                model.TypeId,
                assignment.SpecializationId,
                StringComparison.Ordinal))
            {
                status = AIStudioOperationStatus.VersionUnavailable;
                error = "The stored model assignment no longer matches its specialization snapshot.";
                return false;
            }

            return true;
        }

        internal struct AssignmentKey : IEquatable<AssignmentKey>
        {
            public AIStudioProjectKey ProjectKey { get; }
            public AIStudioWorkCategory WorkCategory { get; }

            public AssignmentKey(
                AIStudioProjectKey projectKey,
                AIStudioWorkCategory workCategory)
            {
                ProjectKey = projectKey;
                WorkCategory = workCategory;
            }

            public bool Equals(AssignmentKey other)
            {
                return ProjectKey == other.ProjectKey &&
                    WorkCategory == other.WorkCategory;
            }

            public override bool Equals(object obj)
            {
                return obj is AssignmentKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return (ProjectKey.GetHashCode() * 397) ^ (int)WorkCategory;
                }
            }
        }

        internal sealed class PreparedPublication
        {
            internal Dictionary<AIStudioProjectKey, AIStudioProjectBinding> Bindings { get; }
            internal Dictionary<AssignmentKey, AIStudioModelAssignment> Assignments { get; }
            internal int AssignmentSequence { get; }

            internal PreparedPublication(
                Dictionary<AIStudioProjectKey, AIStudioProjectBinding> bindings,
                Dictionary<AssignmentKey, AIStudioModelAssignment> assignments,
                int assignmentSequence)
            {
                Bindings = bindings;
                Assignments = assignments;
                AssignmentSequence = assignmentSequence;
            }
        }

        internal sealed class AIStudioAssignmentState
        {
            public static readonly AIStudioAssignmentState Empty =
                new AIStudioAssignmentState(
                    Array.Empty<AIStudioProjectBinding>(),
                    Array.Empty<AIStudioModelAssignment>(),
                    0);

            public AIStudioProjectBinding[] Bindings { get; }
            public AIStudioModelAssignment[] Assignments { get; }
            public int AssignmentSequence { get; }

            public AIStudioAssignmentState(
                IEnumerable<AIStudioProjectBinding> bindings,
                IEnumerable<AIStudioModelAssignment> assignments,
                int assignmentSequence)
            {
                if (assignmentSequence < 0)
                    throw new ArgumentOutOfRangeException(nameof(assignmentSequence));
                Bindings = (bindings ?? Enumerable.Empty<AIStudioProjectBinding>()).ToArray();
                Assignments = (assignments ?? Enumerable.Empty<AIStudioModelAssignment>()).ToArray();
                AssignmentSequence = assignmentSequence;
            }
        }
    }
}
