using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using MGT2_OverhaulMod.Systems.AIResearch;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelProjectTechnologyState
    {
        private readonly ReadOnlyDictionary<string, AIModelTechnologyDevelopmentObjective> _objectives;
        private readonly ReadOnlyCollection<AIModelTechnologyEvidenceAllocation> _allocations;
        private readonly ReadOnlyDictionary<Guid, decimal> _evidenceLimits;
        private readonly ReadOnlyDictionary<Guid, AIModelTrainingContribution> _evidenceContributions;
        private readonly ReadOnlyCollection<AIModelTechnologyProgressionRecord> _progressionRecords;
        private readonly AIModelTechnologyCatalog _technologyCatalog;
        private readonly AIModelTechnologyStateTransitions _transitions;

        public string ProjectId { get; }
        public string ModelId { get; }
        public string CampaignId { get; }
        public string OwnerCompanyId { get; }
        public string SpecializationId { get; }
        public int? SourceVersionNumber { get; }
        public string SourceVersionId { get; }
        public AIModelTechnologyStateSet BaselineStates { get; }
        public AIModelTechnologyStateSet CandidateStates { get; }
        public IReadOnlyDictionary<string, AIModelTechnologyDevelopmentObjective> Objectives =>
            _objectives;
        public IReadOnlyList<AIModelTechnologyEvidenceAllocation> Allocations => _allocations;
        public IReadOnlyList<AIModelTechnologyProgressionRecord> ProgressionRecords =>
            _progressionRecords;
        internal AIModelTechnologyCatalog TechnologyCatalog => _technologyCatalog;
        internal IReadOnlyDictionary<Guid, decimal> EvidenceLimits => _evidenceLimits;
        internal IReadOnlyDictionary<Guid, AIModelTrainingContribution> EvidenceContributions =>
            _evidenceContributions;

        private AIModelProjectTechnologyState(
            string projectId,
            string modelId,
            string campaignId,
            string ownerCompanyId,
            string specializationId,
            int? sourceVersionNumber,
            string sourceVersionId,
            AIModelTechnologyStateSet baselineStates,
            AIModelTechnologyStateSet candidateStates,
            IDictionary<string, AIModelTechnologyDevelopmentObjective> objectives,
            IEnumerable<AIModelTechnologyEvidenceAllocation> allocations,
            IDictionary<Guid, decimal> evidenceLimits,
            IDictionary<Guid, AIModelTrainingContribution> evidenceContributions,
            IEnumerable<AIModelTechnologyProgressionRecord> progressionRecords,
            AIModelTechnologyCatalog technologyCatalog)
        {
            ProjectId = projectId;
            ModelId = modelId;
            CampaignId = campaignId;
            OwnerCompanyId = ownerCompanyId;
            SpecializationId = specializationId;
            SourceVersionNumber = sourceVersionNumber;
            SourceVersionId = sourceVersionId;
            BaselineStates = baselineStates;
            CandidateStates = candidateStates;
            var orderedObjectives =
                new Dictionary<string, AIModelTechnologyDevelopmentObjective>(
                    StringComparer.Ordinal);
            foreach (KeyValuePair<string, AIModelTechnologyDevelopmentObjective> objective in
                objectives.OrderBy(item => item.Key, StringComparer.Ordinal))
            {
                orderedObjectives.Add(objective.Key, objective.Value);
            }
            _objectives =
                new ReadOnlyDictionary<string, AIModelTechnologyDevelopmentObjective>(
                    orderedObjectives);
            _allocations = Array.AsReadOnly(
                allocations.OrderBy(item => item.AllocationId).ToArray());
            _evidenceLimits = new ReadOnlyDictionary<Guid, decimal>(
                new Dictionary<Guid, decimal>(evidenceLimits));
            _evidenceContributions =
                new ReadOnlyDictionary<Guid, AIModelTrainingContribution>(
                    new Dictionary<Guid, AIModelTrainingContribution>(evidenceContributions));
            _progressionRecords = Array.AsReadOnly(progressionRecords
                .OrderBy(item => item.OperationDate.Year)
                .ThenBy(item => item.OperationDate.Month)
                .ThenBy(item => item.OperationDate.Week)
                .ThenBy(item => item.OperationId)
                .ToArray());
            _technologyCatalog = technologyCatalog;
            _transitions = new AIModelTechnologyStateTransitions(technologyCatalog);
        }

        internal static AIModelProjectTechnologyState Restore(
            string projectId,
            string modelId,
            string campaignId,
            string ownerCompanyId,
            string specializationId,
            int? sourceVersionNumber,
            string sourceVersionId,
            AIModelTechnologyStateSet baselineStates,
            AIModelTechnologyStateSet candidateStates,
            IDictionary<string, AIModelTechnologyDevelopmentObjective> objectives,
            IEnumerable<AIModelTechnologyEvidenceAllocation> allocations,
            IDictionary<Guid, decimal> evidenceLimits,
            IDictionary<Guid, AIModelTrainingContribution> evidenceContributions,
            IEnumerable<AIModelTechnologyProgressionRecord> progressionRecords,
            AIModelTechnologyCatalog technologyCatalog)
        {
            return new AIModelProjectTechnologyState(
                projectId,
                modelId,
                campaignId,
                ownerCompanyId,
                specializationId,
                sourceVersionNumber,
                sourceVersionId,
                baselineStates,
                candidateStates,
                objectives,
                allocations,
                evidenceLimits,
                evidenceContributions,
                progressionRecords,
                technologyCatalog);
        }

        public static AIModelProjectTechnologyResult Create(
            AIModelTrainingProject project,
            AIModel model,
            AIModelTechnologyStateSet baselineStates,
            AIModelCatalog modelCatalog,
            AIModelTechnologyCatalog technologyCatalog)
        {
            if (project == null ||
                model == null ||
                baselineStates == null ||
                modelCatalog == null ||
                technologyCatalog == null)
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidProject,
                    null,
                    "Project, model, baseline, and catalogs are required.");
            }
            if (!string.Equals(project.TargetModelId, model.ModelId, StringComparison.Ordinal) ||
                !string.Equals(project.CampaignId, model.CampaignId, StringComparison.Ordinal) ||
                !string.Equals(project.OwnerCompanyId, model.OwnerCompanyId, StringComparison.Ordinal) ||
                !AIModelCatalog.IsValidIdentifier(project.ProjectId) ||
                !AIModelCatalog.IsValidIdentifier(model.TypeId) ||
                !modelCatalog.TryGetDefinition(model.TypeId, out _))
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidProject,
                    null,
                    "Project and model identities or specialization do not match registered model definitions.");
            }
            if (!IsValidSourceVersion(project, model))
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidProject,
                    null,
                    "Project source-version identity does not match the model's current version history.");
            }
            if (project.State == AIModelTrainingProjectState.Cancelled ||
                project.State == AIModelTrainingProjectState.EvaluatedPassed ||
                project.State == AIModelTrainingProjectState.EvaluationFailed ||
                project.State == AIModelTrainingProjectState.Released)
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidProject,
                    null,
                    "Technology objectives cannot be staged on a closed training project.");
            }
            if (baselineStates.Availability == AIModelTechnologyStateSetAvailability.Malformed)
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidBaseline,
                    null,
                    baselineStates.Error ?? "Baseline technology state is malformed.");
            }
            foreach (KeyValuePair<string, AIModelTechnologyState> entry in baselineStates.States)
            {
                if (!technologyCatalog.TryGetDefinition(
                        entry.Key,
                        out AIModelTechnologyDefinition technologyDefinition) ||
                    !entry.Value.IsValidFor(technologyDefinition))
                {
                    return Failure(
                        AIModelProjectTechnologyStatus.InvalidBaseline,
                        null,
                        $"Baseline state for '{entry.Key}' is not valid in the supplied technology catalog.");
                }
            }

            var state = new AIModelProjectTechnologyState(
                project.ProjectId,
                model.ModelId,
                project.CampaignId,
                project.OwnerCompanyId,
                model.TypeId,
                project.SourceVersionNumber,
                project.SourceVersionNumber.HasValue
                    ? AIModelVersion.CreateVersionId(
                        model.ModelId,
                        project.SourceVersionNumber.Value)
                    : null,
                baselineStates,
                baselineStates,
                new Dictionary<string, AIModelTechnologyDevelopmentObjective>(StringComparer.Ordinal),
                Array.Empty<AIModelTechnologyEvidenceAllocation>(),
                new Dictionary<Guid, decimal>(),
                new Dictionary<Guid, AIModelTrainingContribution>(),
                Array.Empty<AIModelTechnologyProgressionRecord>(),
                technologyCatalog);
            return Success(state, null, null, null);
        }

        internal bool TryCreateReleaseSnapshot(
            AIModelTrainingProject project,
            AIModel model,
            out AIModelTechnologySnapshot snapshot,
            out string error)
        {
            snapshot = null;
            error = null;
            if (project == null ||
                model == null ||
                !string.Equals(project.ProjectId, ProjectId, StringComparison.Ordinal) ||
                !string.Equals(project.TargetModelId, ModelId, StringComparison.Ordinal) ||
                !string.Equals(project.CampaignId, CampaignId, StringComparison.Ordinal) ||
                !string.Equals(project.OwnerCompanyId, OwnerCompanyId, StringComparison.Ordinal) ||
                !string.Equals(model.ModelId, ModelId, StringComparison.Ordinal) ||
                !string.Equals(model.CampaignId, CampaignId, StringComparison.Ordinal) ||
                !string.Equals(model.OwnerCompanyId, OwnerCompanyId, StringComparison.Ordinal) ||
                !string.Equals(model.TypeId, SpecializationId, StringComparison.Ordinal) ||
                project.SourceVersionNumber != SourceVersionNumber ||
                !string.Equals(
                    SourceVersionId,
                    SourceVersionNumber.HasValue
                        ? AIModelVersion.CreateVersionId(ModelId, SourceVersionNumber.Value)
                        : null,
                    StringComparison.Ordinal))
            {
                error = "Technology state does not match the model release project identity.";
                return false;
            }

            if (CandidateStates == null || !CandidateStates.IsComplete)
            {
                error = "A complete technology state is required to release this model version.";
                return false;
            }

            try
            {
                snapshot = AIModelTechnologySnapshot.Capture(
                    CandidateStates,
                    _technologyCatalog,
                    SpecializationId);
                return true;
            }
            catch (ArgumentException ex)
            {
                error = $"Technology state cannot be captured for model release: {ex.Message}";
                return false;
            }
        }

        public AIModelProjectTechnologyResult TryCreateObjectiveForLiveProject(
            AIModelTrainingProject liveProject,
            AIModel liveModel,
            string objectiveId,
            string technologyId,
            AIModelTechnologyOperationKind operationKind,
            AIModelTechnologyState expectedStartingState,
            int targetDevelopmentLevel,
            string progressionPolicyId,
            int progressionPolicyVersion,
            AIModelTechnologyRequirementEvaluator requirementEvaluator,
            IEnumerable<KeyValuePair<string, AIResearchPrerequisiteStatus>> researchStates,
            AIModelTechnologyProgressionPolicyRegistry policyRegistry)
        {
            AIModelTechnologyObjectiveLifecycleReason mismatch =
                GetLiveProjectMismatchReason(liveProject, liveModel);
            if (mismatch != AIModelTechnologyObjectiveLifecycleReason.None)
            {
                return Failure(
                    AIModelProjectTechnologyStatus.LiveProjectMismatch,
                    this,
                    "Live project/model identity does not match the captured technology project.",
                    mismatch);
            }

            AIModelProjectTechnologyResult created = TryCreateObjective(
                objectiveId,
                technologyId,
                operationKind,
                expectedStartingState,
                targetDevelopmentLevel,
                progressionPolicyId,
                progressionPolicyVersion,
                requirementEvaluator,
                researchStates);
            if (!created.Succeeded)
                return created;
            return created.State.TryRefreshObjectiveAvailability(
                objectiveId,
                liveProject,
                liveModel,
                policyRegistry);
        }

        public AIModelProjectTechnologyResult TryRefreshObjectiveAvailability(
            string objectiveId,
            AIModelTrainingProject liveProject,
            AIModel liveModel,
            AIModelTechnologyProgressionPolicyRegistry policyRegistry)
        {
            if (!_objectives.TryGetValue(
                    objectiveId ?? string.Empty,
                    out AIModelTechnologyDevelopmentObjective objective))
            {
                return Failure(
                    AIModelProjectTechnologyStatus.ObjectiveNotFound,
                    this,
                    $"Objective '{objectiveId}' does not exist.");
            }
            if (objective.Status == AIModelTechnologyObjectiveStatus.Completed ||
                objective.Status == AIModelTechnologyObjectiveStatus.Cancelled ||
                objective.Status == AIModelTechnologyObjectiveStatus.Invalidated)
                return Success(this, objective, null, null, objective.LifecycleReason);

            AIModelTechnologyObjectiveLifecycleReason mismatch =
                GetLiveProjectMismatchReason(liveProject, liveModel);
            if (mismatch != AIModelTechnologyObjectiveLifecycleReason.None)
            {
                return TransitionObjective(
                    objective,
                    AIModelTechnologyObjectiveStatus.Invalidated,
                    mismatch);
            }

            if (!CandidateStates.IsComplete)
            {
                return TransitionObjective(
                    objective,
                    AIModelTechnologyObjectiveStatus.Blocked,
                    AIModelTechnologyObjectiveLifecycleReason.BaselineUnavailable);
            }

            bool policyIdRegistered = false;
            bool policyFound = policyRegistry != null &&
                policyRegistry.TryResolve(
                    objective.ProgressionPolicyId,
                    objective.ProgressionPolicyVersion,
                    out _,
                    out policyIdRegistered);
            if (!policyFound)
            {
                return TransitionObjective(
                    objective,
                    AIModelTechnologyObjectiveStatus.Blocked,
                    policyIdRegistered
                        ? AIModelTechnologyObjectiveLifecycleReason.UnsupportedPolicyVersion
                        : AIModelTechnologyObjectiveLifecycleReason.PolicyUnavailable);
            }

            return TransitionObjective(
                objective,
                AIModelTechnologyObjectiveStatus.Active,
                AIModelTechnologyObjectiveLifecycleReason.None);
        }

        public AIModelProjectTechnologyResult TryCancelObjective(string objectiveId)
        {
            if (!_objectives.TryGetValue(
                    objectiveId ?? string.Empty,
                    out AIModelTechnologyDevelopmentObjective objective))
            {
                return Failure(
                    AIModelProjectTechnologyStatus.ObjectiveNotFound,
                    this,
                    $"Objective '{objectiveId}' does not exist.");
            }
            if (objective.Status != AIModelTechnologyObjectiveStatus.Active &&
                objective.Status != AIModelTechnologyObjectiveStatus.Blocked)
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidTransition,
                    this,
                    $"Objective '{objectiveId}' is already terminal.");
            }
            return TransitionObjective(
                objective,
                AIModelTechnologyObjectiveStatus.Cancelled,
                AIModelTechnologyObjectiveLifecycleReason.ExplicitlyCancelled);
        }

        public AIModelProjectTechnologyResult TryCompleteObjectiveForLiveProject(
            string objectiveId,
            Guid operationId,
            AIModelGameDate operationDate,
            AIModelTrainingProject liveProject,
            AIModel liveModel,
            AIModelTechnologyProgressionPolicyRegistry policyRegistry)
        {
            AIModelProjectTechnologyResult availability =
                TryRefreshObjectiveAvailability(
                    objectiveId,
                    liveProject,
                    liveModel,
                    policyRegistry);
            if (!availability.Succeeded)
                return availability;
            if (availability.Objective.Status != AIModelTechnologyObjectiveStatus.Active)
            {
                AIModelProjectTechnologyStatus status =
                    availability.Objective.Status == AIModelTechnologyObjectiveStatus.Blocked
                        ? AIModelProjectTechnologyStatus.ObjectiveBlocked
                        : availability.Objective.Status == AIModelTechnologyObjectiveStatus.Cancelled
                            ? AIModelProjectTechnologyStatus.ObjectiveCancelled
                            : AIModelProjectTechnologyStatus.ObjectiveInvalidated;
                return Failure(
                    status,
                    availability.State,
                    $"Objective '{objectiveId}' is {availability.Objective.Status} ({availability.Objective.LifecycleReason}).",
                    availability.Objective.LifecycleReason);
            }
            return availability.State.TryCompleteObjective(
                objectiveId,
                operationId,
                operationDate,
                policyRegistry);
        }

        internal AIModelProjectTechnologyResult TryCreateObjective(
            string objectiveId,
            string technologyId,
            AIModelTechnologyOperationKind operationKind,
            AIModelTechnologyState expectedStartingState,
            int targetDevelopmentLevel,
            string progressionPolicyId,
            int progressionPolicyVersion,
            AIModelTechnologyRequirementEvaluator requirementEvaluator,
            IEnumerable<KeyValuePair<string, AIResearchPrerequisiteStatus>> researchStates)
        {
            if (!CandidateStates.IsComplete)
                return Failure(
                    AIModelProjectTechnologyStatus.BaselineUnavailable,
                    this,
                    "A complete known technology baseline is required before objectives can be created.");
            if (!AIModelCatalog.IsValidIdentifier(objectiveId) ||
                !AIModelCatalog.IsValidIdentifier(progressionPolicyId) ||
                progressionPolicyVersion <= 0 ||
                expectedStartingState == null ||
                requirementEvaluator == null ||
                !requirementEvaluator.UsesCatalog(_technologyCatalog) ||
                !Enum.IsDefined(typeof(AIModelTechnologyOperationKind), operationKind))
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidObjective,
                    this,
                    "Objective identity, policy, expected state, operation, or evaluator is invalid.");
            }
            if (_objectives.ContainsKey(objectiveId))
                return Failure(
                    AIModelProjectTechnologyStatus.DuplicateObjective,
                    this,
                    $"Objective '{objectiveId}' already exists.");
            if (!_technologyCatalog.TryGetDefinition(
                    technologyId,
                    out AIModelTechnologyDefinition definition))
            {
                return Failure(
                    AIModelProjectTechnologyStatus.UnknownTechnology,
                    this,
                    $"Technology '{technologyId}' is not registered.");
            }
            if (!definition.ApplicableSpecializationIds.Contains(
                    SpecializationId,
                    StringComparer.Ordinal))
            {
                return Failure(
                    AIModelProjectTechnologyStatus.IncompatibleSpecialization,
                    this,
                    $"Technology '{technologyId}' does not apply to specialization '{SpecializationId}'.");
            }

            AIModelTechnologyState currentState = GetCurrentState(technologyId, definition);
            if (!AreSameState(currentState, expectedStartingState))
                return Failure(
                    AIModelProjectTechnologyStatus.StaleExpectedState,
                    this,
                    "Objective expected starting state does not match the project's current candidate state.");

            AIModelProjectTechnologyStatus operationValidation =
                ValidateObjectiveTransition(
                    definition,
                    operationKind,
                    expectedStartingState,
                    targetDevelopmentLevel,
                    out string operationError);
            if (operationValidation != AIModelProjectTechnologyStatus.Succeeded)
                return Failure(operationValidation, this, operationError);

            if (!Guid.TryParse(CampaignId, out Guid campaignId) ||
                !int.TryParse(
                    OwnerCompanyId,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out int ownerCompanyId))
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidProject,
                    this,
                    "Project campaign or company identity cannot be represented by the H2 evaluation context.");
            }

            var context = new AIModelTechnologyEvaluationContext(
                campaignId,
                ownerCompanyId,
                ModelId,
                SpecializationId,
                researchStates,
                null,
                CandidateStates);
            AIModelTechnologyEvaluationResult requirements =
                requirementEvaluator.EvaluateTechnologyRequirements(technologyId, context);
            if (!requirements.Satisfied)
            {
                return Failure(
                    AIModelProjectTechnologyStatus.RequirementsNotSatisfied,
                    this,
                    requirements.Error ?? requirements.Status.ToString());
            }

            var objective = new AIModelTechnologyDevelopmentObjective(
                objectiveId,
                ProjectId,
                ModelId,
                CampaignId,
                OwnerCompanyId,
                SpecializationId,
                SourceVersionNumber,
                SourceVersionId,
                technologyId,
                operationKind,
                expectedStartingState,
                targetDevelopmentLevel,
                progressionPolicyId,
                progressionPolicyVersion,
                AIModelTechnologyObjectiveStatus.Active);
            var objectives = new Dictionary<string, AIModelTechnologyDevelopmentObjective>(
                _objectives,
                StringComparer.Ordinal)
            {
                [objectiveId] = objective
            };
            AIModelProjectTechnologyState updated = Copy(
                CandidateStates,
                objectives,
                _allocations,
                _evidenceLimits,
                _evidenceContributions,
                _progressionRecords);
            return Success(updated, objective, null, null);
        }

        internal AIModelProjectTechnologyResult TryAllocateEvidence(
            Guid allocationId,
            string objectiveId,
            AIModelTechnologyEvidence evidence,
            decimal allocatedAmount)
        {
            if (allocationId == Guid.Empty ||
                evidence == null ||
                evidence.Contribution == null ||
                allocatedAmount <= 0m ||
                allocatedAmount > evidence.ConsumedWorkAvailable)
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidEvidence,
                    this,
                    "Allocation ID, consumed contribution evidence, or allocated amount is invalid.");
            }
            if (!_objectives.TryGetValue(
                    objectiveId ?? string.Empty,
                    out AIModelTechnologyDevelopmentObjective objective))
            {
                return Failure(
                    AIModelProjectTechnologyStatus.ObjectiveNotFound,
                    this,
                    $"Objective '{objectiveId}' does not exist.");
            }
            if (objective.Status != AIModelTechnologyObjectiveStatus.Active)
                return Failure(
                    AIModelProjectTechnologyStatus.ObjectiveCompleted,
                    this,
                    $"Objective '{objectiveId}' is already completed.");
            if (_allocations.Any(item => item.AllocationId == allocationId))
                return Failure(
                    AIModelProjectTechnologyStatus.DuplicateAllocation,
                    this,
                    $"Allocation '{allocationId:D}' already exists.");

            AIModelTrainingContribution contribution = evidence.Contribution;
            if (!IsContributionForProject(contribution))
                return Failure(
                    AIModelProjectTechnologyStatus.EvidenceIdentityMismatch,
                    this,
                    "Contribution evidence does not match project, model, owner, specialization, or source version.");

            Guid contributionId = contribution.ContributionId;
            decimal previousLimit = _evidenceLimits.TryGetValue(
                contributionId,
                out decimal knownLimit)
                ? knownLimit
                : 0m;
            decimal alreadyAllocated = _allocations
                .Where(item => item.ContributionId == contributionId)
                .Sum(item => item.AllocatedAmount);
            if (_evidenceContributions.TryGetValue(
                    contributionId,
                    out AIModelTrainingContribution knownContribution) &&
                !ReferenceEquals(knownContribution, contribution))
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidEvidence,
                    this,
                    "Contribution ID was supplied by a different contribution record.");
            }
            if (evidence.ConsumedWorkAvailable < alreadyAllocated ||
                allocatedAmount > evidence.ConsumedWorkAvailable - alreadyAllocated)
            {
                return Failure(
                    AIModelProjectTechnologyStatus.EvidenceOverallocated,
                    this,
                    "Allocated evidence would exceed the consumed work available for this contribution.");
            }

            var allocation = new AIModelTechnologyEvidenceAllocation(
                allocationId,
                objectiveId,
                evidence,
                allocatedAmount);
            AIModelTechnologyEvidenceAllocation[] allocations =
                _allocations.Concat(new[] { allocation }).ToArray();
            var limits = new Dictionary<Guid, decimal>(_evidenceLimits)
            {
                [contributionId] = Math.Max(previousLimit, evidence.ConsumedWorkAvailable)
            };
            var contributions = new Dictionary<Guid, AIModelTrainingContribution>(
                _evidenceContributions)
            {
                [contributionId] = contribution
            };
            AIModelProjectTechnologyState updated = Copy(
                CandidateStates,
                _objectives,
                allocations,
                limits,
                contributions,
                _progressionRecords);
            return Success(updated, objective, allocation, null);
        }

        internal AIModelProjectTechnologyResult TryCompleteObjective(
            string objectiveId,
            Guid operationId,
            AIModelGameDate operationDate,
            AIModelTechnologyProgressionPolicyRegistry policyRegistry)
        {
            if (operationId == Guid.Empty)
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidTransition,
                    this,
                    "Operation ID must be nonempty.");
            if (operationDate.Year < 1)
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidTransition,
                    this,
                    "Operation date must be a valid in-game date.");
            if (_progressionRecords.Any(record => record.OperationId == operationId))
                return Failure(
                    AIModelProjectTechnologyStatus.DuplicateOperation,
                    this,
                    $"Operation '{operationId:D}' has already been recorded.");
            if (!CandidateStates.IsComplete)
                return Failure(
                    AIModelProjectTechnologyStatus.BaselineUnavailable,
                    this,
                    "A complete candidate state is required to complete an objective.");
            if (!_objectives.TryGetValue(
                    objectiveId ?? string.Empty,
                    out AIModelTechnologyDevelopmentObjective objective))
            {
                return Failure(
                    AIModelProjectTechnologyStatus.ObjectiveNotFound,
                    this,
                    $"Objective '{objectiveId}' does not exist.");
            }
            if (objective.Status != AIModelTechnologyObjectiveStatus.Active)
                return Failure(
                    AIModelProjectTechnologyStatus.ObjectiveCompleted,
                    this,
                    $"Objective '{objectiveId}' is already completed.");

            if (!_technologyCatalog.TryGetDefinition(
                    objective.TechnologyId,
                    out AIModelTechnologyDefinition definition))
            {
                return Failure(
                    AIModelProjectTechnologyStatus.UnknownTechnology,
                    this,
                    $"Technology '{objective.TechnologyId}' is no longer registered.");
            }
            AIModelTechnologyState previousState = GetCurrentState(
                objective.TechnologyId,
                definition);
            if (previousState == null ||
                !AreSameState(previousState, objective.ExpectedStartingState))
            {
                return Failure(
                    AIModelProjectTechnologyStatus.StaleExpectedState,
                    this,
                    "Current candidate state no longer matches the objective's expected starting state.");
            }
            bool policyIdRegistered = false;
            IAIModelTechnologyProgressionPolicy policy = null;
            bool policyFound = policyRegistry != null &&
                policyRegistry.TryResolve(
                    objective.ProgressionPolicyId,
                    objective.ProgressionPolicyVersion,
                    out policy,
                    out policyIdRegistered);
            if (!policyFound)
            {
                bool hasPolicyId = policyRegistry != null && policyIdRegistered;
                return Failure(
                    hasPolicyId
                        ? AIModelProjectTechnologyStatus.UnsupportedPolicyVersion
                        : AIModelProjectTechnologyStatus.ProgressionPolicyNotRegistered,
                    this,
                    hasPolicyId
                        ? $"Policy '{objective.ProgressionPolicyId}' does not support version {objective.ProgressionPolicyVersion}."
                        : $"Policy '{objective.ProgressionPolicyId}' version {objective.ProgressionPolicyVersion} is not registered.");
            }
            if (!string.Equals(
                    policy.Id,
                    objective.ProgressionPolicyId,
                    StringComparison.Ordinal) ||
                policy.Version != objective.ProgressionPolicyVersion)
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidPolicyResult,
                    this,
                    "Resolved policy identity does not match the objective's captured policy version.");
            }

            AIModelTechnologyEvidenceAllocation[] evidence = _allocations
                .Where(item => string.Equals(
                    item.ObjectiveId,
                    objective.ObjectiveId,
                    StringComparison.Ordinal))
                .OrderBy(item => item.AllocationId)
                .ToArray();
            AIModelTechnologyProgressionPolicyResult policyResult;
            try
            {
                policyResult = policy.Evaluate(
                    objective,
                    definition,
                    previousState,
                    Array.AsReadOnly(evidence));
            }
            catch (Exception ex)
            {
                return Failure(
                    AIModelProjectTechnologyStatus.PolicyEvaluationFailed,
                    this,
                    $"Progression policy failed: {ex.GetType().Name}: {ex.Message}");
            }

            if (!string.Equals(
                    policy.Id,
                    objective.ProgressionPolicyId,
                    StringComparison.Ordinal) ||
                policy.Version != objective.ProgressionPolicyVersion)
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidPolicyResult,
                    this,
                    "Progression policy identity changed during evaluation.");
            }

            if (policyResult == null ||
                !Enum.IsDefined(
                    typeof(AIModelTechnologyProgressionPolicyStatus),
                    policyResult.Status))
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidPolicyResult,
                    this,
                    "Progression policy returned a missing or invalid result.");
            }
            if (policyResult.Status ==
                AIModelTechnologyProgressionPolicyStatus.InsufficientEvidence)
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InsufficientEvidence,
                    this,
                    policyResult.Error);
            }
            if (policyResult.Status != AIModelTechnologyProgressionPolicyStatus.Eligible ||
                policyResult.ProposedState == null)
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidPolicyResult,
                    this,
                    policyResult.Error ?? "Progression policy did not produce an eligible proposed state.");
            }

            AIModelTechnologyStateTransitionResult transition =
                objective.OperationKind == AIModelTechnologyOperationKind.Acquire
                    ? _transitions.TryAcquire(objective.TechnologyId, previousState)
                    : _transitions.TryAdvanceProgressive(
                        objective.TechnologyId,
                        previousState,
                        objective.ExpectedStartingState.DevelopmentLevel);
            if (!transition.Succeeded ||
                transition.State.DevelopmentLevel != objective.TargetDevelopmentLevel ||
                !policyResult.ProposedState.IsValidFor(definition) ||
                !AreSameState(transition.State, policyResult.ProposedState))
            {
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidPolicyResult,
                    this,
                    transition.Error ??
                        "Policy proposal does not match the validated objective transition.");
            }

            var candidateEntries = CandidateStates.States.ToDictionary(
                item => item.Key,
                item => item.Value,
                StringComparer.Ordinal);
            candidateEntries[objective.TechnologyId] = transition.State;
            AIModelTechnologyStateSet candidateStates = AIModelTechnologyStateSet.Create(
                candidateEntries,
                _technologyCatalog,
                isComplete: true);
            if (!candidateStates.IsComplete)
                return Failure(
                    AIModelProjectTechnologyStatus.InvalidTransition,
                    this,
                    candidateStates.Error ?? "Proposed candidate technology state is invalid.");

            AIModelTechnologyDevelopmentObjective completedObjective =
                objective.WithStatus(
                    AIModelTechnologyObjectiveStatus.Completed,
                    AIModelTechnologyObjectiveLifecycleReason.None);
            var objectives = new Dictionary<string, AIModelTechnologyDevelopmentObjective>(
                _objectives,
                StringComparer.Ordinal)
            {
                [objectiveId] = completedObjective
            };
            var record = new AIModelTechnologyProgressionRecord(
                operationId,
                objective,
                previousState,
                transition.State,
                evidence,
                operationDate);
            AIModelTechnologyProgressionRecord[] records =
                _progressionRecords.Concat(new[] { record }).ToArray();
            AIModelProjectTechnologyState updated = Copy(
                candidateStates,
                objectives,
                _allocations,
                _evidenceLimits,
                _evidenceContributions,
                records);
            return Success(updated, completedObjective, null, record);
        }

        public IReadOnlyList<AIModelTechnologyEvidenceAllocation> GetAllocationsForObjective(
            string objectiveId)
        {
            return Array.AsReadOnly(_allocations
                .Where(item => string.Equals(
                    item.ObjectiveId,
                    objectiveId,
                    StringComparison.Ordinal))
                .OrderBy(item => item.AllocationId)
                .ToArray());
        }

        private AIModelProjectTechnologyState Copy(
            AIModelTechnologyStateSet candidateStates,
            IDictionary<string, AIModelTechnologyDevelopmentObjective> objectives,
            IEnumerable<AIModelTechnologyEvidenceAllocation> allocations,
            IDictionary<Guid, decimal> evidenceLimits,
            IDictionary<Guid, AIModelTrainingContribution> evidenceContributions,
            IEnumerable<AIModelTechnologyProgressionRecord> progressionRecords)
        {
            return new AIModelProjectTechnologyState(
                ProjectId,
                ModelId,
                CampaignId,
                OwnerCompanyId,
                SpecializationId,
                SourceVersionNumber,
                SourceVersionId,
                BaselineStates,
                candidateStates,
                objectives,
                allocations,
                evidenceLimits,
                evidenceContributions,
                progressionRecords,
                _technologyCatalog);
        }

        private AIModelProjectTechnologyResult TransitionObjective(
            AIModelTechnologyDevelopmentObjective objective,
            AIModelTechnologyObjectiveStatus status,
            AIModelTechnologyObjectiveLifecycleReason reason)
        {
            if (objective.Status == status && objective.LifecycleReason == reason)
                return Success(this, objective, null, null, reason);

            var objectives = new Dictionary<string, AIModelTechnologyDevelopmentObjective>(
                _objectives,
                StringComparer.Ordinal)
            {
                [objective.ObjectiveId] = objective.WithStatus(status, reason)
            };
            AIModelProjectTechnologyState updated = Copy(
                CandidateStates,
                objectives,
                _allocations,
                _evidenceLimits,
                _evidenceContributions,
                _progressionRecords);
            return Success(updated, objectives[objective.ObjectiveId], null, null, reason);
        }

        private AIModelTechnologyObjectiveLifecycleReason GetLiveProjectMismatchReason(
            AIModelTrainingProject liveProject,
            AIModel liveModel)
        {
            if (liveProject == null ||
                !string.Equals(liveProject.ProjectId, ProjectId, StringComparison.Ordinal) ||
                !string.Equals(liveProject.TargetModelId, ModelId, StringComparison.Ordinal) ||
                !string.Equals(liveProject.CampaignId, CampaignId, StringComparison.Ordinal) ||
                !string.Equals(liveProject.OwnerCompanyId, OwnerCompanyId, StringComparison.Ordinal))
                return AIModelTechnologyObjectiveLifecycleReason.ProjectIdentityChanged;
            if (liveModel == null ||
                !string.Equals(liveModel.ModelId, ModelId, StringComparison.Ordinal) ||
                !string.Equals(liveModel.CampaignId, CampaignId, StringComparison.Ordinal) ||
                !string.Equals(liveModel.OwnerCompanyId, OwnerCompanyId, StringComparison.Ordinal) ||
                !string.Equals(liveModel.TypeId, SpecializationId, StringComparison.Ordinal))
                return AIModelTechnologyObjectiveLifecycleReason.ModelIdentityChanged;
            if (liveProject.SourceVersionNumber != SourceVersionNumber ||
                !IsValidSourceVersion(liveProject, liveModel) ||
                (SourceVersionNumber.HasValue &&
                 !string.Equals(
                     SourceVersionId,
                     AIModelVersion.CreateVersionId(ModelId, SourceVersionNumber.Value),
                     StringComparison.Ordinal)))
                return AIModelTechnologyObjectiveLifecycleReason.SourceVersionStale;
            if (liveProject.State == AIModelTrainingProjectState.Cancelled ||
                liveProject.State == AIModelTrainingProjectState.EvaluatedPassed ||
                liveProject.State == AIModelTrainingProjectState.EvaluationFailed ||
                liveProject.State == AIModelTrainingProjectState.Released)
                return AIModelTechnologyObjectiveLifecycleReason.ProjectClosed;
            return AIModelTechnologyObjectiveLifecycleReason.None;
        }

        private bool IsContributionForProject(AIModelTrainingContribution contribution)
        {
            return contribution.ContributionId != Guid.Empty &&
                string.Equals(contribution.TrainingProjectId, ProjectId, StringComparison.Ordinal) &&
                string.Equals(contribution.ModelId, ModelId, StringComparison.Ordinal) &&
                string.Equals(contribution.CampaignId, CampaignId, StringComparison.Ordinal) &&
                string.Equals(contribution.OwnerCompanyId, OwnerCompanyId, StringComparison.Ordinal) &&
                string.Equals(contribution.SpecializationId, SpecializationId, StringComparison.Ordinal) &&
                contribution.SourceVersionNumber == SourceVersionNumber;
        }

        private AIModelTechnologyState GetCurrentState(
            string technologyId,
            AIModelTechnologyDefinition definition)
        {
            if (definition == null)
                return null;
            return CandidateStates.TryGetState(technologyId, out AIModelTechnologyState state)
                ? state
                : new AIModelTechnologyState(definition, false, 0);
        }

        private static bool AreSameState(
            AIModelTechnologyState left,
            AIModelTechnologyState right)
        {
            return left != null &&
                right != null &&
                left.IsAcquired == right.IsAcquired &&
                left.DevelopmentLevel == right.DevelopmentLevel;
        }

        private static AIModelProjectTechnologyStatus ValidateObjectiveTransition(
            AIModelTechnologyDefinition definition,
            AIModelTechnologyOperationKind operationKind,
            AIModelTechnologyState expectedStartingState,
            int targetDevelopmentLevel,
            out string error)
        {
            error = null;
            if (!expectedStartingState.IsValidFor(definition))
            {
                error = "Expected starting state is invalid for the registered technology.";
                return AIModelProjectTechnologyStatus.InvalidObjective;
            }
            if (operationKind == AIModelTechnologyOperationKind.Acquire)
            {
                if (expectedStartingState.IsAcquired)
                {
                    error = "Technology is already acquired.";
                    return AIModelProjectTechnologyStatus.TechnologyAlreadyAcquired;
                }
                if (targetDevelopmentLevel != 1)
                {
                    error = "Acquisition must target the canonical initial level one.";
                    return AIModelProjectTechnologyStatus.InvalidObjective;
                }
                return AIModelProjectTechnologyStatus.Succeeded;
            }
            if (definition.ProgressionType != AIModelTechnologyProgressionType.Progressive)
            {
                error = "Binary technologies cannot have development objectives.";
                return AIModelProjectTechnologyStatus.InvalidObjective;
            }
            if (!definition.CanBeDevelopedThroughTraining)
            {
                error = "Technology definition does not permit progressive development through training.";
                return AIModelProjectTechnologyStatus.TrainingDevelopmentNotAllowed;
            }
            if (!expectedStartingState.IsAcquired)
            {
                error = "Progressive advancement requires an acquired technology.";
                return AIModelProjectTechnologyStatus.InvalidObjective;
            }
            if (targetDevelopmentLevel != expectedStartingState.DevelopmentLevel + 1)
            {
                error = "Progressive advancement must target exactly the next level.";
                return AIModelProjectTechnologyStatus.InvalidObjective;
            }
            if (targetDevelopmentLevel > definition.MaximumDevelopmentLevel)
            {
                error = "Objective target exceeds the technology maximum level.";
                return AIModelProjectTechnologyStatus.MaximumLevelReached;
            }
            return AIModelProjectTechnologyStatus.Succeeded;
        }

        private static bool IsValidSourceVersion(
            AIModelTrainingProject project,
            AIModel model)
        {
            if (project.Kind == AIModelTrainingProjectKind.InitialDevelopment)
            {
                return !project.SourceVersionNumber.HasValue &&
                    model.CurrentVersionNumber == 0;
            }
            return project.Kind == AIModelTrainingProjectKind.Improvement &&
                project.SourceVersionNumber.HasValue &&
                project.SourceVersionNumber.Value == model.CurrentVersionNumber &&
                model.Versions.Any(version =>
                    version.VersionNumber == project.SourceVersionNumber.Value);
        }

        private static AIModelProjectTechnologyResult Success(
            AIModelProjectTechnologyState state,
            AIModelTechnologyDevelopmentObjective objective,
            AIModelTechnologyEvidenceAllocation allocation,
            AIModelTechnologyProgressionRecord record,
            AIModelTechnologyObjectiveLifecycleReason lifecycleReason =
                AIModelTechnologyObjectiveLifecycleReason.None)
        {
            return new AIModelProjectTechnologyResult(
                AIModelProjectTechnologyStatus.Succeeded,
                state,
                objective,
                allocation,
                record,
                null,
                lifecycleReason);
        }

        private static AIModelProjectTechnologyResult Failure(
            AIModelProjectTechnologyStatus status,
            AIModelProjectTechnologyState state,
            string error,
            AIModelTechnologyObjectiveLifecycleReason lifecycleReason =
                AIModelTechnologyObjectiveLifecycleReason.None)
        {
            return new AIModelProjectTechnologyResult(
                status,
                state,
                null,
                null,
                null,
                error,
                lifecycleReason);
        }
    }
}
