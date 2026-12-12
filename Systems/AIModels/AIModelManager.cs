using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MGT2_OverhaulMod.Core;
using MGT2_OverhaulMod.Systems.AIResearch;
using MGT2_OverhaulMod.Systems.AIResearch.Departments;
using Newtonsoft.Json.Linq;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public sealed class AIModelManager : IModSystem
    {
        private readonly object _lock = new object();
        private readonly Func<PlayerCompanyContextResult> _contextProvider;
        private readonly AIModelCatalog _catalog;
        private readonly Func<AIModelTechnologyCatalog> _technologyCatalogProvider;
        private readonly AIModelPrerequisiteChecker _prerequisiteChecker;
        private readonly AIResearchDepartmentManager _departments;
        private readonly Func<AIModelGameDate> _dateProvider;
        private Dictionary<string, AIModel> _models =
            new Dictionary<string, AIModel>(StringComparer.Ordinal);
        private Dictionary<string, AIModelTrainingProject> _projects =
            new Dictionary<string, AIModelTrainingProject>(StringComparer.Ordinal);
        private List<AIModelTrainingContribution> _trainingContributions =
            new List<AIModelTrainingContribution>();
        private HashSet<string> _trainingContributionSources =
            new HashSet<string>(StringComparer.Ordinal);
        private HashSet<Guid> _trainingContributionIds =
            new HashSet<Guid>();
        private Dictionary<Guid, decimal> _trainingContributionConsumption =
            new Dictionary<Guid, decimal>();
        private Dictionary<string, AIModelProjectTechnologyState> _technologyProjects =
            new Dictionary<string, AIModelProjectTechnologyState>(StringComparer.Ordinal);
        private List<AIModelTaskContribution> _taskContributions =
            new List<AIModelTaskContribution>();
        private HashSet<string> _taskContributionSources =
            new HashSet<string>(StringComparer.Ordinal);
        private HashSet<Guid> _taskContributionIds =
            new HashSet<Guid>();
        private Dictionary<Guid, AIModelContributionSettlement> _taskContributionSettlements =
            new Dictionary<Guid, AIModelContributionSettlement>();
        private Guid _evidenceAuthorityEpoch = Guid.NewGuid();
        private long _consumptionLedgerRevision;
        private long _technologyRegistryRevision;
        private AIModelWorkAllocationLedger _workAllocationLedger =
            new AIModelWorkAllocationLedger();
        private readonly AIModelDepartmentAssignmentManager _assignments;
        private readonly decimal _defaultComputeCapacity;
        private int _modelSequence;
        private int _projectSequence;
        private decimal _baseComputeCapacity;
        private AIModelTrainingWeekIdentity? _lastProcessedTrainingWeek;

        public string Id => "AIModels.Manager";
        public string Name => "AI Model Registry and Projects";
        public int Priority => 9;
        public AIModelDepartmentAssignmentManager Assignments => _assignments;
        public long TechnologyRegistryRevision
        {
            get
            {
                lock (_lock)
                    return _technologyRegistryRevision;
            }
        }
        internal object SyncRoot => _lock;

        public AIModelManager(
            Func<PlayerCompanyContextResult> contextProvider,
            AIModelCatalog catalog,
            AIModelPrerequisiteChecker prerequisiteChecker,
            AIResearchDepartmentManager departments,
            Func<AIModelGameDate> dateProvider = null,
            decimal baseComputeCapacity = 1m,
            Func<AIModelTechnologyCatalog> technologyCatalogProvider = null)
        {
            if (baseComputeCapacity <= 0m)
                throw new ArgumentOutOfRangeException(nameof(baseComputeCapacity));
            _contextProvider = contextProvider ?? throw new ArgumentNullException(nameof(contextProvider));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _prerequisiteChecker = prerequisiteChecker ??
                throw new ArgumentNullException(nameof(prerequisiteChecker));
            _departments = departments ?? throw new ArgumentNullException(nameof(departments));
            _technologyCatalogProvider = technologyCatalogProvider;
            _dateProvider = dateProvider ?? (() => new AIModelGameDate(1, 1, 0));
            _defaultComputeCapacity = baseComputeCapacity;
            _baseComputeCapacity = baseComputeCapacity;
            _assignments = new AIModelDepartmentAssignmentManager(
                this,
                _departments);
            _departments.DepartmentIdentityInvalidated += _assignments.OnDepartmentIdentityInvalidated;
        }

        public void Initialize()
        {
        }

        public void OnNewGame()
        {
            ResetState();
        }

        public void OnSaveLoaded()
        {
            _assignments.RemoveInvalidDepartments();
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
            _departments.DepartmentIdentityInvalidated -= _assignments.OnDepartmentIdentityInvalidated;
        }

        public void ResetState()
        {
            lock (_lock)
            {
                _models.Clear();
                _projects.Clear();
                _trainingContributions.Clear();
                _trainingContributionSources.Clear();
                _trainingContributionIds.Clear();
                _trainingContributionConsumption.Clear();
                _technologyProjects.Clear();
                _taskContributions.Clear();
                _taskContributionSources.Clear();
                _taskContributionIds.Clear();
                _taskContributionSettlements.Clear();
                _evidenceAuthorityEpoch = Guid.NewGuid();
                _consumptionLedgerRevision = 0;
                _technologyRegistryRevision = 0;
                _workAllocationLedger = new AIModelWorkAllocationLedger();
                _modelSequence = 0;
                _projectSequence = 0;
                _baseComputeCapacity = _defaultComputeCapacity;
                _lastProcessedTrainingWeek = null;
            }
            _assignments.ResetState();
        }

        public bool TryCreateModel(
            string modelId,
            string specializationId,
            out AIModel model,
            out string error)
        {
            model = null;
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
                return false;
            if (!_catalog.TryGetDefinition(specializationId, out AIModelDefinition specialization))
            {
                error = $"Specialization '{specializationId}' is not registered.";
                return false;
            }

            try
            {
                AIModel.RequireIdentifier(modelId, nameof(modelId));
                AIModelGameDate createdDate = _dateProvider();
                var candidate = new AIModel(
                    modelId,
                    context.CampaignId.Value.ToString("D"),
                    context.CompanyId.Value.ToString(CultureInfo.InvariantCulture),
                    specialization.Id,
                    createdDate);

                lock (_lock)
                {
                    if (_models.ContainsKey(modelId))
                    {
                        error = $"Model ID '{modelId}' already exists.";
                        return false;
                    }
                    _models.Add(modelId, candidate);
                    model = candidate;
                }

                error = null;
                return true;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                error = $"Model creation was rejected: {ex.Message}";
                return false;
            }
        }

        public bool TryCreateModel(
            string specializationId,
            out AIModel model,
            out string error)
        {
            model = null;
            lock (_lock)
            {
                int next = _modelSequence + 1;
                string modelId = "model-" + next.ToString("D8", CultureInfo.InvariantCulture);
                if (!TryCreateModel(modelId, specializationId, out model, out error))
                    return false;
                _modelSequence = next;
                return true;
            }
        }

        public bool TryGetOwnedModel(string modelId, out AIModel model, out string error)
        {
            model = null;
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
                return false;
            lock (_lock)
            {
                if (!_models.TryGetValue(modelId ?? string.Empty, out AIModel found))
                {
                    error = $"Model '{modelId}' does not exist.";
                    return false;
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(found, context))
                {
                    error = "The model is not owned by the current campaign and company.";
                    return false;
                }

                model = found;
                error = null;
                return true;
            }
        }

        public bool TryGetOwnedModels(
            out IReadOnlyList<AIModel> models,
            out string error)
        {
            models = Array.Empty<AIModel>();
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
                return false;
            lock (_lock)
            {
                AIModel[] owned = _models.Values
                    .Where(model => AIModelOwnershipValidator.IsOwnedBy(model, context))
                    .OrderBy(model => model.ModelId, StringComparer.Ordinal)
                    .ToArray();
                models = Array.AsReadOnly(owned);
                error = null;
                return true;
            }
        }

        public bool TryCreateInitialProject(
            string projectId,
            string modelId,
            out AIModelTrainingProject project,
            out string error)
        {
            project = null;
            if (!TryGetOwnedModel(modelId, out AIModel model, out error))
                return false;
            if (!_catalog.TryGetDefinition(model.TypeId, out AIModelDefinition specialization) ||
                !HasValidRequirements(specialization))
            {
                error = "The model specialization is missing or its training requirements are invalid.";
                return false;
            }
            AIModelPrerequisiteCheckResult prerequisites =
                _prerequisiteChecker.Check(specialization);
            if (!prerequisites.IsEligible)
            {
                error = "Research prerequisites are unavailable or incomplete.";
                return false;
            }

            lock (_lock)
            {
                if (_projects.ContainsKey(projectId ?? string.Empty))
                {
                    error = $"Project ID '{projectId}' already exists.";
                    return false;
                }
                if (_projects.Values.Any(existing =>
                    existing.TargetModelId == modelId &&
                    existing.Kind == AIModelTrainingProjectKind.InitialDevelopment &&
                    IsActive(existing.State)))
                {
                    error = "This model already has an active initial training project.";
                    return false;
                }

                try
                {
                    project = AIModelTrainingProject.CreateInitialDevelopment(projectId, model);
                }
                catch (ArgumentException ex)
                {
                    error = $"Initial project creation was rejected: {ex.Message}";
                    return false;
                }

                _projects.Add(project.ProjectId, project);
                _models[modelId] = model.WithLifecycleState(AIModelLifecycleState.Training);
                _projectSequence++;
                error = null;
                return true;
            }
        }

        public bool TryCreateImprovementProject(
            string projectId,
            string modelId,
            out AIModelTrainingProject project,
            out string error)
        {
            project = null;
            if (!TryGetOwnedModel(modelId, out AIModel model, out error))
                return false;
            if (model.CurrentVersionNumber <= 0)
            {
                error = "Improvement projects require a released source version.";
                return false;
            }
            if (!_catalog.TryGetDefinition(model.TypeId, out AIModelDefinition specialization) ||
                !HasValidRequirements(specialization))
            {
                error = "The model specialization is missing or its training requirements are invalid.";
                return false;
            }
            AIModelPrerequisiteCheckResult prerequisites =
                _prerequisiteChecker.Check(specialization);
            if (!prerequisites.IsEligible)
            {
                error = "Research prerequisites are unavailable or incomplete.";
                return false;
            }

            lock (_lock)
            {
                if (_projects.ContainsKey(projectId ?? string.Empty))
                {
                    error = $"Project ID '{projectId}' already exists.";
                    return false;
                }
                if (_projects.Values.Any(existing =>
                    existing.TargetModelId == modelId &&
                    existing.Kind == AIModelTrainingProjectKind.Improvement &&
                    IsActive(existing.State)))
                {
                    error = "This model already has an active improvement project.";
                    return false;
                }

                try
                {
                    project = AIModelTrainingProject.CreateImprovement(
                        projectId,
                        model,
                        model.CurrentVersionNumber);
                }
                catch (ArgumentException ex)
                {
                    error = $"Improvement project creation was rejected: {ex.Message}";
                    return false;
                }

                _projects.Add(project.ProjectId, project);
                _models[modelId] = model.WithLifecycleState(AIModelLifecycleState.Training);
                _projectSequence++;
                error = null;
                return true;
            }
        }

        public bool TryGetOwnedProject(
            string projectId,
            out AIModelTrainingProject project,
            out string error)
        {
            project = null;
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
                return false;
            lock (_lock)
            {
                if (!_projects.TryGetValue(projectId ?? string.Empty, out AIModelTrainingProject found))
                {
                    error = $"Project '{projectId}' does not exist.";
                    return false;
                }

                if (!AIModelOwnershipValidator.IsOwnedBy(
                    found.CampaignId,
                    found.OwnerCompanyId,
                    context))
                {
                    error = "The project is not owned by the current campaign and company.";
                    return false;
                }
                project = found;
                error = null;
                return true;
            }
        }

        public bool TryGetOwnedProjects(
            out IReadOnlyList<AIModelTrainingProject> projects,
            out string error)
        {
            projects = Array.Empty<AIModelTrainingProject>();
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
                return false;
            lock (_lock)
            {
                AIModelTrainingProject[] owned = _projects.Values
                    .Where(project => AIModelOwnershipValidator.IsOwnedBy(
                        project.CampaignId,
                        project.OwnerCompanyId,
                        context))
                    .OrderBy(project => project.ProjectId, StringComparer.Ordinal)
                    .ToArray();
                projects = Array.AsReadOnly(owned);
                error = null;
                return true;
            }
        }

        public bool TryCreateTechnologyProjectState(
            string projectId,
            AIModelTechnologyStateSet baselineStates,
            AIModelTechnologyCatalog technologyCatalog,
            out AIModelProjectTechnologyState technologyState,
            out string error)
        {
            technologyState = null;
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
                return false;
            if (baselineStates == null || technologyCatalog == null)
            {
                error = "Technology baseline and catalog are required.";
                return false;
            }

            lock (_lock)
            {
                if (!_projects.TryGetValue(projectId ?? string.Empty, out AIModelTrainingProject project))
                {
                    error = $"Training project '{projectId}' does not exist.";
                    return false;
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        project.CampaignId,
                        project.OwnerCompanyId,
                        context) ||
                    !_models.TryGetValue(project.TargetModelId, out AIModel model) ||
                    !AIModelOwnershipValidator.IsOwnedBy(model, context))
                {
                    error = "Technology project or model is not owned by the active campaign and company.";
                    return false;
                }
                if (_technologyProjects.ContainsKey(project.ProjectId))
                {
                    error = $"Technology state for project '{project.ProjectId}' is already registered.";
                    return false;
                }

                AIModelProjectTechnologyResult created =
                    AIModelProjectTechnologyState.Create(
                        project,
                        model,
                        baselineStates,
                        _catalog,
                        technologyCatalog);
                if (!created.Succeeded || created.State == null)
                {
                    error = created.Error ?? "Technology project state creation failed.";
                    return false;
                }

                long nextRegistryRevision = checked(_technologyRegistryRevision + 1);
                _technologyProjects.Add(project.ProjectId, created.State);
                _technologyRegistryRevision = nextRegistryRevision;
                technologyState = created.State;
                error = null;
                return true;
            }
        }

        public bool TryGetTechnologyProjectState(
            string projectId,
            out AIModelProjectTechnologyState technologyState,
            out string error)
        {
            technologyState = null;
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
                return false;
            lock (_lock)
            {
                if (!_technologyProjects.TryGetValue(
                        projectId ?? string.Empty,
                        out AIModelProjectTechnologyState found))
                {
                    error = $"Technology state for project '{projectId}' is not registered.";
                    return false;
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        found.CampaignId,
                        found.OwnerCompanyId,
                        context))
                {
                    error = "Technology state is not owned by the active campaign and company.";
                    return false;
                }
                technologyState = found;
                error = null;
                return true;
            }
        }

        public bool TryGetTechnologyObjective(
            string objectiveId,
            out AIModelProjectTechnologyState technologyState,
            out AIModelTechnologyDevelopmentObjective objective,
            out string error)
        {
            technologyState = null;
            objective = null;
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
                return false;
            lock (_lock)
            {
                foreach (AIModelProjectTechnologyState candidate in _technologyProjects.Values
                    .OrderBy(state => state.ProjectId, StringComparer.Ordinal))
                {
                    if (!candidate.Objectives.TryGetValue(
                            objectiveId ?? string.Empty,
                            out AIModelTechnologyDevelopmentObjective found))
                        continue;
                    if (!AIModelOwnershipValidator.IsOwnedBy(
                            candidate.CampaignId,
                            candidate.OwnerCompanyId,
                            context))
                    {
                        error = "Technology objective is not owned by the active campaign and company.";
                        return false;
                    }
                    technologyState = candidate;
                    objective = found;
                    error = null;
                    return true;
                }
            }
            error = $"Technology objective '{objectiveId}' is not registered.";
            return false;
        }

        public AIModelProjectTechnologyResult TryCreateTechnologyObjective(
            string projectId,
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
            if (!TryResolveContext(out PlayerCompanyContextResult context, out string contextError))
                return TechnologyFailure(AIModelProjectTechnologyStatus.InvalidProject, contextError);
            lock (_lock)
            {
                if (!_technologyProjects.TryGetValue(
                        projectId ?? string.Empty,
                        out AIModelProjectTechnologyState state) ||
                    !_projects.TryGetValue(projectId ?? string.Empty, out AIModelTrainingProject project) ||
                    !_models.TryGetValue(project.TargetModelId, out AIModel model))
                {
                    return TechnologyFailure(
                        AIModelProjectTechnologyStatus.InvalidProject,
                        $"Technology project '{projectId}' is not registered or its live model is unavailable.");
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        state.CampaignId,
                        state.OwnerCompanyId,
                        context))
                {
                    return TechnologyFailure(
                        AIModelProjectTechnologyStatus.LiveProjectMismatch,
                        "Technology project is not owned by the active campaign and company.");
                }
                if (_technologyProjects.Values.Any(candidate =>
                    candidate.Objectives.ContainsKey(objectiveId ?? string.Empty)))
                {
                    return TechnologyFailure(
                        AIModelProjectTechnologyStatus.DuplicateObjective,
                        $"Technology objective '{objectiveId}' is already registered.");
                }

                AIModelProjectTechnologyResult result = state.TryCreateObjectiveForLiveProject(
                    project,
                    model,
                    objectiveId,
                    technologyId,
                    operationKind,
                    expectedStartingState,
                    targetDevelopmentLevel,
                    progressionPolicyId,
                    progressionPolicyVersion,
                    requirementEvaluator,
                    researchStates,
                    policyRegistry);
                if (result.Succeeded && result.State != null)
                {
                    long nextRegistryRevision = checked(_technologyRegistryRevision + 1);
                    _technologyProjects[project.ProjectId] = result.State;
                    _technologyRegistryRevision = nextRegistryRevision;
                }
                return result;
            }
        }

        public AIModelProjectTechnologyResult TryRefreshTechnologyObjective(
            string objectiveId,
            AIModelTechnologyProgressionPolicyRegistry policyRegistry)
        {
            if (!TryResolveContext(out PlayerCompanyContextResult context, out string contextError))
                return TechnologyFailure(AIModelProjectTechnologyStatus.LiveProjectMismatch, contextError);
            lock (_lock)
            {
                if (!TryFindTechnologyObjective_NoLock(
                        objectiveId,
                        out AIModelProjectTechnologyState state,
                        out AIModelTechnologyDevelopmentObjective objective) ||
                    !_projects.TryGetValue(objective.ProjectId, out AIModelTrainingProject project) ||
                    !_models.TryGetValue(objective.ModelId, out AIModel model))
                {
                    return TechnologyFailure(
                        AIModelProjectTechnologyStatus.ObjectiveNotFound,
                        $"Technology objective '{objectiveId}' is not registered or its target is missing.");
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        state.CampaignId,
                        state.OwnerCompanyId,
                        context))
                    return TechnologyFailure(
                        AIModelProjectTechnologyStatus.LiveProjectMismatch,
                        "Technology objective is not owned by the active campaign and company.");

                AIModelProjectTechnologyResult result = state.TryRefreshObjectiveAvailability(
                    objectiveId,
                    project,
                    model,
                    policyRegistry);
                if (result.Succeeded && result.State != null &&
                    !ReferenceEquals(result.State, state))
                {
                    long nextRegistryRevision = checked(_technologyRegistryRevision + 1);
                    _technologyProjects[state.ProjectId] = result.State;
                    _technologyRegistryRevision = nextRegistryRevision;
                    if (result.Objective.Status == AIModelTechnologyObjectiveStatus.Invalidated)
                        _assignments.InvalidateTechnologyObjective_NoLock(
                            objectiveId,
                            result.Objective.LifecycleReason ==
                                AIModelTechnologyObjectiveLifecycleReason.SourceVersionStale
                                ? AIModelTaskLifecycleReason.SourceVersionStale
                                : AIModelTaskLifecycleReason.TargetInvalidated);
                }
                return result;
            }
        }

        public AIModelProjectTechnologyResult TryCancelTechnologyObjective(string objectiveId)
        {
            if (!TryResolveContext(out PlayerCompanyContextResult context, out string contextError))
                return TechnologyFailure(AIModelProjectTechnologyStatus.ObjectiveNotFound, contextError);
            lock (_lock)
            {
                if (!TryFindTechnologyObjective_NoLock(
                        objectiveId,
                        out AIModelProjectTechnologyState state,
                        out AIModelTechnologyDevelopmentObjective objective))
                    return TechnologyFailure(
                        AIModelProjectTechnologyStatus.ObjectiveNotFound,
                        $"Technology objective '{objectiveId}' is not registered.");
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        state.CampaignId,
                        state.OwnerCompanyId,
                        context))
                    return TechnologyFailure(
                        AIModelProjectTechnologyStatus.LiveProjectMismatch,
                        "Technology objective is not owned by the active campaign and company.");
                AIModelProjectTechnologyResult result = state.TryCancelObjective(objectiveId);
                if (result.Succeeded && result.State != null &&
                    !ReferenceEquals(result.State, state))
                {
                    long nextRegistryRevision = checked(_technologyRegistryRevision + 1);
                    _technologyProjects[state.ProjectId] = result.State;
                    _technologyRegistryRevision = nextRegistryRevision;
                    _assignments.InvalidateTechnologyObjective_NoLock(
                        objectiveId,
                        AIModelTaskLifecycleReason.ObjectiveUnavailable);
                }
                return result;
            }
        }

        public bool TryPrepareProject(string projectId, out string error)
        {
            if (!TryGetOwnedProject(projectId, out AIModelTrainingProject project, out error))
                return false;
            AIModelProjectTransitionResult result =
                project.TryTransitionTo(AIModelTrainingProjectState.Prepared);
            if (!result.Succeeded)
            {
                error = result.Error;
                return false;
            }

            lock (_lock)
            {
                if (!_projects.TryGetValue(projectId, out AIModelTrainingProject current) ||
                    !ReferenceEquals(current, project))
                {
                    error = "Project changed while preparation was being validated.";
                    return false;
                }
                _projects[projectId] = result.Project;
                RefreshModelLifecycle_NoLock(project.TargetModelId);
            }

            error = null;
            return true;
        }

        public bool TryStartProjectTraining(string projectId, out string error)
        {
            if (!TryGetOwnedProject(projectId, out AIModelTrainingProject project, out error))
                return false;
            if (! _assignments.HasAssignmentForProject(projectId))
            {
                error = "At least one AI Research Department must be assigned before training starts.";
                return false;
            }

            AIModelProjectTransitionResult result =
                project.TryTransitionTo(AIModelTrainingProjectState.Training);
            if (!result.Succeeded)
            {
                error = result.Error;
                return false;
            }

            lock (_lock)
            {
                if (!_projects.TryGetValue(projectId, out AIModelTrainingProject current) ||
                    !ReferenceEquals(current, project))
                {
                    error = "Project changed while training start was being validated.";
                    return false;
                }
                _projects[projectId] = result.Project;
                RefreshModelLifecycle_NoLock(project.TargetModelId);
            }

            error = null;
            return true;
        }

        public bool TryCancelProject(string projectId, out string error)
        {
            if (!TryGetOwnedProject(projectId, out AIModelTrainingProject project, out error))
                return false;
            AIModelProjectTransitionResult result =
                project.TryTransitionTo(AIModelTrainingProjectState.Cancelled);
            if (!result.Succeeded)
            {
                error = result.Error;
                return false;
            }

            lock (_lock)
            {
                if (!_projects.TryGetValue(projectId, out AIModelTrainingProject current) ||
                    !ReferenceEquals(current, project))
                {
                    error = "Project changed while cancellation was being validated.";
                    return false;
                }
                _projects[projectId] = result.Project;
                RefreshModelLifecycle_NoLock(project.TargetModelId);
                _assignments.RemoveAssignmentsForProject(projectId);
            }

            error = null;
            return true;
        }

        internal bool TryGetEvaluationInput(
            string projectId,
            out AIModelEvaluationInput input,
            out AIModelEvaluationStatus status,
            out string error)
        {
            input = null;
            status = AIModelEvaluationStatus.InvalidProject;
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
            {
                status = AIModelEvaluationStatus.ContextUnavailable;
                return false;
            }

            lock (_lock)
            {
                if (!TryResolveContext(
                        out PlayerCompanyContextResult currentContext,
                        out error) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                {
                    status = AIModelEvaluationStatus.ContextUnavailable;
                    error = error ?? "Player-company context changed before evaluation.";
                    return false;
                }
                context = currentContext;
                if (!_projects.TryGetValue(projectId ?? string.Empty, out AIModelTrainingProject project))
                {
                    error = $"Project '{projectId}' does not exist.";
                    return false;
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        project.CampaignId,
                        project.OwnerCompanyId,
                        context))
                {
                    status = AIModelEvaluationStatus.OwnershipMismatch;
                    error = "Project is not owned by the current campaign and company.";
                    return false;
                }
                if (project.Evaluation != null ||
                    project.State == AIModelTrainingProjectState.EvaluatedPassed ||
                    project.State == AIModelTrainingProjectState.EvaluationFailed ||
                    project.State == AIModelTrainingProjectState.Released)
                {
                    status = AIModelEvaluationStatus.AlreadyEvaluated;
                    error = null;
                    return false;
                }
                if (project.State != AIModelTrainingProjectState.TrainingCompleted)
                {
                    error = $"Project state '{project.State}' is not eligible for evaluation.";
                    return false;
                }
                if (!_models.TryGetValue(project.TargetModelId, out AIModel model))
                {
                    error = "The target model does not exist.";
                    return false;
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(model, context) ||
                    !string.Equals(model.CampaignId, project.CampaignId, StringComparison.Ordinal) ||
                    !string.Equals(model.OwnerCompanyId, project.OwnerCompanyId, StringComparison.Ordinal) ||
                    !string.Equals(model.ModelId, project.TargetModelId, StringComparison.Ordinal))
                {
                    status = AIModelEvaluationStatus.OwnershipMismatch;
                    error = "Project and model ownership or identity does not match.";
                    return false;
                }
                if (!_catalog.TryGetDefinition(model.TypeId, out AIModelDefinition specialization))
                {
                    status = AIModelEvaluationStatus.InvalidSpecialization;
                    error = $"Specialization '{model.TypeId}' is not registered.";
                    return false;
                }
                if (specialization.TrainingRequirements == null ||
                    project.TrainingWorkCompleted != specialization.TrainingRequirements.RequiredWork ||
                    project.CompletedTrainingWeeks < specialization.TrainingRequirements.MinimumWeeks)
                {
                    status = AIModelEvaluationStatus.InvalidTrainingRecord;
                    error = "Project training work or minimum duration is incomplete.";
                    return false;
                }
                if (project.Kind == AIModelTrainingProjectKind.InitialDevelopment)
                {
                    if (project.SourceVersionNumber.HasValue || model.CurrentVersionNumber != 0)
                    {
                        status = AIModelEvaluationStatus.InvalidSourceVersion;
                        error = "Initial project has an invalid source-version relationship.";
                        return false;
                    }
                }
                else if (project.Kind == AIModelTrainingProjectKind.Improvement &&
                    (!project.SourceVersionNumber.HasValue ||
                     project.SourceVersionNumber.Value != model.CurrentVersionNumber ||
                     !model.Versions.Any(version =>
                         version.VersionNumber == project.SourceVersionNumber.Value)))
                {
                    status = AIModelEvaluationStatus.InvalidSourceVersion;
                    error = "Improvement project source is missing, stale, or no longer current.";
                    return false;
                }

                try
                {
                    var consumed = new List<AIModelConsumedContribution>();
                    decimal consumedTotal = 0m;
                    foreach (AIModelTrainingContribution contribution in _trainingContributions
                        .Where(item => string.Equals(
                            item.TrainingProjectId,
                            project.ProjectId,
                            StringComparison.Ordinal)))
                    {
                        if (!AIModelOwnershipValidator.IsOwnedBy(
                                contribution.CampaignId,
                                contribution.OwnerCompanyId,
                                context) ||
                            !string.Equals(contribution.ModelId, model.ModelId, StringComparison.Ordinal) ||
                            !string.Equals(contribution.SpecializationId, model.TypeId, StringComparison.Ordinal) ||
                            contribution.SourceVersionNumber != project.SourceVersionNumber)
                        {
                            status = AIModelEvaluationStatus.InvalidTrainingRecord;
                            error = "A training contribution has mismatched ownership or target identity.";
                            return false;
                        }
                        if (!_trainingContributionConsumption.TryGetValue(
                                contribution.ContributionId,
                                out decimal consumedWork))
                            continue;
                        if (consumedWork <= 0m || consumedWork > contribution.ContributionValue)
                        {
                            status = AIModelEvaluationStatus.InvalidTrainingRecord;
                            error = "A training contribution has invalid consumed work.";
                            return false;
                        }
                        consumedTotal = checked(consumedTotal + consumedWork);
                        consumed.Add(new AIModelConsumedContribution(contribution, consumedWork));
                    }
                    if (consumedTotal != project.TrainingWorkCompleted ||
                        consumedTotal != specialization.TrainingRequirements.RequiredWork)
                    {
                        status = AIModelEvaluationStatus.InvalidTrainingRecord;
                        error = "Consumed training work does not match the project completion record.";
                        return false;
                    }

                    input = new AIModelEvaluationInput(
                        context,
                        model,
                        project,
                        specialization,
                        Array.AsReadOnly(consumed.ToArray()));
                    status = AIModelEvaluationStatus.EvaluatedPassed;
                    error = null;
                    return true;
                }
                catch (OverflowException)
                {
                    status = AIModelEvaluationStatus.InvalidTrainingRecord;
                    error = "Training contribution accounting exceeded its supported range.";
                    return false;
                }
            }
        }

        internal bool TryCommitEvaluation(
            AIModelTrainingProject expectedProject,
            PlayerCompanyContextResult expectedContext,
            ModelEvaluationResult evaluation,
            out AIModelEvaluationStatus status,
            out string error)
        {
            status = AIModelEvaluationStatus.InternalFailure;
            error = null;
            if (expectedProject == null || evaluation == null)
            {
                status = AIModelEvaluationStatus.InvalidProject;
                error = "Evaluation commit inputs are incomplete.";
                return false;
            }

            lock (_lock)
            {
                if (!TryResolveContext(
                        out PlayerCompanyContextResult currentContext,
                        out error) ||
                    currentContext.CampaignId != expectedContext.CampaignId ||
                    currentContext.CompanyId != expectedContext.CompanyId)
                {
                    status = AIModelEvaluationStatus.ContextUnavailable;
                    error = error ?? "Player-company context changed during evaluation.";
                    return false;
                }
                if (!_projects.TryGetValue(expectedProject.ProjectId, out AIModelTrainingProject current) ||
                    !ReferenceEquals(current, expectedProject) ||
                    current.State != AIModelTrainingProjectState.TrainingCompleted ||
                    current.Evaluation != null)
                {
                    status = AIModelEvaluationStatus.InvalidProject;
                    error = "Project changed before the evaluation could be recorded.";
                    return false;
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(current.CampaignId, current.OwnerCompanyId, currentContext) ||
                    !_models.TryGetValue(current.TargetModelId, out AIModel model) ||
                    !AIModelOwnershipValidator.IsOwnedBy(model, currentContext) ||
                    !string.Equals(evaluation.CampaignId, current.CampaignId, StringComparison.Ordinal) ||
                    !string.Equals(evaluation.OwnerCompanyId, current.OwnerCompanyId, StringComparison.Ordinal) ||
                    !string.Equals(evaluation.ModelId, current.TargetModelId, StringComparison.Ordinal) ||
                    !string.Equals(evaluation.ProjectId, current.ProjectId, StringComparison.Ordinal) ||
                    !string.Equals(evaluation.SpecializationId, model.TypeId, StringComparison.Ordinal) ||
                    evaluation.SourceVersionNumber != current.SourceVersionNumber)
                {
                    status = AIModelEvaluationStatus.OwnershipMismatch;
                    error = "Evaluation identity does not match the current project owner or target.";
                    return false;
                }

                AIModelTrainingProjectState nextState = evaluation.Passed
                    ? AIModelTrainingProjectState.EvaluatedPassed
                    : AIModelTrainingProjectState.EvaluationFailed;
                AIModelProjectTransitionResult transition =
                    current.TryTransitionTo(nextState, evaluation);
                if (!transition.Succeeded)
                {
                    status = AIModelEvaluationStatus.InvalidProject;
                    error = transition.Error;
                    return false;
                }

                _projects[current.ProjectId] = transition.Project;
                RefreshModelLifecycle_NoLock(current.TargetModelId);
                status = evaluation.Passed
                    ? AIModelEvaluationStatus.EvaluatedPassed
                    : AIModelEvaluationStatus.EvaluatedFailed;
                return true;
            }
        }

        public bool TryReleaseVersion(
            string projectId,
            ModelEvaluationResult evaluation,
            out AIModelVersion version,
            out AIModelEvaluationStatus status,
            out string error)
        {
            version = null;
            status = AIModelEvaluationStatus.ReleaseConflict;
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
            {
                status = AIModelEvaluationStatus.ContextUnavailable;
                return false;
            }
            if (evaluation == null || !evaluation.Passed)
            {
                error = "A complete passing evaluation is required before release.";
                return false;
            }

            lock (_lock)
            {
                if (!TryResolveContext(
                        out PlayerCompanyContextResult currentContext,
                        out error) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                {
                    status = AIModelEvaluationStatus.ContextUnavailable;
                    error = error ?? "Player-company context changed before release.";
                    return false;
                }
                context = currentContext;
                if (!_projects.TryGetValue(projectId ?? string.Empty, out AIModelTrainingProject project))
                {
                    error = $"Project '{projectId}' does not exist.";
                    return false;
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        project.CampaignId,
                        project.OwnerCompanyId,
                        context))
                {
                    status = AIModelEvaluationStatus.OwnershipMismatch;
                    error = "Project is not owned by the current campaign and company.";
                    return false;
                }
                if (!_models.TryGetValue(project.TargetModelId, out AIModel model) ||
                    !AIModelOwnershipValidator.IsOwnedBy(model, context) ||
                    !string.Equals(project.CampaignId, model.CampaignId, StringComparison.Ordinal) ||
                    !string.Equals(project.OwnerCompanyId, model.OwnerCompanyId, StringComparison.Ordinal))
                {
                    status = AIModelEvaluationStatus.OwnershipMismatch;
                    error = "Project model is missing or has mismatched ownership.";
                    return false;
                }

                if (project.State == AIModelTrainingProjectState.Released)
                {
                    version = model.Versions.FirstOrDefault(item =>
                        string.Equals(item.ProjectId, project.ProjectId, StringComparison.Ordinal));
                    if (version != null &&
                        string.Equals(version.EvaluationResultId, evaluation.ResultId, StringComparison.Ordinal) &&
                        project.Evaluation != null &&
                        ReferenceEquals(project.Evaluation, evaluation) &&
                        string.Equals(project.Evaluation.ResultId, evaluation.ResultId, StringComparison.Ordinal))
                    {
                        status = AIModelEvaluationStatus.Released;
                        error = null;
                        return true;
                    }
                    error = "Project has already been released with a different or missing evaluation.";
                    return false;
                }

                if (project.State != AIModelTrainingProjectState.EvaluatedPassed ||
                    project.Evaluation == null ||
                    !ReferenceEquals(project.Evaluation, evaluation) ||
                    !project.Evaluation.Passed ||
                    !string.Equals(project.Evaluation.ResultId, evaluation.ResultId, StringComparison.Ordinal) ||
                    !string.Equals(project.Evaluation.ModelId, evaluation.ModelId, StringComparison.Ordinal) ||
                    !string.Equals(project.Evaluation.ProjectId, evaluation.ProjectId, StringComparison.Ordinal) ||
                    !string.Equals(evaluation.ModelId, model.ModelId, StringComparison.Ordinal) ||
                    !string.Equals(evaluation.ProjectId, project.ProjectId, StringComparison.Ordinal) ||
                    !string.Equals(evaluation.CampaignId, project.CampaignId, StringComparison.Ordinal) ||
                    !string.Equals(evaluation.OwnerCompanyId, project.OwnerCompanyId, StringComparison.Ordinal) ||
                    !string.Equals(evaluation.SpecializationId, model.TypeId, StringComparison.Ordinal) ||
                    evaluation.SourceVersionNumber != project.SourceVersionNumber)
                {
                    error = "The stored passing evaluation does not match this eligible release project.";
                    return false;
                }
                if (!_catalog.TryGetDefinition(model.TypeId, out _))
                {
                    status = AIModelEvaluationStatus.InvalidSpecialization;
                    error = "The model specialization is no longer registered.";
                    return false;
                }

                int nextVersion;
                try
                {
                    nextVersion = checked(model.CurrentVersionNumber + 1);
                }
                catch (OverflowException)
                {
                    status = AIModelEvaluationStatus.ReleaseConflict;
                    error = "Model version sequence exceeded its supported range.";
                    return false;
                }
                if (project.Kind == AIModelTrainingProjectKind.InitialDevelopment)
                {
                    if (model.CurrentVersionNumber != 0 ||
                        project.SourceVersionNumber.HasValue ||
                        nextVersion != 1)
                    {
                        status = AIModelEvaluationStatus.ReleaseConflict;
                        error = "Initial release would conflict with existing version history.";
                        return false;
                    }
                }
                else if (project.Kind == AIModelTrainingProjectKind.Improvement)
                {
                    if (!project.SourceVersionNumber.HasValue ||
                        project.SourceVersionNumber.Value != model.CurrentVersionNumber ||
                        !model.Versions.Any(item =>
                            item.VersionNumber == project.SourceVersionNumber.Value &&
                            string.Equals(item.ModelId, model.ModelId, StringComparison.Ordinal)) ||
                        project.SourceVersionNumber.Value + 1 != nextVersion)
                    {
                        status = AIModelEvaluationStatus.InvalidSourceVersion;
                        error = "Improvement project source version is stale or no longer belongs to this model.";
                        return false;
                    }
                }
                else
                {
                    error = "Project kind is invalid for version release.";
                    return false;
                }
                if (model.Versions.Any(item =>
                        string.Equals(item.ProjectId, project.ProjectId, StringComparison.Ordinal)) ||
                    _projects.Values.Any(item =>
                        !string.Equals(item.ProjectId, project.ProjectId, StringComparison.Ordinal) &&
                        item.State == AIModelTrainingProjectState.Released &&
                        string.Equals(item.TargetModelId, model.ModelId, StringComparison.Ordinal) &&
                        item.Evaluation != null &&
                        item.Evaluation.ResultId == evaluation.ResultId))
                {
                    status = AIModelEvaluationStatus.ReleaseConflict;
                    error = "A version has already been released for this project or evaluation.";
                    return false;
                }

                if (!TryCreateReleaseTechnologySnapshot_NoLock(
                        project,
                        model,
                        out AIModelTechnologySnapshot technologySnapshot,
                        out error))
                {
                    status = AIModelEvaluationStatus.ReleaseConflict;
                    return false;
                }

                try
                {
                    AIModelProjectTransitionResult transition =
                        project.TryTransitionTo(AIModelTrainingProjectState.Released);
                    if (!transition.Succeeded)
                    {
                        error = transition.Error;
                        return false;
                    }
                    AIModelVersion candidate = new AIModelVersion(
                        model.ModelId,
                        nextVersion,
                        transition.Project,
                        evaluation,
                        _dateProvider(),
                        technologySnapshot);
                    AIModel updatedModel = model.WithReleasedVersion(candidate);

                    _projects[project.ProjectId] = transition.Project;
                    _models[model.ModelId] = updatedModel;
                    _assignments.RemoveAssignmentsForProject(project.ProjectId);
                    version = candidate;
                    status = AIModelEvaluationStatus.Released;
                    error = null;
                    return true;
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[AIModelManager] Version release failed for project '{projectId}': {ex}");
                    status = AIModelEvaluationStatus.ReleaseConflict;
                    error = $"Version release was rejected: {ex.Message}";
                    return false;
                }
            }
        }

        private bool TryCreateReleaseTechnologySnapshot_NoLock(
            AIModelTrainingProject project,
            AIModel model,
            out AIModelTechnologySnapshot snapshot,
            out string error)
        {
            snapshot = null;
            error = null;
            if (_technologyProjects.TryGetValue(
                    project.ProjectId,
                    out AIModelProjectTechnologyState technologyState))
            {
                return technologyState.TryCreateReleaseSnapshot(
                    project,
                    model,
                    out snapshot,
                    out error);
            }

            if (project.Kind == AIModelTrainingProjectKind.InitialDevelopment)
            {
                snapshot = AIModelTechnologySnapshot.Empty;
                return true;
            }

            AIModelVersion sourceVersion = model.Versions.FirstOrDefault(item =>
                item.VersionNumber == project.SourceVersionNumber &&
                string.Equals(item.ModelId, model.ModelId, StringComparison.Ordinal));
            if (sourceVersion == null || sourceVersion.TechnologySnapshot == null)
            {
                error = "The source version's technology snapshot is unavailable.";
                return false;
            }

            snapshot = sourceVersion.TechnologySnapshot;
            return true;
        }

        internal bool IsOwnedActiveProject(
            string projectId,
            PlayerCompanyContextResult context,
            out AIModelTrainingProject project,
            out string error)
        {
            project = null;
            error = null;
            if (context == null || !context.IsAvailable)
            {
                error = "Player company context is unavailable.";
                return false;
            }

            lock (_lock)
            {
                if (!_projects.TryGetValue(projectId ?? string.Empty, out AIModelTrainingProject found))
                {
                    error = $"Project '{projectId}' does not exist.";
                    return false;
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(
                    found.CampaignId,
                    found.OwnerCompanyId,
                    context))
                {
                    error = "The project is not owned by the current campaign and company.";
                    return false;
                }
                if (!IsAssignmentEligible(found.State))
                {
                    error = $"Project state '{found.State}' does not allow department assignment.";
                    return false;
                }
                if (!_models.TryGetValue(found.TargetModelId, out AIModel model) ||
                    !AIModelOwnershipValidator.IsOwnedBy(model, context))
                {
                    error = "The project's model is missing or has mismatched ownership.";
                    return false;
                }
                project = found;
                return true;
            }
        }

        internal AIModelTrainingRoutingStatus TryGetOwnedTrainingTarget(
            string projectId,
            PlayerCompanyContextResult context,
            out AIModelTrainingProject project,
            out AIModel model,
            out string error)
        {
            project = null;
            model = null;
            error = null;
            if (context == null || !context.IsAvailable ||
                !context.CampaignId.HasValue || context.CampaignId.Value == Guid.Empty ||
                !context.CompanyId.HasValue || context.CompanyId.Value <= 0)
            {
                error = "Player-company context is unavailable.";
                return AIModelTrainingRoutingStatus.CampaignUnavailable;
            }

            lock (_lock)
            {
                if (!_projects.TryGetValue(projectId ?? string.Empty, out project))
                {
                    error = $"Project '{projectId}' does not exist.";
                    return AIModelTrainingRoutingStatus.ProjectNotFound;
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        project.CampaignId,
                        project.OwnerCompanyId,
                        context))
                {
                    error = "The project is not owned by the current campaign and company.";
                    project = null;
                    return AIModelTrainingRoutingStatus.OwnershipMismatch;
                }
                if (project.State != AIModelTrainingProjectState.Training)
                {
                    error = $"Project state '{project.State}' does not accept work contributions.";
                    return AIModelTrainingRoutingStatus.ProjectNotActive;
                }
                if (!_models.TryGetValue(project.TargetModelId, out model))
                {
                    error = "The project's model does not exist.";
                    project = null;
                    return AIModelTrainingRoutingStatus.ModelNotFound;
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(model, context) ||
                    !string.Equals(project.TargetModelId, model.ModelId, StringComparison.Ordinal) ||
                    !string.Equals(project.CampaignId, model.CampaignId, StringComparison.Ordinal) ||
                    !string.Equals(project.OwnerCompanyId, model.OwnerCompanyId, StringComparison.Ordinal))
                {
                    error = "The project and model ownership or target identity does not match.";
                    project = null;
                    model = null;
                    return AIModelTrainingRoutingStatus.OwnershipMismatch;
                }
                return AIModelTrainingRoutingStatus.Ready;
            }
        }

        internal bool TryCreateModelTrainingTaskIdentity_NoLock(
            string projectId,
            out AIModelTaskIdentity identity,
            out string error)
        {
            return TryCreateModelTrainingTaskIdentity_NoLock(
                projectId,
                null,
                out identity,
                out error);
        }

        internal bool TryCreateModelTrainingTaskIdentity_NoLock(
            string projectId,
            IDictionary<string, AIModelTrainingProject> candidateProjects,
            out AIModelTaskIdentity identity,
            out string error)
        {
            identity = null;
            IDictionary<string, AIModelTrainingProject> projects =
                candidateProjects ?? _projects;
            if (!projects.TryGetValue(projectId ?? string.Empty, out AIModelTrainingProject project))
            {
                error = $"Training project '{projectId}' does not exist.";
                return false;
            }
            if (!IsAssignmentEligible(project.State) ||
                !_models.TryGetValue(project.TargetModelId, out AIModel model) ||
                !string.Equals(project.CampaignId, model.CampaignId, StringComparison.Ordinal) ||
                !string.Equals(project.OwnerCompanyId, model.OwnerCompanyId, StringComparison.Ordinal) ||
                !string.Equals(project.TargetModelId, model.ModelId, StringComparison.Ordinal) ||
                !_catalog.TryGetDefinition(model.TypeId, out _))
            {
                error = "Training project is not eligible or its exact model identity is invalid.";
                return false;
            }
            if (project.SourceVersionNumber.HasValue &&
                (project.SourceVersionNumber.Value != model.CurrentVersionNumber ||
                 !model.Versions.Any(version =>
                     version.VersionNumber == project.SourceVersionNumber.Value)))
            {
                error = "Training project source-version identity is stale.";
                return false;
            }
            try
            {
                identity = AIModelTaskIdentity.ForModelTraining(project, model);
                error = null;
                return true;
            }
            catch (ArgumentException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        internal bool TryGetProjectState_NoLock(
            string projectId,
            out AIModelTrainingProject project)
        {
            return TryGetProjectState_NoLock(projectId, null, out project);
        }

        internal bool TryGetProjectState_NoLock(
            string projectId,
            IDictionary<string, AIModelTrainingProject> candidateProjects,
            out AIModelTrainingProject project)
        {
            IDictionary<string, AIModelTrainingProject> projects =
                candidateProjects ?? _projects;
            return projects.TryGetValue(projectId ?? string.Empty, out project);
        }

        private bool TryCreateTechnologyTaskIdentity_NoLock(
            string objectiveId,
            out AIModelTaskIdentity identity,
            out string error)
        {
            identity = null;
            if (!TryFindTechnologyObjective_NoLock(
                    objectiveId,
                    out AIModelProjectTechnologyState state,
                    out AIModelTechnologyDevelopmentObjective objective) ||
                !_projects.TryGetValue(objective.ProjectId, out AIModelTrainingProject project) ||
                !_models.TryGetValue(objective.ModelId, out AIModel model))
            {
                error = $"Technology objective '{objectiveId}' is not registered or its target is missing.";
                return false;
            }
            if (objective.Status != AIModelTechnologyObjectiveStatus.Active ||
                !string.Equals(project.ProjectId, state.ProjectId, StringComparison.Ordinal) ||
                !string.Equals(project.TargetModelId, model.ModelId, StringComparison.Ordinal) ||
                !string.Equals(state.ModelId, model.ModelId, StringComparison.Ordinal) ||
                !string.Equals(state.CampaignId, project.CampaignId, StringComparison.Ordinal) ||
                !string.Equals(state.OwnerCompanyId, project.OwnerCompanyId, StringComparison.Ordinal) ||
                !string.Equals(state.SpecializationId, model.TypeId, StringComparison.Ordinal) ||
                project.SourceVersionNumber != state.SourceVersionNumber ||
                project.SourceVersionNumber != objective.SourceVersionNumber ||
                !string.Equals(
                    state.SourceVersionId,
                    objective.SourceVersionId,
                    StringComparison.Ordinal))
            {
                error = "Technology objective target identity, owner, or lifecycle is invalid.";
                return false;
            }
            if (project.SourceVersionNumber.HasValue &&
                (project.SourceVersionNumber.Value != model.CurrentVersionNumber ||
                 !model.Versions.Any(version =>
                     version.VersionNumber == project.SourceVersionNumber.Value) ||
                 !string.Equals(
                     state.SourceVersionId,
                     AIModelVersion.CreateVersionId(model.ModelId, project.SourceVersionNumber.Value),
                     StringComparison.Ordinal)))
            {
                error = "Technology objective source-version identity is stale.";
                return false;
            }
            try
            {
                identity = AIModelTaskIdentity.ForTechnologyDevelopment(state, objective);
                error = null;
                return true;
            }
            catch (ArgumentException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private bool TryFindTechnologyObjective_NoLock(
            string objectiveId,
            out AIModelProjectTechnologyState state,
            out AIModelTechnologyDevelopmentObjective objective)
        {
            foreach (AIModelProjectTechnologyState candidate in _technologyProjects.Values
                .OrderBy(item => item.ProjectId, StringComparer.Ordinal))
            {
                if (candidate.Objectives.TryGetValue(
                        objectiveId ?? string.Empty,
                        out objective))
                {
                    state = candidate;
                    return true;
                }
            }
            state = null;
            objective = null;
            return false;
        }

        internal bool IsTaskOwnedByCurrentContext_NoLock(
            AIModelTaskAssignment task)
        {
            if (task == null ||
                !TryResolveContext(out PlayerCompanyContextResult context, out _))
                return false;
            return AIModelOwnershipValidator.IsOwnedBy(
                task.Identity.CampaignId,
                task.Identity.OwnerCompanyId,
                context);
        }

        private bool TryResolveCurrentTaskIdentity_NoLock(
            string taskId,
            out AIModelTaskIdentity identity,
            out string error)
        {
            if (!_assignments.GetTask_NoLock(taskId).Succeeded)
            {
                identity = null;
                error = $"Task '{taskId}' is not registered.";
                return false;
            }
            AIModelTaskAssignment task = _assignments.GetTask_NoLock(taskId).Task;
            if (task.Identity.Type == AIModelTaskType.ModelTraining)
                return TryCreateModelTrainingTaskIdentity_NoLock(
                    task.Identity.ProjectId,
                    out identity,
                    out error);
            return TryCreateTechnologyTaskIdentity_NoLock(
                task.Identity.ObjectiveId,
                out identity,
                out error);
        }

        private bool TryValidateDepartment(
            int departmentId,
            int livePhysicalRoomType,
            out string error)
        {
            if (_departments.ResolveIdentity(
                    departmentId,
                    livePhysicalRoomType,
                    out _,
                    out string reason) == DepartmentIdentityResolution.Valid)
            {
                error = null;
                return true;
            }
            error = reason ?? "The room is not a verified AI Research Department.";
            return false;
        }

        internal AIModelTaskOperationResult TryAssignModelTrainingTask(
            int departmentId,
            int livePhysicalRoomType,
            string projectId)
        {
            if (!TryValidateDepartment(departmentId, livePhysicalRoomType, out string error))
                return TaskOperation(AIModelTaskOperationStatus.DepartmentNotFound, null, error);
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
                return TaskOperation(AIModelTaskOperationStatus.InvalidIdentity, null, error);
            lock (_lock)
            {
                if (!TryResolveContext(out PlayerCompanyContextResult currentContext, out error) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                    return TaskOperation(
                        AIModelTaskOperationStatus.InvalidIdentity,
                        null,
                        error ?? "Campaign/company identity changed during task assignment.");
                if (!TryCreateModelTrainingTaskIdentity_NoLock(
                        projectId,
                        out AIModelTaskIdentity identity,
                        out error))
                    return TaskOperation(AIModelTaskOperationStatus.InvalidTarget, null, error);
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        identity.CampaignId,
                        identity.OwnerCompanyId,
                        context))
                    return TaskOperation(
                        AIModelTaskOperationStatus.InvalidIdentity,
                        null,
                        "Training task is not owned by the active campaign and company.");
                return _assignments.Assign_NoLock(departmentId, identity);
            }
        }

        internal AIModelTaskOperationResult TryAssignTechnologyTask(
            int departmentId,
            int livePhysicalRoomType,
            string objectiveId)
        {
            if (!TryValidateDepartment(departmentId, livePhysicalRoomType, out string error))
                return TaskOperation(AIModelTaskOperationStatus.DepartmentNotFound, null, error);
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
                return TaskOperation(AIModelTaskOperationStatus.InvalidIdentity, null, error);
            lock (_lock)
            {
                if (!TryResolveContext(out PlayerCompanyContextResult currentContext, out error) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                    return TaskOperation(
                        AIModelTaskOperationStatus.InvalidIdentity,
                        null,
                        error ?? "Campaign/company identity changed during task assignment.");
                if (!TryCreateTechnologyTaskIdentity_NoLock(
                        objectiveId,
                        out AIModelTaskIdentity identity,
                        out error))
                    return TaskOperation(AIModelTaskOperationStatus.InvalidTarget, null, error);
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        identity.CampaignId,
                        identity.OwnerCompanyId,
                        context))
                    return TaskOperation(
                        AIModelTaskOperationStatus.InvalidIdentity,
                        null,
                        "Technology task is not owned by the active campaign and company.");
                return _assignments.Assign_NoLock(departmentId, identity);
            }
        }

        internal AIModelTaskOperationResult TryPauseDepartmentTask(
            int departmentId,
            int livePhysicalRoomType,
            string expectedTaskId,
            long? expectedRevision)
        {
            if (!TryValidateDepartment(departmentId, livePhysicalRoomType, out string error))
                return TaskOperation(AIModelTaskOperationStatus.DepartmentNotFound, null, error);
            if (!TryResolveContext(out _, out error))
                return TaskOperation(AIModelTaskOperationStatus.InvalidIdentity, null, error);
            lock (_lock)
            {
                if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
                    return TaskOperation(AIModelTaskOperationStatus.InvalidIdentity, null, error);
                AIModelTaskAssignment task = _assignments.GetActiveTask_NoLock(departmentId);
                if (task != null &&
                    !AIModelOwnershipValidator.IsOwnedBy(
                        task.Identity.CampaignId,
                        task.Identity.OwnerCompanyId,
                        context))
                    return TaskOperation(
                        AIModelTaskOperationStatus.InvalidIdentity,
                        null,
                        "Active task is not owned by the current campaign and company.");
                return _assignments.Pause_NoLock(
                    departmentId,
                    expectedTaskId,
                    expectedRevision);
            }
        }

        internal AIModelTaskOperationResult TryResumeDepartmentTask(
            int departmentId,
            int livePhysicalRoomType,
            string taskId,
            long? expectedRevision)
        {
            if (!TryValidateDepartment(departmentId, livePhysicalRoomType, out string error))
                return TaskOperation(AIModelTaskOperationStatus.DepartmentNotFound, null, error);
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
                return TaskOperation(AIModelTaskOperationStatus.InvalidIdentity, null, error);
            lock (_lock)
            {
                if (!TryResolveContext(out PlayerCompanyContextResult currentContext, out error) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                    return TaskOperation(
                        AIModelTaskOperationStatus.InvalidIdentity,
                        null,
                        error ?? "Campaign/company identity changed during task resumption.");
                AIModelTaskOperationResult registeredTask =
                    _assignments.GetTask_NoLock(taskId);
                if (!registeredTask.Succeeded ||
                    !string.Equals(
                        registeredTask.Task.Identity.CampaignId,
                        context.CampaignId.Value.ToString("D"),
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        registeredTask.Task.Identity.OwnerCompanyId,
                        context.CompanyId.Value.ToString(CultureInfo.InvariantCulture),
                        StringComparison.Ordinal))
                    return TaskOperation(
                        AIModelTaskOperationStatus.TaskNotFound,
                        null,
                        "Task is unavailable to the active campaign and company.");
                if (!TryResolveCurrentTaskIdentity_NoLock(
                        taskId,
                        out AIModelTaskIdentity currentIdentity,
                        out error))
                    return TaskOperation(AIModelTaskOperationStatus.InvalidTarget, null, error);
                return _assignments.Resume_NoLock(
                    departmentId,
                    currentIdentity,
                    taskId,
                    expectedRevision);
            }
        }

        internal AIModelTaskOperationResult TryGetActiveDepartmentTask(
            int departmentId,
            int livePhysicalRoomType,
            out AIModelTaskAssignment task,
            out string error)
        {
            task = null;
            if (!TryValidateDepartment(departmentId, livePhysicalRoomType, out error))
                return TaskOperation(AIModelTaskOperationStatus.DepartmentNotFound, null, error);
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
                return TaskOperation(AIModelTaskOperationStatus.InvalidIdentity, null, error);
            lock (_lock)
            {
                if (!TryResolveContext(out PlayerCompanyContextResult currentContext, out error) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                    return TaskOperation(
                        AIModelTaskOperationStatus.InvalidIdentity,
                        null,
                        error ?? "Campaign/company identity changed during task lookup.");
                task = _assignments.GetActiveTask_NoLock(departmentId);
                if (task == null)
                {
                    error = "Department has no active AI task.";
                    return TaskOperation(AIModelTaskOperationStatus.NoActiveTask, null, error);
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        task.Identity.CampaignId,
                        task.Identity.OwnerCompanyId,
                        context) ||
                    !TryResolveCurrentTaskIdentity_NoLock(
                        task.Identity.TaskId,
                        out AIModelTaskIdentity currentIdentity,
                        out error) ||
                    !task.Identity.HasSameTarget(currentIdentity))
                {
                    task = null;
                    error = error ?? "Active task no longer matches its exact live target identity.";
                    return TaskOperation(AIModelTaskOperationStatus.InvalidIdentity, null, error);
                }
                error = null;
                return TaskOperation(AIModelTaskOperationStatus.Succeeded, task, null);
            }
        }

        internal AIModelDepartmentTaskRoutingResult TryResolveDepartmentTaskForRouting(
            int departmentId,
            string expectedTaskId,
            long? expectedTaskRevision)
        {
            if (!TryResolveContext(
                    out PlayerCompanyContextResult context,
                    out string contextError))
            {
                return RouteFailure(
                    AIModelDepartmentTaskRoutingStatus.CampaignUnavailable,
                    contextError);
            }

            lock (_lock)
            {
                if (!TryResolveContext(
                        out PlayerCompanyContextResult currentContext,
                        out contextError) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.CampaignUnavailable,
                        contextError ?? "Campaign/company identity changed during task routing.",
                        context);
                }

                AIModelTaskAssignment task;
                if (string.IsNullOrWhiteSpace(expectedTaskId))
                {
                    AIModelTaskAssignment[] departmentTasks = _assignments.GetActiveTasks_NoLock(
                        departmentId);
                    if (departmentTasks.Length == 0)
                    {
                        return RouteFailure(
                            AIModelDepartmentTaskRoutingStatus.MissingAssignment,
                            "The department has no active AI task.",
                            context);
                    }
                    if (departmentTasks.Length != 1)
                    {
                        return RouteFailure(
                            AIModelDepartmentTaskRoutingStatus.InvalidTaskIdentity,
                            "The department has conflicting active AI task records.",
                            context);
                    }
                    task = departmentTasks[0];
                }
                else
                {
                    AIModelTaskOperationResult lookup =
                        _assignments.GetTask_NoLock(expectedTaskId);
                    if (!lookup.Succeeded)
                    {
                        return RouteFailure(
                            AIModelDepartmentTaskRoutingStatus.InvalidTaskIdentity,
                            lookup.Error,
                            context);
                    }
                    task = lookup.Task;
                    if (!AIModelOwnershipValidator.IsOwnedBy(
                            task.Identity.CampaignId,
                            task.Identity.OwnerCompanyId,
                            context))
                    {
                        return RouteFailure(
                            AIModelDepartmentTaskRoutingStatus.OwnershipMismatch,
                            "The requested task is not owned by the active campaign and company.",
                            context);
                    }
                    if (task.State == AIModelTaskLifecycleState.Paused)
                    {
                        return RouteFailure(
                            AIModelDepartmentTaskRoutingStatus.PausedTask,
                            "Paused tasks cannot receive routed work.",
                            context,
                            task);
                    }
                    if (task.State == AIModelTaskLifecycleState.Completed)
                    {
                        return RouteFailure(
                            AIModelDepartmentTaskRoutingStatus.CompletedTask,
                            "Completed tasks cannot receive routed work.",
                            context,
                            task);
                    }
                    if (task.State == AIModelTaskLifecycleState.Invalidated)
                    {
                        return RouteFailure(
                            AIModelDepartmentTaskRoutingStatus.InvalidatedTask,
                            "Invalidated tasks cannot receive routed work.",
                            context,
                            task);
                    }
                    if (task.DepartmentId != departmentId)
                    {
                        return RouteFailure(
                            task.State == AIModelTaskLifecycleState.Active
                                ? AIModelDepartmentTaskRoutingStatus.TaskAssignedElsewhere
                                : AIModelDepartmentTaskRoutingStatus.InvalidTaskIdentity,
                            "The requested task is not active in this department.",
                            context,
                            task);
                    }
                }

                if (task.State != AIModelTaskLifecycleState.Active ||
                    task.DepartmentId != departmentId)
                {
                    return RouteFailure(
                        task.State == AIModelTaskLifecycleState.Paused
                            ? AIModelDepartmentTaskRoutingStatus.PausedTask
                            : AIModelDepartmentTaskRoutingStatus.InvalidTaskIdentity,
                        "The task is not Active in the employee's department.",
                        context,
                        task);
                }
                if (expectedTaskId != null &&
                    !string.Equals(
                        expectedTaskId,
                        task.Identity.TaskId,
                        StringComparison.Ordinal))
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.StaleRevision,
                        "The department's active task no longer matches the expected task.",
                        context,
                        task);
                }
                if (expectedTaskRevision.HasValue &&
                    task.Revision != expectedTaskRevision.Value)
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.StaleRevision,
                        "The task revision is stale.",
                        context,
                        task);
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        task.Identity.CampaignId,
                        task.Identity.OwnerCompanyId,
                        context))
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.OwnershipMismatch,
                        "The task is not owned by the active campaign and company.",
                        context,
                        task);
                }
                if (_assignments.GetActiveTasksForTask_NoLock(
                        task.Identity.TaskId).Length != 1)
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.InvalidTaskIdentity,
                        "The task has conflicting active department bindings.",
                        context,
                        task);
                }

                if (!_projects.TryGetValue(
                        task.Identity.ProjectId,
                        out AIModelTrainingProject project) ||
                    !_models.TryGetValue(
                        task.Identity.ModelId,
                        out AIModel model))
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.TargetNotFound,
                        "The exact task project or model no longer exists.",
                        context,
                        task);
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        project.CampaignId,
                        project.OwnerCompanyId,
                        context) ||
                    !AIModelOwnershipValidator.IsOwnedBy(model, context) ||
                    !string.Equals(
                        project.CampaignId,
                        task.Identity.CampaignId,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        project.OwnerCompanyId,
                        task.Identity.OwnerCompanyId,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        project.TargetModelId,
                        task.Identity.ModelId,
                        StringComparison.Ordinal))
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.OwnershipMismatch,
                        "The live project/model ownership or target does not match the task.",
                        context,
                        task,
                        project,
                        model);
                }
                if (!string.Equals(
                        model.TypeId,
                        task.Identity.SpecializationId,
                        StringComparison.Ordinal) ||
                !_catalog.TryGetDefinition(
                        task.Identity.SpecializationId,
                        out AIModelDefinition specialization))
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.SpecializationMismatch,
                        "The live model specialization is unknown or differs from the task.",
                        context,
                        task,
                        project,
                        model);
                }
                if (project.SourceVersionNumber != task.Identity.SourceVersionNumber ||
                    !string.Equals(
                        project.SourceVersionNumber.HasValue
                            ? AIModelVersion.CreateVersionId(
                                model.ModelId,
                                project.SourceVersionNumber.Value)
                            : null,
                        task.Identity.SourceVersionId,
                        StringComparison.Ordinal) ||
                    (project.SourceVersionNumber.HasValue &&
                     (model.CurrentVersionNumber != project.SourceVersionNumber.Value ||
                      !model.Versions.Any(version =>
                          version.VersionNumber == project.SourceVersionNumber.Value))))
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.SourceVersionStale,
                        "The task's exact source-version lineage is stale.",
                        context,
                        task,
                        project,
                        model);
                }

                if (task.Identity.Type == AIModelTaskType.ModelTraining)
                {
                    if (project.State == AIModelTrainingProjectState.TrainingCompleted ||
                        project.State == AIModelTrainingProjectState.EvaluatedPassed ||
                        project.State == AIModelTrainingProjectState.Released)
                    {
                        return RouteFailure(
                            AIModelDepartmentTaskRoutingStatus.CompletedTask,
                            "The model-training target is complete.",
                            context,
                            task,
                            project,
                            model);
                    }
                    if (project.State == AIModelTrainingProjectState.Cancelled ||
                        project.State == AIModelTrainingProjectState.EvaluationFailed)
                    {
                        return RouteFailure(
                            AIModelDepartmentTaskRoutingStatus.InvalidatedTask,
                            "The model-training target is closed.",
                            context,
                            task,
                            project,
                            model);
                    }
                    if (project.State != AIModelTrainingProjectState.Training)
                    {
                        return RouteFailure(
                            AIModelDepartmentTaskRoutingStatus.TargetNotActive,
                            "The model-training project is not accepting employee work.",
                            context,
                            task,
                            project,
                            model);
                    }
                    return new AIModelDepartmentTaskRoutingResult(
                        AIModelDepartmentTaskRoutingStatus.Ready,
                        null,
                        context,
                        task,
                        project,
                        model,
                        specialization);
                }

                if (task.Identity.Type != AIModelTaskType.TechnologyDevelopment ||
                    !_technologyProjects.TryGetValue(
                        task.Identity.ProjectId,
                        out AIModelProjectTechnologyState technologyState) ||
                    !technologyState.Objectives.TryGetValue(
                        task.Identity.ObjectiveId,
                        out AIModelTechnologyDevelopmentObjective objective))
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.TargetNotFound,
                        "The exact technology objective is not registered.",
                        context,
                        task,
                        project,
                        model);
                }
                if (objective.Status == AIModelTechnologyObjectiveStatus.Completed)
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.CompletedTask,
                        "The technology objective is complete.",
                        context,
                        task,
                        project,
                        model,
                        technologyState,
                        objective);
                }
                if (objective.Status == AIModelTechnologyObjectiveStatus.Cancelled ||
                    objective.Status == AIModelTechnologyObjectiveStatus.Invalidated)
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.InvalidatedTask,
                        "The technology objective is cancelled or invalidated.",
                        context,
                        task,
                        project,
                        model,
                        technologyState,
                        objective);
                }
                if (objective.Status != AIModelTechnologyObjectiveStatus.Active)
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.TargetNotActive,
                        "The technology objective is not eligible for routing.",
                        context,
                        task,
                        project,
                        model,
                        technologyState,
                        objective);
                }
                if (project.State == AIModelTrainingProjectState.TrainingCompleted ||
                    project.State == AIModelTrainingProjectState.EvaluatedPassed ||
                    project.State == AIModelTrainingProjectState.Released)
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.CompletedTask,
                        "The technology objective's model project is complete.",
                        context,
                        task,
                        project,
                        model,
                        technologyState,
                        objective);
                }
                if (project.State == AIModelTrainingProjectState.Cancelled ||
                    project.State == AIModelTrainingProjectState.EvaluationFailed)
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.InvalidatedTask,
                        "The technology objective's model project is closed.",
                        context,
                        task,
                        project,
                        model,
                        technologyState,
                        objective);
                }
                if (technologyState.SourceVersionNumber != task.Identity.SourceVersionNumber ||
                    !string.Equals(
                        technologyState.SourceVersionId,
                        task.Identity.SourceVersionId,
                        StringComparison.Ordinal) ||
                    objective.SourceVersionNumber != task.Identity.SourceVersionNumber ||
                    !string.Equals(
                        objective.SourceVersionId,
                        task.Identity.SourceVersionId,
                        StringComparison.Ordinal))
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.SourceVersionStale,
                        "The technology objective's captured source-version lineage differs from its task.",
                        context,
                        task,
                        project,
                        model,
                        technologyState,
                        objective);
                }
                if (!string.Equals(
                        technologyState.ProjectId,
                        task.Identity.ProjectId,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        technologyState.ModelId,
                        task.Identity.ModelId,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        technologyState.CampaignId,
                        task.Identity.CampaignId,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        technologyState.OwnerCompanyId,
                        task.Identity.OwnerCompanyId,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        technologyState.SpecializationId,
                        task.Identity.SpecializationId,
                        StringComparison.Ordinal) ||
                    technologyState.SourceVersionNumber != task.Identity.SourceVersionNumber ||
                    !string.Equals(
                        technologyState.SourceVersionId,
                        task.Identity.SourceVersionId,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        objective.ProjectId,
                        task.Identity.ProjectId,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        objective.ModelId,
                        task.Identity.ModelId,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        objective.CampaignId,
                        task.Identity.CampaignId,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        objective.OwnerCompanyId,
                        task.Identity.OwnerCompanyId,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        objective.SpecializationId,
                        task.Identity.SpecializationId,
                        StringComparison.Ordinal) ||
                    objective.SourceVersionNumber != task.Identity.SourceVersionNumber ||
                    !string.Equals(
                        objective.SourceVersionId,
                        task.Identity.SourceVersionId,
                        StringComparison.Ordinal))
                {
                    return RouteFailure(
                        AIModelDepartmentTaskRoutingStatus.InvalidTaskIdentity,
                        "The live technology objective identity differs from the assigned task.",
                        context,
                        task,
                        project,
                        model,
                        technologyState,
                        objective);
                }

                return new AIModelDepartmentTaskRoutingResult(
                    AIModelDepartmentTaskRoutingStatus.Ready,
                    null,
                    context,
                    task,
                    project,
                    model,
                    specialization,
                    technologyState,
                    objective);
            }
        }

        private AIModelDepartmentTaskRoutingResult RouteFailure(
            AIModelDepartmentTaskRoutingStatus status,
            string message,
            PlayerCompanyContextResult context = null,
            AIModelTaskAssignment task = null,
            AIModelTrainingProject project = null,
            AIModel model = null,
            AIModelProjectTechnologyState technologyState = null,
            AIModelTechnologyDevelopmentObjective objective = null)
        {
            return new AIModelDepartmentTaskRoutingResult(
                status,
                message,
                context,
                task,
                project,
                model,
                model != null && _catalog.TryGetDefinition(
                    model.TypeId,
                    out AIModelDefinition specialization)
                    ? specialization
                    : null,
                technologyState,
                objective);
        }

        internal AIModelTaskOperationResult TryCompleteTask(
            string taskId,
            long expectedRevision)
        {
            if (!TryResolveContext(out PlayerCompanyContextResult context, out string error))
                return TaskOperation(AIModelTaskOperationStatus.InvalidIdentity, null, error);
            lock (_lock)
            {
                AIModelTaskOperationResult registered = _assignments.GetTask_NoLock(taskId);
                if (!registered.Succeeded)
                    return registered;
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        registered.Task.Identity.CampaignId,
                        registered.Task.Identity.OwnerCompanyId,
                        context))
                    return TaskOperation(
                        AIModelTaskOperationStatus.InvalidIdentity,
                        null,
                        "Task is not owned by the current campaign and company.");
                if (!TryResolveContext(out PlayerCompanyContextResult currentContext, out error) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                    return TaskOperation(
                        AIModelTaskOperationStatus.InvalidIdentity,
                        null,
                        error ?? "Campaign/company identity changed during task completion.");
                if (registered.Task.Revision != expectedRevision)
                    return TaskOperation(
                        AIModelTaskOperationStatus.StaleRevision,
                        registered.Task,
                        "Task revision is stale.");
                if (!IsTaskComplete_NoLock(registered.Task.Identity))
                    return TaskOperation(
                        AIModelTaskOperationStatus.InvalidTransition,
                        registered.Task,
                        "The exact model project or technology objective is not complete.");
                return _assignments.TransitionTask_NoLock(
                    registered.Task.Identity,
                    AIModelTaskLifecycleState.Completed,
                    AIModelTaskLifecycleReason.TargetCompleted);
            }
        }

        internal AIModelTaskOperationResult TryInvalidateTask(
            string taskId,
            long expectedRevision)
        {
            if (!TryResolveContext(out PlayerCompanyContextResult context, out string error))
                return TaskOperation(AIModelTaskOperationStatus.InvalidIdentity, null, error);
            lock (_lock)
            {
                AIModelTaskOperationResult registered = _assignments.GetTask_NoLock(taskId);
                if (!registered.Succeeded)
                    return registered;
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        registered.Task.Identity.CampaignId,
                        registered.Task.Identity.OwnerCompanyId,
                        context))
                    return TaskOperation(
                        AIModelTaskOperationStatus.InvalidIdentity,
                        null,
                        "Task is not owned by the current campaign and company.");
                if (!TryResolveContext(out PlayerCompanyContextResult currentContext, out error) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                    return TaskOperation(
                        AIModelTaskOperationStatus.InvalidIdentity,
                        null,
                        error ?? "Campaign/company identity changed during task invalidation.");
                if (registered.Task.Revision != expectedRevision)
                    return TaskOperation(
                        AIModelTaskOperationStatus.StaleRevision,
                        registered.Task,
                        "Task revision is stale.");
                if (IsTaskComplete_NoLock(registered.Task.Identity))
                    return TaskOperation(
                        AIModelTaskOperationStatus.InvalidTransition,
                        registered.Task,
                        "A completed target cannot be invalidated.");
                if (TryResolveCurrentTaskIdentity_NoLock(
                        taskId,
                        out AIModelTaskIdentity currentIdentity,
                        out _) &&
                    registered.Task.Identity.HasSameTarget(currentIdentity))
                {
                    return TaskOperation(
                        AIModelTaskOperationStatus.InvalidTransition,
                        registered.Task,
                        "The exact target remains valid and cannot be invalidated.");
                }
                AIModelTaskLifecycleReason reason =
                    registered.Task.Identity.Type == AIModelTaskType.ModelTraining &&
                    _projects.TryGetValue(
                        registered.Task.Identity.ProjectId,
                        out AIModelTrainingProject project) &&
                    project.State == AIModelTrainingProjectState.Cancelled
                        ? AIModelTaskLifecycleReason.ProjectCancelled
                        : IsTaskSourceVersionStale_NoLock(registered.Task.Identity)
                            ? AIModelTaskLifecycleReason.SourceVersionStale
                            : AIModelTaskLifecycleReason.TargetInvalidated;
                return _assignments.TransitionTask_NoLock(
                    registered.Task.Identity,
                    AIModelTaskLifecycleState.Invalidated,
                    reason);
            }
        }

        private bool IsTaskComplete_NoLock(AIModelTaskIdentity identity)
        {
            if (identity.Type == AIModelTaskType.ModelTraining)
            {
                return _projects.TryGetValue(
                        identity.ProjectId,
                        out AIModelTrainingProject project) &&
                    _models.TryGetValue(identity.ModelId, out AIModel model) &&
                    string.Equals(project.CampaignId, identity.CampaignId, StringComparison.Ordinal) &&
                    string.Equals(project.OwnerCompanyId, identity.OwnerCompanyId, StringComparison.Ordinal) &&
                    string.Equals(project.TargetModelId, identity.ModelId, StringComparison.Ordinal) &&
                    string.Equals(model.CampaignId, identity.CampaignId, StringComparison.Ordinal) &&
                    string.Equals(model.OwnerCompanyId, identity.OwnerCompanyId, StringComparison.Ordinal) &&
                    string.Equals(model.TypeId, identity.SpecializationId, StringComparison.Ordinal) &&
                    project.SourceVersionNumber == identity.SourceVersionNumber &&
                    (!identity.SourceVersionNumber.HasValue ||
                     (model.CurrentVersionNumber == identity.SourceVersionNumber.Value &&
                      model.Versions.Any(version =>
                          version.VersionNumber == identity.SourceVersionNumber.Value))) &&
                    string.Equals(
                        project.SourceVersionNumber.HasValue
                            ? AIModelVersion.CreateVersionId(model.ModelId, project.SourceVersionNumber.Value)
                            : null,
                        identity.SourceVersionId,
                        StringComparison.Ordinal) &&
                    (project.State == AIModelTrainingProjectState.TrainingCompleted ||
                     project.State == AIModelTrainingProjectState.EvaluatedPassed ||
                     project.State == AIModelTrainingProjectState.Released);
            }
            return TryFindTechnologyObjective_NoLock(
                    identity.ObjectiveId,
                    out AIModelProjectTechnologyState state,
                    out AIModelTechnologyDevelopmentObjective objective) &&
                _projects.TryGetValue(identity.ProjectId, out AIModelTrainingProject technologyProject) &&
                _models.TryGetValue(identity.ModelId, out AIModel technologyModel) &&
                string.Equals(state.ProjectId, identity.ProjectId, StringComparison.Ordinal) &&
                string.Equals(state.ModelId, identity.ModelId, StringComparison.Ordinal) &&
                string.Equals(state.CampaignId, identity.CampaignId, StringComparison.Ordinal) &&
                string.Equals(state.OwnerCompanyId, identity.OwnerCompanyId, StringComparison.Ordinal) &&
                string.Equals(state.SpecializationId, identity.SpecializationId, StringComparison.Ordinal) &&
                state.SourceVersionNumber == identity.SourceVersionNumber &&
                string.Equals(state.SourceVersionId, identity.SourceVersionId, StringComparison.Ordinal) &&
                objective.Status == AIModelTechnologyObjectiveStatus.Completed &&
                string.Equals(objective.ProjectId, identity.ProjectId, StringComparison.Ordinal) &&
                string.Equals(objective.ModelId, identity.ModelId, StringComparison.Ordinal) &&
                string.Equals(technologyProject.CampaignId, identity.CampaignId, StringComparison.Ordinal) &&
                string.Equals(technologyProject.OwnerCompanyId, identity.OwnerCompanyId, StringComparison.Ordinal) &&
                string.Equals(technologyProject.TargetModelId, identity.ModelId, StringComparison.Ordinal) &&
                technologyProject.SourceVersionNumber == identity.SourceVersionNumber &&
                (!identity.SourceVersionNumber.HasValue ||
                 (technologyModel.CurrentVersionNumber == identity.SourceVersionNumber.Value &&
                  technologyModel.Versions.Any(version =>
                      version.VersionNumber == identity.SourceVersionNumber.Value))) &&
                string.Equals(technologyModel.CampaignId, identity.CampaignId, StringComparison.Ordinal) &&
                string.Equals(technologyModel.OwnerCompanyId, identity.OwnerCompanyId, StringComparison.Ordinal) &&
                string.Equals(technologyModel.TypeId, identity.SpecializationId, StringComparison.Ordinal);
        }

        private bool IsTaskSourceVersionStale_NoLock(AIModelTaskIdentity identity)
        {
            if (!_projects.TryGetValue(identity.ProjectId, out AIModelTrainingProject project) ||
                !_models.TryGetValue(identity.ModelId, out AIModel model))
                return false;
            if (project.SourceVersionNumber != identity.SourceVersionNumber ||
                !string.Equals(
                    project.SourceVersionNumber.HasValue
                        ? AIModelVersion.CreateVersionId(model.ModelId, project.SourceVersionNumber.Value)
                        : null,
                    identity.SourceVersionId,
                    StringComparison.Ordinal) ||
                !string.Equals(model.TypeId, identity.SpecializationId, StringComparison.Ordinal))
                return true;
            if (identity.SourceVersionNumber.HasValue &&
                (identity.SourceVersionNumber.Value != model.CurrentVersionNumber ||
                 !model.Versions.Any(version =>
                     version.VersionNumber == identity.SourceVersionNumber.Value)))
                return true;
            if (identity.Type == AIModelTaskType.TechnologyDevelopment &&
                TryFindTechnologyObjective_NoLock(
                    identity.ObjectiveId,
                    out AIModelProjectTechnologyState state,
                    out AIModelTechnologyDevelopmentObjective objective))
            {
                return state.SourceVersionNumber != identity.SourceVersionNumber ||
                    !string.Equals(state.SourceVersionId, identity.SourceVersionId, StringComparison.Ordinal) ||
                    objective.SourceVersionNumber != identity.SourceVersionNumber ||
                    !string.Equals(objective.SourceVersionId, identity.SourceVersionId, StringComparison.Ordinal);
            }
            return false;
        }

        private static AIModelTaskOperationResult TaskOperation(
            AIModelTaskOperationStatus status,
            AIModelTaskAssignment task,
            string error)
        {
            return new AIModelTaskOperationResult(status, task, error);
        }

        private static AIModelProjectTechnologyResult TechnologyFailure(
            AIModelProjectTechnologyStatus status,
            string error)
        {
            return new AIModelProjectTechnologyResult(
                status,
                null,
                null,
                null,
                null,
                error);
        }

        internal bool TryAppendTrainingContribution(
            AIModelTrainingContribution contribution,
            PlayerCompanyContextResult context,
            string expectedTaskId,
            long expectedTaskRevision,
            out AIModelTrainingRoutingStatus status,
            out string error)
        {
            status = AIModelTrainingRoutingStatus.InternalFailure;
            error = null;
            lock (_lock)
            {
                if (!ValidateTrainingContribution_NoLock(
                        contribution,
                        context,
                        expectedTaskId,
                        expectedTaskRevision,
                        out status,
                        out error))
                    return false;

                _trainingContributions.Add(contribution);
                _trainingContributionSources.Add(contribution.SourceEventId);
                _trainingContributionIds.Add(contribution.ContributionId);
                AdvanceConsumptionLedgerRevision_NoLock();
                status = AIModelTrainingRoutingStatus.Ready;
                return true;
            }
        }

        public bool TryAcceptTaskContribution(
            AIModelTrainingTaskContribution taskContribution,
            AIModelTrainingContribution legacyContribution,
            int assignedRoomId,
            out AIModelTaskContributionValidationResult result,
            out AIModelTrainingRoutingStatus legacyStatus,
            out string error,
            int livePhysicalRoomType = AIResearchDepartmentManager.ResearchRoomPhysicalType)
        {
            legacyStatus = AIModelTrainingRoutingStatus.InternalFailure;
            error = null;
            if (!TryResolveContext(out PlayerCompanyContextResult context, out string contextError))
            {
                result = AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.CampaignUnavailable,
                    contextError ?? "Campaign/company identity unavailable.",
                    taskContribution);
                return false;
            }

            if (!AreTrainingBridgeRecordsConsistent(taskContribution, legacyContribution, out error))
            {
                result = AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.InternalFailure,
                    error,
                    taskContribution);
                return false;
            }

            lock (_lock)
            {
                if (!TryResolveContext(out PlayerCompanyContextResult currentContext, out contextError) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                {
                    result = AIModelTaskContributionValidationResult.Reject(
                        AIModelTaskContributionValidationStatus.CampaignUnavailable,
                        contextError ?? "Campaign/company identity changed.",
                        taskContribution);
                    return false;
                }

                result = ValidateTaskContribution_NoLock(
                    taskContribution,
                    assignedRoomId,
                    livePhysicalRoomType,
                    currentContext);
                if (!result.IsAccepted)
                    return false;

                if (!ValidateTrainingContribution_NoLock(
                        legacyContribution,
                        currentContext,
                        taskContribution.TaskId,
                        taskContribution.TaskRevisionAtAcceptance.Value,
                        out legacyStatus,
                        out error))
                {
                    result = AIModelTaskContributionValidationResult.Reject(
                        AIModelTaskContributionValidationStatus.InternalFailure,
                        error ?? "The Phase 6 compatibility record could not be accepted.",
                        taskContribution);
                    return false;
                }

                bool legacyAdded = false;
                bool legacySourceAdded = false;
                bool legacyIdAdded = false;
                bool taskAdded = false;
                bool taskSourceAdded = false;
                bool taskIdAdded = false;
                bool settlementAdded = false;
                try
                {
                    _trainingContributions.Add(legacyContribution);
                    legacyAdded = true;
                    legacySourceAdded = _trainingContributionSources.Add(legacyContribution.SourceEventId);
                    legacyIdAdded = _trainingContributionIds.Add(legacyContribution.ContributionId);
                    _taskContributions.Add(taskContribution);
                    taskAdded = true;
                    taskSourceAdded = _taskContributionSources.Add(taskContribution.SourceEventId);
                    taskIdAdded = _taskContributionIds.Add(taskContribution.ContributionId);
                    if (!_taskContributionSettlements.ContainsKey(taskContribution.ContributionId))
                    {
                        _taskContributionSettlements.Add(
                            taskContribution.ContributionId,
                            result.Settlement);
                        settlementAdded = true;
                    }
                    if (!legacySourceAdded ||
                        !legacyIdAdded ||
                        !taskSourceAdded ||
                        !taskIdAdded ||
                        !settlementAdded)
                    {
                        throw new InvalidOperationException(
                            "A contribution identity became unavailable during atomic acceptance.");
                    }

                    AdvanceConsumptionLedgerRevision_NoLock();
                    return true;
                }
                catch (Exception ex)
                {
                    if (settlementAdded)
                        _taskContributionSettlements.Remove(taskContribution.ContributionId);
                    if (taskIdAdded)
                        _taskContributionIds.Remove(taskContribution.ContributionId);
                    if (taskSourceAdded)
                        _taskContributionSources.Remove(taskContribution.SourceEventId);
                    if (taskAdded)
                        _taskContributions.Remove(taskContribution);
                    if (legacyIdAdded)
                        _trainingContributionIds.Remove(legacyContribution.ContributionId);
                    if (legacySourceAdded)
                        _trainingContributionSources.Remove(legacyContribution.SourceEventId);
                    if (legacyAdded)
                        _trainingContributions.Remove(legacyContribution);

                    error = $"Atomic training contribution acceptance failed: {ex.GetType().Name}.";
                    result = AIModelTaskContributionValidationResult.Reject(
                        AIModelTaskContributionValidationStatus.InternalFailure,
                        error,
                        taskContribution);
                    Plugin.Log?.LogError($"[AIModelContributionBridge] {error} {ex}");
                    return false;
                }
            }
        }

        private bool ValidateTrainingContribution_NoLock(
            AIModelTrainingContribution contribution,
            PlayerCompanyContextResult context,
            string expectedTaskId,
            long expectedTaskRevision,
            out AIModelTrainingRoutingStatus status,
            out string error)
        {
            status = AIModelTrainingRoutingStatus.InternalFailure;
            error = null;
            if (contribution == null ||
                !AIModelOwnershipValidator.IsOwnedBy(
                    contribution.CampaignId,
                    contribution.OwnerCompanyId,
                    context))
            {
                error = "Contribution ownership does not match the current player company.";
                status = AIModelTrainingRoutingStatus.OwnershipMismatch;
                return false;
            }

            if (_trainingContributionSources.Contains(contribution.SourceEventId) ||
                _trainingContributionIds.Contains(contribution.ContributionId) ||
                _taskContributionSources.Contains(contribution.SourceEventId) ||
                _taskContributionIds.Contains(contribution.ContributionId))
            {
                status = AIModelTrainingRoutingStatus.DuplicateContribution;
                return false;
            }

            if (!_projects.TryGetValue(
                    contribution.TrainingProjectId,
                    out AIModelTrainingProject project))
            {
                error = "Training project no longer exists.";
                status = AIModelTrainingRoutingStatus.ProjectNotFound;
                return false;
            }
            if (!_models.TryGetValue(contribution.ModelId, out AIModel model))
            {
                error = "Training model no longer exists.";
                status = AIModelTrainingRoutingStatus.ModelNotFound;
                return false;
            }
            if (project.State != AIModelTrainingProjectState.Training)
            {
                error = "Project is no longer accepting work contributions.";
                status = AIModelTrainingRoutingStatus.ProjectNotActive;
                return false;
            }
            if (!string.Equals(model.TypeId, contribution.SpecializationId, StringComparison.Ordinal))
            {
                error = "Contribution specialization does not match the model.";
                status = AIModelTrainingRoutingStatus.SpecializationMismatch;
                return false;
            }
            if (!string.Equals(project.TargetModelId, model.ModelId, StringComparison.Ordinal) ||
                !string.Equals(project.CampaignId, contribution.CampaignId, StringComparison.Ordinal) ||
                !string.Equals(project.OwnerCompanyId, contribution.OwnerCompanyId, StringComparison.Ordinal) ||
                !AIModelOwnershipValidator.IsOwnedBy(model, context))
            {
                error = "Project or model state changed before the contribution could be recorded.";
                status = AIModelTrainingRoutingStatus.OwnershipMismatch;
                return false;
            }

            if (_departments.ResolveIdentity(
                    contribution.DepartmentId,
                    AIResearchDepartmentManager.ResearchRoomPhysicalType,
                    out _,
                    out error) != DepartmentIdentityResolution.Valid)
            {
                error = error ?? "Department identity changed before the contribution could be recorded.";
                status = AIModelTrainingRoutingStatus.DepartmentNotFound;
                return false;
            }
            if (!_assignments.IsCurrentModelTrainingTask_NoLock(
                    contribution.DepartmentId,
                    expectedTaskId,
                    expectedTaskRevision,
                    contribution.TrainingProjectId))
            {
                error = "The exact active training task or revision changed before the contribution could be recorded.";
                status = AIModelTrainingRoutingStatus.NoAssignedProject;
                return false;
            }

            status = AIModelTrainingRoutingStatus.Ready;
            return true;
        }

        private static bool AreTrainingBridgeRecordsConsistent(
            AIModelTrainingTaskContribution taskContribution,
            AIModelTrainingContribution legacyContribution,
            out string error)
        {
            error = null;
            AIModelTrainingTaskDestination destination =
                taskContribution?.TrainingDestination;
            if (taskContribution == null ||
                legacyContribution == null ||
                taskContribution.IsLegacyUnbound ||
                !taskContribution.TaskRevisionAtAcceptance.HasValue ||
                destination == null ||
                taskContribution.ContributionId != legacyContribution.ContributionId ||
                !string.Equals(taskContribution.SourceEventId, legacyContribution.SourceEventId, StringComparison.Ordinal) ||
                !string.Equals(taskContribution.CampaignId, legacyContribution.CampaignId, StringComparison.Ordinal) ||
                !string.Equals(taskContribution.OwnerCompanyId, legacyContribution.OwnerCompanyId, StringComparison.Ordinal) ||
                taskContribution.DepartmentId != legacyContribution.DepartmentId ||
                taskContribution.EmployeeId != legacyContribution.EmployeeId ||
                taskContribution.ContributionDate != legacyContribution.ContributionDate ||
                taskContribution.ContributionValue != legacyContribution.ContributionValue ||
                !string.Equals(taskContribution.ProcessorVersion, legacyContribution.ProcessorVersion, StringComparison.Ordinal) ||
                !string.Equals(destination.TrainingProjectId, legacyContribution.TrainingProjectId, StringComparison.Ordinal) ||
                destination.SourceVersionNumber != legacyContribution.SourceVersionNumber ||
                !string.Equals(destination.ModelId, legacyContribution.ModelId, StringComparison.Ordinal) ||
                !string.Equals(destination.SpecializationId, legacyContribution.SpecializationId, StringComparison.Ordinal) ||
                !AreSkillSnapshotsEqual(taskContribution.SkillSnapshot, legacyContribution.SkillSnapshot))
            {
                error = "The task-bound and Phase 6 records do not describe the same employee work event.";
                return false;
            }

            return true;
        }

        private static bool AreSkillSnapshotsEqual(
            IReadOnlyDictionary<string, decimal> taskSkills,
            IReadOnlyDictionary<string, decimal> legacySkills)
        {
            if (taskSkills == null || legacySkills == null || taskSkills.Count != legacySkills.Count)
                return false;

            foreach (KeyValuePair<string, decimal> skill in taskSkills)
            {
                if (!legacySkills.TryGetValue(skill.Key, out decimal legacyValue) ||
                    legacyValue != skill.Value)
                {
                    return false;
                }
            }

            return true;
        }

        public IReadOnlyList<AIModelTrainingContribution> GetTrainingContributions()
        {
            lock (_lock)
                return Array.AsReadOnly(_trainingContributions.ToArray());
        }

        public IReadOnlyList<AIModelTaskContribution> GetTaskContributions()
        {
            lock (_lock)
                return Array.AsReadOnly(_taskContributions.ToArray());
        }

        public bool TryGetTaskContributionSettlement(Guid contributionId, out AIModelContributionSettlement settlement)
        {
            lock (_lock)
                return _taskContributionSettlements.TryGetValue(contributionId, out settlement);
        }

        public AIModelTaskContributionValidationResult ValidateTaskContributionIntake(
            AIModelTaskContribution contribution,
            int assignedRoomId,
            int livePhysicalRoomType = AIResearchDepartmentManager.ResearchRoomPhysicalType)
        {
            if (!TryResolveContext(out PlayerCompanyContextResult context, out string contextError))
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.CampaignUnavailable,
                    contextError ?? "Campaign/company identity unavailable.",
                    contribution);
            }

            lock (_lock)
            {
                if (!TryResolveContext(out PlayerCompanyContextResult currentContext, out contextError) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                {
                    return AIModelTaskContributionValidationResult.Reject(
                        AIModelTaskContributionValidationStatus.CampaignUnavailable,
                        contextError ?? "Campaign/company identity changed.",
                        contribution);
                }

                return ValidateTaskContribution_NoLock(contribution, assignedRoomId, livePhysicalRoomType, currentContext);
            }
        }

        public AIModelTaskContributionValidationResult ValidateIntakeParameters(
            int departmentId,
            int assignedRoomId,
            string taskId,
            long taskRevision,
            AIModelTaskDestination destination,
            string campaignId,
            string ownerCompanyId,
            decimal contributionValue,
            string sourceEventId,
            Guid contributionId,
            int livePhysicalRoomType = AIResearchDepartmentManager.ResearchRoomPhysicalType)
        {
            if (contributionValue <= 0m)
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.InvalidContributionValue,
                    "Contribution value must be positive.");
            }

            if (!TryResolveContext(out PlayerCompanyContextResult context, out string contextError))
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.CampaignUnavailable,
                    contextError ?? "Campaign/company identity unavailable.");
            }

            lock (_lock)
            {
                if (!TryResolveContext(out PlayerCompanyContextResult currentContext, out contextError) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                {
                    return AIModelTaskContributionValidationResult.Reject(
                        AIModelTaskContributionValidationStatus.CampaignUnavailable,
                        contextError ?? "Campaign/company identity changed.");
                }

                return ValidateIntakeParameters_NoLock(
                    departmentId,
                    assignedRoomId,
                    taskId,
                    taskRevision,
                    destination,
                    campaignId,
                    ownerCompanyId,
                    contributionValue,
                    sourceEventId,
                    contributionId,
                    livePhysicalRoomType,
                    currentContext);
            }
        }

        public bool TryAcceptTaskContribution(
            AIModelTaskContribution contribution,
            int assignedRoomId,
            out AIModelTaskContributionValidationResult result,
            int livePhysicalRoomType = AIResearchDepartmentManager.ResearchRoomPhysicalType)
        {
            if (!TryResolveContext(out PlayerCompanyContextResult context, out string contextError))
            {
                result = AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.CampaignUnavailable,
                    contextError ?? "Campaign/company identity unavailable.",
                    contribution);
                return false;
            }

            lock (_lock)
            {
                if (!TryResolveContext(out PlayerCompanyContextResult currentContext, out contextError) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                {
                    result = AIModelTaskContributionValidationResult.Reject(
                        AIModelTaskContributionValidationStatus.CampaignUnavailable,
                        contextError ?? "Campaign/company identity changed.",
                        contribution);
                    return false;
                }

                result = ValidateTaskContribution_NoLock(contribution, assignedRoomId, livePhysicalRoomType, currentContext);
                if (!result.IsAccepted)
                    return false;

                _taskContributions.Add(contribution);
                _taskContributionSources.Add(contribution.SourceEventId);
                _taskContributionIds.Add(contribution.ContributionId);
                _taskContributionSettlements.Add(contribution.ContributionId, result.Settlement);
                return true;
            }
        }

        public bool TryRecordTrainingSettlement(
            Guid contributionId,
            decimal amount,
            out AIModelContributionSettlement updatedSettlement,
            out string error)
        {
            updatedSettlement = null;
            error = null;
            lock (_lock)
            {
                if (!_taskContributionSettlements.TryGetValue(contributionId, out AIModelContributionSettlement current))
                {
                    error = $"No settlement found for contribution '{contributionId}'.";
                    return false;
                }
                try
                {
                    updatedSettlement = current.WithTrainingConsumed(amount);
                    _taskContributionSettlements[contributionId] = updatedSettlement;
                    return true;
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    return false;
                }
            }
        }

        public bool TryRecordTechnologySettlement(
            Guid contributionId,
            decimal amount,
            out AIModelContributionSettlement updatedSettlement,
            out string error)
        {
            updatedSettlement = null;
            error = null;
            lock (_lock)
            {
                if (!_taskContributionSettlements.TryGetValue(contributionId, out AIModelContributionSettlement current))
                {
                    error = $"No settlement found for contribution '{contributionId}'.";
                    return false;
                }
                try
                {
                    updatedSettlement = current.WithTechnologyCommitted(amount);
                    _taskContributionSettlements[contributionId] = updatedSettlement;
                    return true;
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    return false;
                }
            }
        }

        public bool TryRecordTerminalUnappliedSettlement(
            Guid contributionId,
            decimal amount,
            string reason,
            out AIModelContributionSettlement updatedSettlement,
            out string error)
        {
            updatedSettlement = null;
            error = null;
            lock (_lock)
            {
                if (!_taskContributionSettlements.TryGetValue(contributionId, out AIModelContributionSettlement current))
                {
                    error = $"No settlement found for contribution '{contributionId}'.";
                    return false;
                }
                try
                {
                    updatedSettlement = current.WithTerminalUnapplied(amount, reason);
                    _taskContributionSettlements[contributionId] = updatedSettlement;
                    return true;
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    return false;
                }
            }
        }

        private AIModelTaskContributionValidationResult ValidateTaskContribution_NoLock(
            AIModelTaskContribution contribution,
            int assignedRoomId,
            int livePhysicalRoomType,
            PlayerCompanyContextResult context)
        {
            if (contribution == null)
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.InternalFailure,
                    "Contribution cannot be null.");
            }

            if (contribution.IsLegacyUnbound)
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.LegacyUnboundRejected,
                    "Legacy unbound contributions cannot be accepted into the active task intake.",
                    contribution);
            }

            if (contribution.ContributionValue <= 0m)
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.InvalidContributionValue,
                    "Contribution value must be positive.",
                    contribution);
            }

            if (contribution.SkillSnapshot == null || contribution.SkillSnapshot.Count == 0)
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.InvalidSkills,
                    "Skill snapshot cannot be empty.",
                    contribution);
            }

            var paramResult = ValidateIntakeParameters_NoLock(
                contribution.DepartmentId,
                assignedRoomId,
                contribution.TaskId,
                contribution.TaskRevisionAtAcceptance ?? 0L,
                contribution.Destination,
                contribution.CampaignId,
                contribution.OwnerCompanyId,
                contribution.ContributionValue,
                contribution.SourceEventId,
                contribution.ContributionId,
                livePhysicalRoomType,
                context);

            if (!paramResult.IsAccepted)
            {
                return AIModelTaskContributionValidationResult.Reject(
                    paramResult.Status,
                    paramResult.Message,
                    contribution);
            }

            var initialSettlement = AIModelContributionSettlement.CreateInitial(contribution);
            return AIModelTaskContributionValidationResult.Accepted(contribution, initialSettlement);
        }

        private AIModelTaskContributionValidationResult ValidateIntakeParameters_NoLock(
            int departmentId,
            int assignedRoomId,
            string taskId,
            long taskRevision,
            AIModelTaskDestination destination,
            string campaignId,
            string ownerCompanyId,
            decimal contributionValue,
            string sourceEventId,
            Guid contributionId,
            int livePhysicalRoomType,
            PlayerCompanyContextResult context)
        {
            if (contributionValue <= 0m)
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.InvalidContributionValue,
                    "Contribution value must be positive.");
            }

            if (!AIModelOwnershipValidator.IsOwnedBy(
                    campaignId,
                    ownerCompanyId,
                    context))
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.OwnershipMismatch,
                    "Contribution ownership does not match the active campaign and company.");
            }

            if (_taskContributionSources.Contains(sourceEventId) ||
                _trainingContributionSources.Contains(sourceEventId))
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.DuplicateSourceEvent,
                    "Source event has already been accepted.");
            }
            if (_taskContributionIds.Contains(contributionId) ||
                _trainingContributionIds.Contains(contributionId))
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.DuplicateContributionId,
                    "Contribution ID has already been accepted.");
            }

            DepartmentIdentityResolution resolution = _departments.ResolveIdentity(
                departmentId,
                livePhysicalRoomType,
                out _,
                out string deptError);
            if (resolution == DepartmentIdentityResolution.None)
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.UnknownRoom,
                    deptError ?? "The specified room is not a registered AI Research Department.");
            }
            if (resolution != DepartmentIdentityResolution.Valid)
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.NonAiRoom,
                    deptError ?? "The room is not a verified AI Research Department.");
            }

            if (assignedRoomId != departmentId)
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.EmployeeRoomMismatch,
                    "The employee's assigned room does not match the contribution room.");
            }

            AIModelTaskAssignment[] activeTasks = _assignments.GetActiveTasks_NoLock(departmentId);
            if (activeTasks.Length == 0)
            {
                if (!string.IsNullOrEmpty(taskId))
                {
                    AIModelTaskOperationResult lookup = _assignments.GetTask_NoLock(taskId);
                    if (lookup.Succeeded && lookup.Task != null)
                    {
                        if (lookup.Task.State == AIModelTaskLifecycleState.Paused)
                        {
                            return AIModelTaskContributionValidationResult.Reject(
                                AIModelTaskContributionValidationStatus.PausedTask,
                                "Paused tasks cannot receive work contributions.");
                        }
                        if (lookup.Task.State == AIModelTaskLifecycleState.Completed)
                        {
                            return AIModelTaskContributionValidationResult.Reject(
                                AIModelTaskContributionValidationStatus.CompletedTask,
                                "Completed tasks cannot receive work contributions.");
                        }
                        if (lookup.Task.State == AIModelTaskLifecycleState.Invalidated)
                        {
                            return AIModelTaskContributionValidationResult.Reject(
                                AIModelTaskContributionValidationStatus.InvalidatedTask,
                                "Invalidated tasks cannot receive work contributions.");
                        }
                    }
                }

                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.MissingActiveTask,
                    "The department has no active AI task.");
            }

            if (activeTasks.Length != 1)
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.MissingActiveTask,
                    "The department has conflicting active AI task records.");
            }

            AIModelTaskAssignment activeTask = activeTasks[0];

            if (!AIModelOwnershipValidator.IsOwnedBy(
                    activeTask.Identity.CampaignId,
                    activeTask.Identity.OwnerCompanyId,
                    context) ||
                !string.Equals(activeTask.Identity.CampaignId, campaignId, StringComparison.Ordinal) ||
                !string.Equals(activeTask.Identity.OwnerCompanyId, ownerCompanyId, StringComparison.Ordinal))
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.OwnershipMismatch,
                    "Active task is not owned by the active campaign and company.");
            }

            if (!string.Equals(activeTask.Identity.TaskId, taskId, StringComparison.Ordinal))
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.TaskIdMismatch,
                    "The active task ID does not match the contribution task ID.");
            }

            if (activeTask.Revision != taskRevision)
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.TaskRevisionMismatch,
                    "The active task revision does not match the expected task revision.");
            }

            if (destination == null ||
                activeTask.Identity.Type != destination.TaskType)
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.DestinationTypeMismatch,
                    "Destination task type does not match the active task type.");
            }

            if (!destination.MatchesTaskIdentity(activeTask.Identity))
            {
                return AIModelTaskContributionValidationResult.Reject(
                    AIModelTaskContributionValidationStatus.DestinationIdentityMismatch,
                    "Destination target identity does not match the active task target.");
            }

            if (destination.TaskType == AIModelTaskType.ModelTraining)
            {
                if (!_projects.TryGetValue(activeTask.Identity.ProjectId, out AIModelTrainingProject project) ||
                    !_models.TryGetValue(activeTask.Identity.ModelId, out AIModel model))
                {
                    return AIModelTaskContributionValidationResult.Reject(
                        AIModelTaskContributionValidationStatus.DestinationIdentityMismatch,
                        "The training project or model no longer exists.");
                }
                if (project.State == AIModelTrainingProjectState.TrainingCompleted ||
                    project.State == AIModelTrainingProjectState.EvaluatedPassed ||
                    project.State == AIModelTrainingProjectState.Released)
                {
                    return AIModelTaskContributionValidationResult.Reject(
                        AIModelTaskContributionValidationStatus.CompletedTask,
                        "The training target has completed.");
                }
                if (project.State == AIModelTrainingProjectState.Cancelled ||
                    project.State == AIModelTrainingProjectState.EvaluationFailed)
                {
                    return AIModelTaskContributionValidationResult.Reject(
                        AIModelTaskContributionValidationStatus.InvalidatedTask,
                        "The training target is closed or invalidated.");
                }
                if (project.State != AIModelTrainingProjectState.Training)
                {
                    return AIModelTaskContributionValidationResult.Reject(
                        AIModelTaskContributionValidationStatus.DestinationIdentityMismatch,
                        "The training project is not accepting work.");
                }
            }
            else if (destination.TaskType == AIModelTaskType.TechnologyDevelopment)
            {
                if (!_technologyProjects.TryGetValue(activeTask.Identity.ProjectId, out AIModelProjectTechnologyState techState) ||
                    !techState.Objectives.TryGetValue(activeTask.Identity.ObjectiveId, out AIModelTechnologyDevelopmentObjective objective))
                {
                    return AIModelTaskContributionValidationResult.Reject(
                        AIModelTaskContributionValidationStatus.DestinationIdentityMismatch,
                        "The technology objective is not registered.");
                }
                if (objective.Status == AIModelTechnologyObjectiveStatus.Completed)
                {
                    return AIModelTaskContributionValidationResult.Reject(
                        AIModelTaskContributionValidationStatus.CompletedTask,
                        "The technology objective has completed.");
                }
                if (objective.Status == AIModelTechnologyObjectiveStatus.Cancelled ||
                    objective.Status == AIModelTechnologyObjectiveStatus.Invalidated)
                {
                    return AIModelTaskContributionValidationResult.Reject(
                        AIModelTaskContributionValidationStatus.InvalidatedTask,
                        "The technology objective is cancelled or invalidated.");
                }
                if (objective.Status != AIModelTechnologyObjectiveStatus.Active)
                {
                    return AIModelTaskContributionValidationResult.Reject(
                        AIModelTaskContributionValidationStatus.DestinationIdentityMismatch,
                        "The technology objective is not active.");
                }
            }

            return new AIModelTaskContributionValidationResult(
                AIModelTaskContributionValidationStatus.Accepted,
                "Intake parameters valid.");
        }

        public decimal BaseComputeCapacity
        {
            get
            {
                lock (_lock)
                    return _baseComputeCapacity;
            }
        }

        public bool TrySetBaseComputeCapacity(decimal capacity, out string error)
        {
            if (capacity <= 0m)
            {
                error = "Base compute capacity must be positive.";
                return false;
            }
            if (!TryResolveContext(out _, out error))
                return false;

            lock (_lock)
                _baseComputeCapacity = capacity;
            error = null;
            return true;
        }

        public decimal GetConsumedContributionWork(Guid contributionId)
        {
            lock (_lock)
                return _trainingContributionConsumption.TryGetValue(
                    contributionId,
                    out decimal consumed)
                    ? consumed
                    : 0m;
        }

        internal bool TryCaptureWorkBudget(
            AIModelTrainingWeekIdentity weekIdentity,
            out AIModelWorkBudgetSnapshot budget,
            out string error)
        {
            budget = null;
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
                return false;
            if (!string.Equals(
                    weekIdentity.CampaignId,
                    context.CampaignId.Value.ToString("D"),
                    StringComparison.Ordinal) ||
                !string.Equals(
                    weekIdentity.OwnerCompanyId,
                    context.CompanyId.Value.ToString(CultureInfo.InvariantCulture),
                    StringComparison.Ordinal))
            {
                error = "Work-budget week identity does not match the current campaign and company.";
                return false;
            }

            lock (_lock)
            {
                if (!TryCaptureWorkBudget_NoLock(
                        context,
                        weekIdentity,
                        out budget,
                        out error))
                    return false;
                if (!TryResolveContext(
                        out PlayerCompanyContextResult currentContext,
                        out string currentContextError) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                {
                    error = currentContextError ??
                        "Player-company identity changed while capturing the work budget.";
                    budget = null;
                    return false;
                }
                error = null;
                return true;
            }
        }

        internal AIModelWorkAllocationLedger CaptureWorkAllocationLedger()
        {
            lock (_lock)
                return _workAllocationLedger;
        }

        internal AIModelAutomaticWorkAllocationStatus TryStageAutomaticWorkAllocations(
            Guid operationId,
            AIModelAutomaticWorkAllocationInput input,
            AIModelAutomaticWorkAllocationPolicyRegistry policyRegistry,
            string policyId,
            int policyVersion,
            out AIModelWorkAllocationLedger candidate,
            out string error)
        {
            candidate = null;
            if (!TryResolveContext(out PlayerCompanyContextResult context, out error))
                return AIModelAutomaticWorkAllocationStatus.InvalidInput;
            if (input == null ||
                !string.Equals(
                    input.WeekIdentity.CampaignId,
                    context.CampaignId.Value.ToString("D"),
                    StringComparison.Ordinal) ||
                !string.Equals(
                    input.WeekIdentity.OwnerCompanyId,
                    context.CompanyId.Value.ToString(CultureInfo.InvariantCulture),
                    StringComparison.Ordinal))
            {
                error = "Allocation input identity does not match the current campaign and company.";
                return AIModelAutomaticWorkAllocationStatus.InvalidInput;
            }

            lock (_lock)
            {
                if (input.LedgerRevision != _workAllocationLedger.Revision)
                {
                    error = "Allocation input was created from a stale manager ledger revision.";
                    return AIModelAutomaticWorkAllocationStatus.StaleLedger;
                }
                if (policyRegistry == null ||
                    !policyRegistry.TryResolve(
                        policyId,
                        policyVersion,
                        out IAIModelAutomaticWorkAllocationPolicy policy))
                {
                    error = $"Allocation policy '{policyId}' version {policyVersion} is unavailable.";
                    return AIModelAutomaticWorkAllocationStatus.PolicyUnavailable;
                }
                if (!string.Equals(policy.Id, policyId, StringComparison.Ordinal) ||
                    policy.Version != policyVersion)
                {
                    error = "Resolved allocation policy identity does not match the requested version.";
                    return AIModelAutomaticWorkAllocationStatus.PolicyUnavailable;
                }

                if (!TryCaptureWorkBudget_NoLock(
                        context,
                        input.WeekIdentity,
                        out AIModelWorkBudgetSnapshot budget,
                        out error))
                    return AIModelAutomaticWorkAllocationStatus.InvalidInput;
                if (input.BudgetRevision != budget.ConsumptionLedgerRevision)
                {
                    error = "Allocation input was created from a stale work-budget revision.";
                    return AIModelAutomaticWorkAllocationStatus.StaleLedger;
                }

                Dictionary<Guid, AIModelWorkBudgetEntry> budgetByContribution =
                    budget.Entries.ToDictionary(entry => entry.ContributionId);
                foreach (AIModelAutomaticWorkAllocationOffer offer in input.Offers)
                {
                    if (!_trainingContributionIds.Contains(
                            offer.Contribution.ContributionId) ||
                        !_trainingContributions.Any(contribution =>
                            ReferenceEquals(contribution, offer.Contribution)) ||
                        !budgetByContribution.TryGetValue(
                            offer.Contribution.ContributionId,
                            out AIModelWorkBudgetEntry budgetEntry) ||
                        offer.MaximumAllocatableWork != budgetEntry.AvailableWork ||
                        offer.UnallocatedWork > budgetEntry.AvailableWork ||
                        !string.Equals(
                            budgetEntry.TrainingProjectId,
                            offer.Contribution.TrainingProjectId,
                            StringComparison.Ordinal) ||
                        !string.Equals(
                            budgetEntry.SourceVersionId,
                            input.SourceVersionId,
                            StringComparison.Ordinal) ||
                        !string.Equals(input.ModelId, budgetEntry.ModelId, StringComparison.Ordinal) ||
                        !string.Equals(input.SpecializationId, budgetEntry.SpecializationId, StringComparison.Ordinal))
                    {
                        error = "Allocation offer is not an authoritative, currently available contribution budget.";
                        return AIModelAutomaticWorkAllocationStatus.InvalidInput;
                    }
                }

                AIModelAutomaticWorkAllocationResult policyResult;
                try
                {
                    policyResult = policy.Evaluate(input);
                }
                catch (Exception ex)
                {
                    error = $"Allocation policy failed: {ex.GetType().Name}.";
                    return AIModelAutomaticWorkAllocationStatus.InvalidDecision;
                }
                if (!string.Equals(policy.Id, policyId, StringComparison.Ordinal) ||
                    policy.Version != policyVersion ||
                    policyResult == null ||
                    policyResult.Status != AIModelAutomaticWorkAllocationStatus.Ready ||
                    !string.Equals(policyResult.PolicyId, policyId, StringComparison.Ordinal) ||
                    policyResult.PolicyVersion != policyVersion)
                {
                    error = "Allocation policy returned an invalid result or changed its registered identity.";
                    return AIModelAutomaticWorkAllocationStatus.InvalidDecision;
                }

                AIModelAutomaticWorkAllocationStatus status =
                    _workAllocationLedger.TryStage(
                        _workAllocationLedger.Revision,
                        operationId,
                        input,
                        policyResult,
                        out candidate,
                        out error);
                return status;
            }
        }

        internal AIModelAutomaticWorkAllocationStatus TryCommitWorkAllocationCandidate(
            long expectedRevision,
            AIModelWorkAllocationLedger candidate,
            out string error)
        {
            lock (_lock)
            {
                if (candidate == null)
                {
                    error = "Allocation candidate is required.";
                    return AIModelAutomaticWorkAllocationStatus.InvalidInput;
                }
                if (expectedRevision != _workAllocationLedger.Revision)
                {
                    error = "Manager allocation ledger revision is stale.";
                    return AIModelAutomaticWorkAllocationStatus.StaleLedger;
                }
                error = "Allocation publication requires the joint weekly transaction; no Phase 6 work was changed.";
                return AIModelAutomaticWorkAllocationStatus.WeeklyIntegrationRequired;
            }
        }

        private bool TryCaptureWorkBudget_NoLock(
            PlayerCompanyContextResult context,
            AIModelTrainingWeekIdentity weekIdentity,
            out AIModelWorkBudgetSnapshot budget,
            out string error)
        {
            budget = null;
            if (context == null ||
                context.CampaignId != Guid.Parse(weekIdentity.CampaignId) ||
                context.CompanyId.Value.ToString(CultureInfo.InvariantCulture) !=
                    weekIdentity.OwnerCompanyId)
            {
                error = "Work-budget week identity does not match manager state.";
                return false;
            }

            var entries = new List<AIModelWorkBudgetEntry>();
            foreach (AIModelTrainingContribution contribution in _trainingContributions
                .OrderBy(item => item.ContributionDate.Year)
                .ThenBy(item => item.ContributionDate.Month)
                .ThenBy(item => item.ContributionDate.Week)
                .ThenBy(item => item.SourceEventId, StringComparer.Ordinal)
                .ThenBy(item => item.ContributionId))
            {
                if (CompareGameDates(contribution.ContributionDate, weekIdentity.Date) > 0)
                    continue;
                if (!_trainingContributionIds.Contains(contribution.ContributionId) ||
                    !AIModelOwnershipValidator.IsOwnedBy(
                        contribution.CampaignId,
                        contribution.OwnerCompanyId,
                        context) ||
                    !_projects.TryGetValue(
                        contribution.TrainingProjectId,
                        out AIModelTrainingProject project) ||
                    !_models.TryGetValue(contribution.ModelId, out AIModel model) ||
                    !AIModelOwnershipValidator.IsOwnedBy(model, context) ||
                    !string.Equals(project.ProjectId, contribution.TrainingProjectId, StringComparison.Ordinal) ||
                    !string.Equals(project.TargetModelId, contribution.ModelId, StringComparison.Ordinal) ||
                    !string.Equals(project.CampaignId, contribution.CampaignId, StringComparison.Ordinal) ||
                    !string.Equals(project.OwnerCompanyId, contribution.OwnerCompanyId, StringComparison.Ordinal) ||
                    !string.Equals(model.ModelId, contribution.ModelId, StringComparison.Ordinal) ||
                    !string.Equals(model.CampaignId, contribution.CampaignId, StringComparison.Ordinal) ||
                    !string.Equals(model.OwnerCompanyId, contribution.OwnerCompanyId, StringComparison.Ordinal) ||
                    !string.Equals(model.TypeId, contribution.SpecializationId, StringComparison.Ordinal) ||
                    project.SourceVersionNumber != contribution.SourceVersionNumber)
                {
                    error = $"Accepted contribution '{contribution.ContributionId:D}' does not match an active project/model identity.";
                    return false;
                }
                if (project.State != AIModelTrainingProjectState.Training)
                    continue;

                string sourceVersionId = null;
                if (project.SourceVersionNumber.HasValue)
                {
                    AIModelVersion sourceVersion = model.Versions.FirstOrDefault(version =>
                        version.VersionNumber == project.SourceVersionNumber.Value);
                    if (sourceVersion == null ||
                        model.CurrentVersionNumber != project.SourceVersionNumber.Value ||
                        !string.Equals(
                            sourceVersion.VersionId,
                            AIModelVersion.CreateVersionId(
                                model.ModelId,
                                project.SourceVersionNumber.Value),
                            StringComparison.Ordinal))
                    {
                        error = $"Contribution '{contribution.ContributionId:D}' is pinned to a stale source version.";
                        return false;
                    }
                    sourceVersionId = sourceVersion.VersionId;
                }
                else if (project.Kind != AIModelTrainingProjectKind.InitialDevelopment ||
                         project.SourceVersionNumber.HasValue)
                {
                    error = $"Contribution '{contribution.ContributionId:D}' has invalid initial-development lineage.";
                    return false;
                }

                decimal consumed = _trainingContributionConsumption.TryGetValue(
                    contribution.ContributionId,
                    out decimal consumedValue)
                    ? consumedValue
                    : 0m;
                decimal reserved = _workAllocationLedger.GetAllocatedWork(
                    contribution.ContributionId);
                if (consumed < 0m ||
                    reserved < 0m ||
                    checked(consumed + reserved) > contribution.ContributionValue)
                {
                    error = $"Contribution '{contribution.ContributionId:D}' has invalid consumed/reserved work totals.";
                    return false;
                }
                entries.Add(new AIModelWorkBudgetEntry(
                    contribution,
                    sourceVersionId,
                    checked(contribution.ContributionValue - consumed - reserved),
                    reserved,
                    consumed));
            }

            budget = new AIModelWorkBudgetSnapshot(
                weekIdentity,
                _consumptionLedgerRevision,
                _workAllocationLedger.Revision,
                entries);
            error = null;
            return true;
        }

        internal bool TryCreateTrainingEvidenceReceipt(
            Guid contributionId,
            out AIModelTrainingEvidenceReceipt receipt,
            out string error)
        {
            receipt = null;
            if (contributionId == Guid.Empty)
            {
                error = "Contribution ID must be nonempty.";
                return false;
            }
            if (!TryResolveContext(
                    out PlayerCompanyContextResult context,
                    out error))
                return false;

            lock (_lock)
            {
                AIModelTrainingContribution contribution = _trainingContributions
                    .FirstOrDefault(candidate =>
                        candidate.ContributionId == contributionId);
                if (contribution == null ||
                    !_trainingContributionIds.Contains(contributionId))
                {
                    error = "Contribution is not present in the accepted contribution registry.";
                    return false;
                }
                if (!AIModelOwnershipValidator.IsOwnedBy(
                        contribution.CampaignId,
                        contribution.OwnerCompanyId,
                        context) ||
                    !_projects.TryGetValue(
                        contribution.TrainingProjectId,
                        out AIModelTrainingProject project) ||
                    !_models.TryGetValue(contribution.ModelId, out AIModel model) ||
                    !AIModelOwnershipValidator.IsOwnedBy(model, context) ||
                    !string.Equals(project.ProjectId, contribution.TrainingProjectId, StringComparison.Ordinal) ||
                    !string.Equals(project.TargetModelId, contribution.ModelId, StringComparison.Ordinal) ||
                    !string.Equals(project.CampaignId, contribution.CampaignId, StringComparison.Ordinal) ||
                    !string.Equals(project.OwnerCompanyId, contribution.OwnerCompanyId, StringComparison.Ordinal) ||
                    !string.Equals(model.ModelId, contribution.ModelId, StringComparison.Ordinal) ||
                    !string.Equals(model.CampaignId, contribution.CampaignId, StringComparison.Ordinal) ||
                    !string.Equals(model.OwnerCompanyId, contribution.OwnerCompanyId, StringComparison.Ordinal) ||
                    !string.Equals(model.TypeId, contribution.SpecializationId, StringComparison.Ordinal) ||
                    !string.Equals(project.CampaignId, model.CampaignId, StringComparison.Ordinal) ||
                    !string.Equals(project.OwnerCompanyId, model.OwnerCompanyId, StringComparison.Ordinal) ||
                    !string.Equals(project.TargetModelId, model.ModelId, StringComparison.Ordinal) ||
                    project.SourceVersionNumber != contribution.SourceVersionNumber)
                {
                    error = "Accepted contribution no longer matches the current campaign, company, project, model, specialization, or source version.";
                    return false;
                }

                string sourceVersionId = null;
                if (project.SourceVersionNumber.HasValue)
                {
                    AIModelVersion sourceVersion = model.Versions.FirstOrDefault(version =>
                        version.VersionNumber == project.SourceVersionNumber.Value);
                    if (sourceVersion == null ||
                        model.CurrentVersionNumber != project.SourceVersionNumber.Value ||
                        !string.Equals(
                            sourceVersion.VersionId,
                            AIModelVersion.CreateVersionId(
                                model.ModelId,
                                project.SourceVersionNumber.Value),
                            StringComparison.Ordinal))
                    {
                        error = "Contribution refers to a missing or stale source version.";
                        return false;
                    }
                    sourceVersionId = sourceVersion.VersionId;
                }
                else if (project.Kind != AIModelTrainingProjectKind.InitialDevelopment ||
                         project.SourceVersionNumber.HasValue)
                {
                    error = "Initial-development contribution has conflicting model version state.";
                    return false;
                }

                if (!_trainingContributionConsumption.TryGetValue(
                        contributionId,
                        out decimal consumedWork) ||
                    consumedWork <= 0m ||
                    consumedWork > contribution.ContributionValue)
                {
                    error = "Contribution has no valid, positive consumed-work ledger amount.";
                    return false;
                }
                if (!TryResolveContext(
                        out PlayerCompanyContextResult currentContext,
                        out string currentContextError) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                {
                    error = currentContextError ??
                        "Player-company identity changed while evidence was being resolved.";
                    return false;
                }

                receipt = new AIModelTrainingEvidenceReceipt(
                    _evidenceAuthorityEpoch,
                    _consumptionLedgerRevision,
                    contribution,
                    sourceVersionId,
                    consumedWork);
                error = null;
                return true;
            }
        }

        internal bool IsCurrentTrainingEvidenceReceipt(
            AIModelTrainingEvidenceReceipt receipt)
        {
            if (receipt == null ||
                !TryResolveContext(out PlayerCompanyContextResult context, out _))
                return false;

            lock (_lock)
            {
                if (!TryResolveContext(
                        out PlayerCompanyContextResult currentContext,
                        out _) ||
                    currentContext.CampaignId != context.CampaignId ||
                    currentContext.CompanyId != context.CompanyId)
                    return false;

                return receipt.AuthorityEpoch == _evidenceAuthorityEpoch &&
                    receipt.LedgerRevision == _consumptionLedgerRevision &&
                    _trainingContributionIds.Contains(receipt.ContributionId) &&
                    _trainingContributions.Any(contribution =>
                        ReferenceEquals(contribution, receipt.AcceptedContribution)) &&
                    _trainingContributionConsumption.TryGetValue(
                        receipt.ContributionId,
                        out decimal consumedWork) &&
                    consumedWork == receipt.ConsumedWorkAmount &&
                    _projects.TryGetValue(
                        receipt.TrainingProjectId,
                        out AIModelTrainingProject project) &&
                    _models.TryGetValue(receipt.ModelId, out AIModel model) &&
                    string.Equals(project.ProjectId, receipt.TrainingProjectId, StringComparison.Ordinal) &&
                    string.Equals(project.TargetModelId, receipt.ModelId, StringComparison.Ordinal) &&
                    string.Equals(project.CampaignId, receipt.CampaignId, StringComparison.Ordinal) &&
                    string.Equals(project.OwnerCompanyId, receipt.OwnerCompanyId, StringComparison.Ordinal) &&
                    project.SourceVersionNumber == receipt.SourceVersionNumber &&
                    string.Equals(model.TypeId, receipt.SpecializationId, StringComparison.Ordinal) &&
                    string.Equals(model.CampaignId, receipt.CampaignId, StringComparison.Ordinal) &&
                    string.Equals(model.OwnerCompanyId, receipt.OwnerCompanyId, StringComparison.Ordinal) &&
                    AIModelOwnershipValidator.IsOwnedBy(
                        receipt.CampaignId,
                        receipt.OwnerCompanyId,
                        context) &&
                    (!receipt.SourceVersionNumber.HasValue ||
                     (model.CurrentVersionNumber == receipt.SourceVersionNumber.Value &&
                      model.Versions.Any(version =>
                          version.VersionNumber == receipt.SourceVersionNumber.Value &&
                          string.Equals(
                              version.VersionId,
                              receipt.SourceVersionId,
                              StringComparison.Ordinal))));
            }
        }

        private void AdvanceConsumptionLedgerRevision_NoLock()
        {
            GetNextConsumptionLedgerState_NoLock(
                out Guid evidenceAuthorityEpoch,
                out long consumptionLedgerRevision);
            _evidenceAuthorityEpoch = evidenceAuthorityEpoch;
            _consumptionLedgerRevision = consumptionLedgerRevision;
        }

        private void GetNextConsumptionLedgerState_NoLock(
            out Guid evidenceAuthorityEpoch,
            out long consumptionLedgerRevision)
        {
            if (_consumptionLedgerRevision == long.MaxValue)
            {
                evidenceAuthorityEpoch = Guid.NewGuid();
                consumptionLedgerRevision = 0;
                return;
            }

            evidenceAuthorityEpoch = _evidenceAuthorityEpoch;
            consumptionLedgerRevision = _consumptionLedgerRevision + 1;
        }

        public AIModelTrainingWeekIdentity? LastProcessedTrainingWeek
        {
            get
            {
                lock (_lock)
                    return _lastProcessedTrainingWeek;
            }
        }

        internal AIModelTrainingWeekResult ProcessTrainingWeek(
            AIModelGameDate date,
            AIModelComputeCapacityService capacityService)
        {
            if (capacityService == null)
            {
                return AIModelTrainingWeekResult.Failure(
                    AIModelTrainingWeekStatus.InvalidInput,
                    "Compute capacity service is unavailable.");
            }
            if (!TryResolveContext(out PlayerCompanyContextResult context, out string contextError))
            {
                return AIModelTrainingWeekResult.Failure(
                    AIModelTrainingWeekStatus.ContextUnavailable,
                    contextError);
            }

            AIModelTrainingWeekIdentity weekIdentity;
            try
            {
                weekIdentity = new AIModelTrainingWeekIdentity(
                    context.CampaignId.Value.ToString("D"),
                    context.CompanyId.Value.ToString(CultureInfo.InvariantCulture),
                    date);
            }
            catch (ArgumentException ex)
            {
                return AIModelTrainingWeekResult.Failure(
                    AIModelTrainingWeekStatus.InvalidInput,
                    ex.Message);
            }

            lock (_lock)
            {
                if (_lastProcessedTrainingWeek.HasValue)
                {
                    AIModelTrainingWeekIdentity last = _lastProcessedTrainingWeek.Value;
                    if (last == weekIdentity)
                    {
                        return AIModelTrainingWeekResult.Failure(
                            AIModelTrainingWeekStatus.AlreadyProcessed,
                            "This campaign/company game week was already processed.",
                            weekIdentity);
                    }
                    if (string.Equals(last.CampaignId, weekIdentity.CampaignId, StringComparison.Ordinal) &&
                        string.Equals(last.OwnerCompanyId, weekIdentity.OwnerCompanyId, StringComparison.Ordinal) &&
                        CompareGameDates(date, last.Date) < 0)
                    {
                        return AIModelTrainingWeekResult.Failure(
                            AIModelTrainingWeekStatus.StaleWeek,
                            "An older game week cannot be processed after a newer week.",
                            weekIdentity);
                    }
                }

                if (!capacityService.TryCalculateCapacity(
                        _baseComputeCapacity,
                        context,
                        out decimal availableCompute,
                        out string capacityError))
                {
                    return AIModelTrainingWeekResult.Failure(
                        AIModelTrainingWeekStatus.Failed,
                        capacityError,
                        weekIdentity);
                }

                try
                {
                    var stagedProjects = new Dictionary<string, AIModelTrainingProject>(
                        _projects,
                        StringComparer.Ordinal);
                    var stagedConsumption = new Dictionary<Guid, decimal>(
                        _trainingContributionConsumption);
                    var stagedAssignments = _assignments.CaptureAssignments();
                    var projectResults = new List<AIModelTrainingProjectWeekResult>();
                    decimal remainingCompute = availableCompute;
                    decimal totalComputeUsed = 0m;
                    decimal totalWorkProcessed = 0m;

                    // Stable project IDs define priority; each project either reserves its full
                    // weekly requirement or is skipped, leaving capacity for later projects.
                    foreach (AIModelTrainingProject project in _projects.Values
                        .Where(candidate => candidate.State == AIModelTrainingProjectState.Training)
                        .OrderBy(candidate => candidate.ProjectId, StringComparer.Ordinal))
                    {
                        if (!AIModelOwnershipValidator.IsOwnedBy(
                                project.CampaignId,
                                project.OwnerCompanyId,
                                context) ||
                            !_models.TryGetValue(project.TargetModelId, out AIModel model) ||
                            !AIModelOwnershipValidator.IsOwnedBy(model, context) ||
                            !string.Equals(project.CampaignId, model.CampaignId, StringComparison.Ordinal) ||
                            !string.Equals(project.OwnerCompanyId, model.OwnerCompanyId, StringComparison.Ordinal) ||
                            !string.Equals(project.TargetModelId, model.ModelId, StringComparison.Ordinal) ||
                            (project.Kind == AIModelTrainingProjectKind.InitialDevelopment &&
                             project.SourceVersionNumber.HasValue) ||
                            (project.Kind == AIModelTrainingProjectKind.Improvement &&
                             (!project.SourceVersionNumber.HasValue ||
                              project.SourceVersionNumber.Value != model.CurrentVersionNumber ||
                              !model.Versions.Any(version =>
                                  version.VersionNumber == project.SourceVersionNumber.Value))))
                        {
                            return AIModelTrainingWeekResult.Failure(
                                AIModelTrainingWeekStatus.Failed,
                                $"Active training project '{project.ProjectId}' has invalid model or ownership data.",
                                weekIdentity);
                        }
                        if (!_catalog.TryGetDefinition(model.TypeId, out AIModelDefinition specialization) ||
                            specialization.TrainingRequirements == null ||
                            specialization.TrainingRequirements.RequiredWork <= 0m ||
                            specialization.TrainingRequirements.MinimumWeeks <= 0 ||
                            specialization.ComputeRequirements == null ||
                            specialization.ComputeRequirements.UnitsPerWeek <= 0m ||
                            project.TrainingWorkCompleted > specialization.TrainingRequirements.RequiredWork)
                        {
                            return AIModelTrainingWeekResult.Failure(
                                AIModelTrainingWeekStatus.Failed,
                                $"Active training project '{project.ProjectId}' has invalid specialization requirements or progress.",
                                weekIdentity);
                        }

                        decimal computeRequired = specialization.ComputeRequirements.UnitsPerWeek;
                        if (computeRequired > remainingCompute)
                        {
                            projectResults.Add(new AIModelTrainingProjectWeekResult(
                                project.ProjectId,
                                computeRequired,
                                0m,
                                0m,
                                project.TrainingWorkCompleted,
                                project.CompletedTrainingWeeks,
                                project.State));
                            continue;
                        }

                        // One contribution point is one work unit; compute gates throughput but
                        // never creates work on its own. Only a fully allocated week counts toward
                        // the specialization's minimum duration.
                        remainingCompute = checked(remainingCompute - computeRequired);
                        totalComputeUsed = checked(totalComputeUsed + computeRequired);
                        decimal workRemaining = checked(
                            specialization.TrainingRequirements.RequiredWork -
                            project.TrainingWorkCompleted);
                        decimal projectWorkProcessed = 0m;

                        foreach (AIModelTrainingContribution contribution in _trainingContributions
                            .Where(candidate =>
                                string.Equals(
                                    candidate.TrainingProjectId,
                                    project.ProjectId,
                                    StringComparison.Ordinal) &&
                                CompareGameDates(candidate.ContributionDate, date) <= 0)
                            .OrderBy(candidate => candidate.ContributionDate.Year)
                            .ThenBy(candidate => candidate.ContributionDate.Month)
                            .ThenBy(candidate => candidate.ContributionDate.Week)
                            .ThenBy(candidate => candidate.SourceEventId, StringComparer.Ordinal))
                        {
                            if (!AIModelOwnershipValidator.IsOwnedBy(
                                    contribution.CampaignId,
                                    contribution.OwnerCompanyId,
                                    context) ||
                                !string.Equals(contribution.ModelId, model.ModelId, StringComparison.Ordinal) ||
                                !string.Equals(contribution.SpecializationId, model.TypeId, StringComparison.Ordinal) ||
                                contribution.SourceVersionNumber != project.SourceVersionNumber)
                            {
                                return AIModelTrainingWeekResult.Failure(
                                    AIModelTrainingWeekStatus.Failed,
                                    $"Contribution '{contribution.ContributionId:D}' does not match its training project owner or target.",
                                    weekIdentity);
                            }

                            decimal alreadyConsumed = stagedConsumption.TryGetValue(
                                contribution.ContributionId,
                                out decimal consumed)
                                ? consumed
                                : 0m;
                            if (alreadyConsumed < 0m ||
                                alreadyConsumed > contribution.ContributionValue)
                            {
                                return AIModelTrainingWeekResult.Failure(
                                    AIModelTrainingWeekStatus.Failed,
                                    $"Contribution '{contribution.ContributionId:D}' has invalid consumption state.",
                                    weekIdentity);
                            }

                            decimal contributionRemaining = checked(
                                contribution.ContributionValue - alreadyConsumed);
                            decimal workToProcess = Math.Min(contributionRemaining, workRemaining);
                            if (workToProcess <= 0m)
                                continue;

                            decimal updatedConsumption = checked(alreadyConsumed + workToProcess);
                            stagedConsumption[contribution.ContributionId] = updatedConsumption;
                            projectWorkProcessed = checked(projectWorkProcessed + workToProcess);
                            workRemaining = checked(workRemaining - workToProcess);
                            if (workRemaining == 0m)
                                break;
                        }

                        int trainingWeeks = checked(project.CompletedTrainingWeeks + 1);
                        decimal trainingWork = checked(
                            project.TrainingWorkCompleted + projectWorkProcessed);
                        AIModelTrainingProject updatedProject = project.WithTrainingProgress(
                            trainingWork,
                            trainingWeeks,
                            specialization.TrainingRequirements.RequiredWork,
                            specialization.TrainingRequirements.MinimumWeeks);
                        stagedProjects[project.ProjectId] = updatedProject;
                        if (updatedProject.State == AIModelTrainingProjectState.TrainingCompleted)
                        {
                            foreach (int departmentId in stagedAssignments
                                .Where(assignment => string.Equals(
                                    assignment.Value,
                                    project.ProjectId,
                                    StringComparison.Ordinal))
                                .Select(assignment => assignment.Key)
                                .ToArray())
                            {
                                stagedAssignments.Remove(departmentId);
                            }
                        }
                        totalWorkProcessed = checked(totalWorkProcessed + projectWorkProcessed);
                        projectResults.Add(new AIModelTrainingProjectWeekResult(
                            project.ProjectId,
                            computeRequired,
                            computeRequired,
                            projectWorkProcessed,
                            updatedProject.TrainingWorkCompleted,
                            updatedProject.CompletedTrainingWeeks,
                            updatedProject.State));
                    }

                    Dictionary<string, AIModelTaskAssignment> stagedTasks =
                        _assignments.PrepareAssignments(stagedAssignments, stagedProjects);
                    if (!TryResolveContext(
                            out PlayerCompanyContextResult commitContext,
                            out string commitContextError) ||
                        commitContext.CampaignId != context.CampaignId ||
                        commitContext.CompanyId != context.CompanyId)
                    {
                        return AIModelTrainingWeekResult.Failure(
                            AIModelTrainingWeekStatus.ContextUnavailable,
                            commitContextError ??
                                "Player-company identity changed before weekly progression could commit.",
                            weekIdentity);
                    }

                    GetNextConsumptionLedgerState_NoLock(
                        out Guid stagedEvidenceAuthorityEpoch,
                        out long stagedConsumptionLedgerRevision);
                    var processedResult = new AIModelTrainingWeekResult(
                        AIModelTrainingWeekStatus.Processed,
                        weekIdentity,
                        availableCompute,
                        totalComputeUsed,
                        totalWorkProcessed,
                        projectResults,
                        null);

                    _projects = stagedProjects;
                    _trainingContributionConsumption = stagedConsumption;
                    _assignments.PublishTasks_NoLock(stagedTasks);
                    _lastProcessedTrainingWeek = weekIdentity;
                    _evidenceAuthorityEpoch = stagedEvidenceAuthorityEpoch;
                    _consumptionLedgerRevision = stagedConsumptionLedgerRevision;
                    return processedResult;
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[AIModelTrainingProgression] Weekly processing failed atomically for {weekIdentity.Date.Year}-{weekIdentity.Date.Month}-{weekIdentity.Date.Week}: {ex}");
                    return AIModelTrainingWeekResult.Failure(
                        AIModelTrainingWeekStatus.Failed,
                        $"Weekly training processing failed: {ex.GetType().Name}.",
                        weekIdentity);
                }
            }
        }

        internal bool TryResolveContext(
            out PlayerCompanyContextResult context,
            out string error)
        {
            try
            {
                context = _contextProvider();
            }
            catch (Exception ex)
            {
                context = null;
                error = $"Player company context resolution failed: {ex.Message}";
                return false;
            }
            if (context == null || !context.IsAvailable ||
                !context.CampaignId.HasValue || context.CampaignId.Value == Guid.Empty ||
                !context.CompanyId.HasValue || context.CompanyId.Value <= 0)
            {
                error = $"Player company context is unavailable ({context?.Status.ToString() ?? "missing result"}).";
                return false;
            }
            error = null;
            return true;
        }

        internal static bool IsActive(AIModelTrainingProjectState state)
        {
            return state == AIModelTrainingProjectState.Created ||
                state == AIModelTrainingProjectState.Prepared ||
                state == AIModelTrainingProjectState.Training ||
                state == AIModelTrainingProjectState.TrainingCompleted ||
                state == AIModelTrainingProjectState.EvaluatedPassed;
        }

        internal static bool IsAssignmentEligible(AIModelTrainingProjectState state)
        {
            return state == AIModelTrainingProjectState.Created ||
                state == AIModelTrainingProjectState.Prepared ||
                state == AIModelTrainingProjectState.Training;
        }

        internal static int CompareGameDates(AIModelGameDate left, AIModelGameDate right)
        {
            int year = left.Year.CompareTo(right.Year);
            if (year != 0)
                return year;
            int month = left.Month.CompareTo(right.Month);
            return month != 0 ? month : left.Week.CompareTo(right.Week);
        }

        private static bool HasValidRequirements(AIModelDefinition definition)
        {
            return definition != null &&
                definition.TrainingRequirements != null &&
                definition.TrainingRequirements.RequiredWork > 0m &&
                definition.TrainingRequirements.MinimumWeeks > 0 &&
                definition.ComputeRequirements != null &&
                definition.ComputeRequirements.UnitsPerWeek > 0m;
        }

        private void RefreshModelLifecycle_NoLock(string modelId)
        {
            if (!_models.TryGetValue(modelId, out AIModel model))
                return;
            bool hasActiveProject = _projects.Values.Any(project =>
                project.TargetModelId == modelId && IsActive(project.State));
            AIModelLifecycleState state = hasActiveProject
                ? AIModelLifecycleState.Training
                : model.CurrentVersionNumber > 0
                    ? AIModelLifecycleState.Released
                    : AIModelLifecycleState.Development;
            _models[modelId] = model.WithLifecycleState(state);
        }

        internal AIModelManagerState CaptureState()
        {
            lock (_lock)
                return CaptureState_NoLock();
        }

        internal AIModelManagerState CaptureState(
            AIStudioAssignmentManager studioAssignments,
            JToken preservedStudioPayload = null)
        {
            lock (_lock)
            {
                if (studioAssignments == null)
                    return CaptureState_NoLock();

                lock (studioAssignments.SyncRoot)
                    return CaptureState_NoLock().WithAIStudio(
                        studioAssignments.CaptureState_NoLock(),
                        preservedStudioPayload);
            }
        }

        internal AIModelManagerState CaptureRollbackState(
            AIStudioAssignmentManager studioAssignments,
            out PreparedPublication rollbackPublication)
        {
            lock (_lock)
            {
                AIModelManagerState state;
                if (studioAssignments == null)
                {
                    state = CaptureState_NoLock();
                }
                else
                {
                    lock (studioAssignments.SyncRoot)
                    {
                        state = CaptureState_NoLock().WithAIStudio(
                            studioAssignments.CaptureState_NoLock(),
                            null);
                    }
                }
                rollbackPublication = PrepareRollbackPublication_NoLock(state);
                return state;
            }
        }

        private AIModelManagerState CaptureState_NoLock()
        {
            return new AIModelManagerState(
                _models.Values.ToArray(),
                _projects.Values.ToArray(),
                _assignments.CaptureAssignments(),
                _modelSequence,
                _projectSequence,
                _trainingContributions,
                _baseComputeCapacity,
                _lastProcessedTrainingWeek,
                _trainingContributionConsumption,
                taskAssignments: _assignments.CaptureTasks(),
                taskContributions: _taskContributions,
                technologyProjects: _technologyProjects);
        }

        internal JObject SaveState()
        {
            return AIModelManagerPersistence.Serialize(CaptureState());
        }

        internal JObject SaveState(
            AIStudioAssignmentManager studioAssignments,
            Newtonsoft.Json.Linq.JToken preservedStudioPayload)
        {
            AIModelManagerState state = CaptureState(
                studioAssignments,
                preservedStudioPayload);
            if (studioAssignments == null)
            {
                state = state.WithAIStudio(
                    AIStudioAssignmentManager.AIStudioAssignmentState.Empty,
                    preservedStudioPayload);
            }
            return AIModelManagerPersistence.Serialize(state);
        }

        internal bool TryStageLoad(
            JToken token,
            Guid campaignId,
            int companyId,
            out AIModelManagerState state,
            out string error,
            AIStudioAssignmentManager studioAssignments,
            out AIStudioRestorationResult studioRestorationResult)
        {
            studioRestorationResult = null;
            if (!AIModelManagerPersistence.TryDeserialize(
                token,
                campaignId,
                companyId,
                _catalog,
                _defaultComputeCapacity,
                out state,
                out error,
                _technologyCatalogProvider?.Invoke()))
                return false;

            if (state.Models.Any(model =>
                    !AIModelOwnershipValidator.IsOwnedBy(model,
                        PlayerCompanyContextResult.AvailableFor(campaignId, companyId))) ||
                state.Projects.Any(project =>
                    !AIModelOwnershipValidator.IsOwnedBy(
                        project.CampaignId,
                        project.OwnerCompanyId,
                        PlayerCompanyContextResult.AvailableFor(campaignId, companyId))))
            {
                state = null;
                error = "AI model registry contains data not owned by the active campaign and company.";
                return false;
            }
            AIStudioAssignmentManager.AIStudioAssignmentState studioState =
                AIStudioAssignmentManager.AIStudioAssignmentState.Empty;
            if (state.AIStudioPayloadRequired && state.AIStudioPayload == null)
            {
                studioRestorationResult = AIStudioRestorationResult.Failure(
                    AIStudioRestorationStatus.MalformedPayload,
                    "AIModels inner state v6 or later is missing its AIStudio payload.");
            }
            else if (state.AIStudioPayload != null)
            {
                if (studioAssignments == null)
                {
                    if (!IsEmptyAIStudioPayload(state.AIStudioPayload))
                    {
                        studioRestorationResult = AIStudioRestorationResult.Failure(
                            AIStudioRestorationStatus.ManagerUnavailable,
                            "AI Studio data is present, but no AI Studio assignment manager is attached for validation.");
                    }
                    else
                    {
                        studioRestorationResult = AIStudioRestorationResult.Success();
                    }
                }
                else if (studioAssignments.TryStageRestore(
                    state.AIStudioPayload,
                    campaignId,
                    companyId,
                    state.Models,
                    out studioState,
                    out studioRestorationResult))
                {
                    state = state.WithAIStudio(studioState, null);
                }
            }
            else
            {
                studioRestorationResult = AIStudioRestorationResult.Success();
            }

            if (studioRestorationResult != null && !studioRestorationResult.Succeeded)
            {
                state = null;
                error = studioRestorationResult.Error ??
                    "Embedded AI Studio state could not be restored.";
                return false;
            }

            if (state != null && !ReferenceEquals(state.AIStudioState, studioState))
                state = state.WithAIStudio(studioState, null);
            error = null;
            return true;
        }

        internal void PublishState(AIModelManagerState state)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            PreparedPublication prepared = PreparePublication(state);
            lock (_lock)
                PublishPrepared_NoLock(prepared);
        }

        internal PreparedPublication PreparePublication(AIModelManagerState state)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));

            var models = state.Models.ToDictionary(
                model => model.ModelId,
                StringComparer.Ordinal);
            var projects = state.Projects.ToDictionary(
                project => project.ProjectId,
                StringComparer.Ordinal);
            var trainingSources = new HashSet<string>(
                state.TrainingContributions.Select(item => item.SourceEventId),
                StringComparer.Ordinal);
            var trainingIds = new HashSet<Guid>(
                state.TrainingContributions.Select(item => item.ContributionId));
            var taskSources = new HashSet<string>(
                state.TaskContributions.Select(item => item.SourceEventId),
                StringComparer.Ordinal);
            var taskIds = new HashSet<Guid>(
                state.TaskContributions.Select(item => item.ContributionId));
            var tasks = state.TaskAssignments.Length > 0
                ? state.TaskAssignments
                : CreateLegacyTaskAssignments(state.Assignments, models, projects);

            return new PreparedPublication(
                models,
                projects,
                new List<AIModelTrainingContribution>(state.TrainingContributions),
                trainingSources,
                trainingIds,
                new Dictionary<Guid, decimal>(state.TrainingContributionConsumption),
                new Dictionary<string, AIModelProjectTechnologyState>(
                    state.TechnologyProjects,
                    StringComparer.Ordinal),
                new List<AIModelTaskContribution>(state.TaskContributions),
                taskSources,
                taskIds,
                _assignments.PrepareTasks(tasks),
                Guid.NewGuid(),
                0,
                0,
                new Dictionary<Guid, AIModelContributionSettlement>(),
                new AIModelWorkAllocationLedger(),
                state.ModelSequence,
                state.ProjectSequence,
                state.BaseComputeCapacity,
                state.LastProcessedTrainingWeek);
        }

        private PreparedPublication PrepareRollbackPublication_NoLock(
            AIModelManagerState state)
        {
            return PreparePublication(state).WithRuntimeState(
                _evidenceAuthorityEpoch,
                _consumptionLedgerRevision,
                _technologyRegistryRevision,
                _taskContributionSettlements,
                _workAllocationLedger);
        }

        internal void PublishPrepared_NoLock(PreparedPublication prepared)
        {
            _models = prepared.Models;
            _projects = prepared.Projects;
            _trainingContributions = prepared.TrainingContributions;
            _trainingContributionSources = prepared.TrainingContributionSources;
            _trainingContributionIds = prepared.TrainingContributionIds;
            _trainingContributionConsumption = prepared.TrainingContributionConsumption;
            _technologyProjects = prepared.TechnologyProjects;
            _taskContributions = prepared.TaskContributions;
            _taskContributionSources = prepared.TaskContributionSources;
            _taskContributionIds = prepared.TaskContributionIds;
            _taskContributionSettlements = prepared.TaskContributionSettlements;
            _assignments.PublishTasks_NoLock(prepared.TaskAssignments);
            _evidenceAuthorityEpoch = prepared.EvidenceAuthorityEpoch;
            _consumptionLedgerRevision = prepared.ConsumptionLedgerRevision;
            _technologyRegistryRevision = prepared.TechnologyRegistryRevision;
            _workAllocationLedger = prepared.WorkAllocationLedger;
            _modelSequence = prepared.ModelSequence;
            _projectSequence = prepared.ProjectSequence;
            _baseComputeCapacity = prepared.BaseComputeCapacity;
            _lastProcessedTrainingWeek = prepared.LastProcessedTrainingWeek;
        }

        private AIModelTaskAssignment[] CreateLegacyTaskAssignments(
            IDictionary<int, string> assignments,
            IDictionary<string, AIModel> models,
            IDictionary<string, AIModelTrainingProject> projects)
        {
            var tasks = new List<AIModelTaskAssignment>();
            var taskIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<int, string> assignment in assignments.OrderBy(item => item.Key))
            {
                if (!projects.TryGetValue(
                        assignment.Value ?? string.Empty,
                        out AIModelTrainingProject project) ||
                    !IsAssignmentEligible(project.State) ||
                    !models.TryGetValue(project.TargetModelId, out AIModel model) ||
                    !string.Equals(project.CampaignId, model.CampaignId, StringComparison.Ordinal) ||
                    !string.Equals(project.OwnerCompanyId, model.OwnerCompanyId, StringComparison.Ordinal) ||
                    (project.SourceVersionNumber.HasValue &&
                     (project.SourceVersionNumber.Value != model.CurrentVersionNumber ||
                      !model.Versions.Any(version =>
                          version.VersionNumber == project.SourceVersionNumber.Value))) ||
                    !_catalog.TryGetDefinition(model.TypeId, out _))
                    continue;

                AIModelTaskIdentity identity;
                try
                {
                    identity = AIModelTaskIdentity.ForModelTraining(project, model);
                }
                catch (ArgumentException)
                {
                    continue;
                }
                if (!taskIds.Add(identity.TaskId))
                    continue;
                tasks.Add(new AIModelTaskAssignment(
                    identity,
                    AIModelTaskLifecycleState.Active,
                    AIModelTaskLifecycleReason.None,
                    assignment.Key,
                    1));
            }
            return tasks.ToArray();
        }

        internal sealed class PreparedPublication
        {
            internal Dictionary<string, AIModel> Models { get; }
            internal Dictionary<string, AIModelTrainingProject> Projects { get; }
            internal List<AIModelTrainingContribution> TrainingContributions { get; }
            internal HashSet<string> TrainingContributionSources { get; }
            internal HashSet<Guid> TrainingContributionIds { get; }
            internal Dictionary<Guid, decimal> TrainingContributionConsumption { get; }
            internal Dictionary<string, AIModelProjectTechnologyState> TechnologyProjects { get; }
            internal List<AIModelTaskContribution> TaskContributions { get; }
            internal HashSet<string> TaskContributionSources { get; }
            internal HashSet<Guid> TaskContributionIds { get; }
            internal Dictionary<string, AIModelTaskAssignment> TaskAssignments { get; }
            internal Guid EvidenceAuthorityEpoch { get; }
            internal long ConsumptionLedgerRevision { get; }
            internal long TechnologyRegistryRevision { get; }
            internal Dictionary<Guid, AIModelContributionSettlement> TaskContributionSettlements { get; }
            internal AIModelWorkAllocationLedger WorkAllocationLedger { get; }
            internal int ModelSequence { get; }
            internal int ProjectSequence { get; }
            internal decimal BaseComputeCapacity { get; }
            internal AIModelTrainingWeekIdentity? LastProcessedTrainingWeek { get; }

            internal PreparedPublication(
                Dictionary<string, AIModel> models,
                Dictionary<string, AIModelTrainingProject> projects,
                List<AIModelTrainingContribution> trainingContributions,
                HashSet<string> trainingContributionSources,
                HashSet<Guid> trainingContributionIds,
                Dictionary<Guid, decimal> trainingContributionConsumption,
                Dictionary<string, AIModelProjectTechnologyState> technologyProjects,
                List<AIModelTaskContribution> taskContributions,
                HashSet<string> taskContributionSources,
                HashSet<Guid> taskContributionIds,
                Dictionary<string, AIModelTaskAssignment> taskAssignments,
                Guid evidenceAuthorityEpoch,
                long consumptionLedgerRevision,
                long technologyRegistryRevision,
                Dictionary<Guid, AIModelContributionSettlement> taskContributionSettlements,
                AIModelWorkAllocationLedger workAllocationLedger,
                int modelSequence,
                int projectSequence,
                decimal baseComputeCapacity,
                AIModelTrainingWeekIdentity? lastProcessedTrainingWeek)
            {
                Models = models;
                Projects = projects;
                TrainingContributions = trainingContributions;
                TrainingContributionSources = trainingContributionSources;
                TrainingContributionIds = trainingContributionIds;
                TrainingContributionConsumption = trainingContributionConsumption;
                TechnologyProjects = technologyProjects;
                TaskContributions = taskContributions;
                TaskContributionSources = taskContributionSources;
                TaskContributionIds = taskContributionIds;
                TaskAssignments = taskAssignments;
                EvidenceAuthorityEpoch = evidenceAuthorityEpoch;
                ConsumptionLedgerRevision = consumptionLedgerRevision;
                TechnologyRegistryRevision = technologyRegistryRevision;
                TaskContributionSettlements = taskContributionSettlements;
                WorkAllocationLedger = workAllocationLedger;
                ModelSequence = modelSequence;
                ProjectSequence = projectSequence;
                BaseComputeCapacity = baseComputeCapacity;
                LastProcessedTrainingWeek = lastProcessedTrainingWeek;
            }

            internal PreparedPublication WithRuntimeState(
                Guid evidenceAuthorityEpoch,
                long consumptionLedgerRevision,
                long technologyRegistryRevision,
                IDictionary<Guid, AIModelContributionSettlement> taskContributionSettlements,
                AIModelWorkAllocationLedger workAllocationLedger)
            {
                return new PreparedPublication(
                    Models,
                    Projects,
                    TrainingContributions,
                    TrainingContributionSources,
                    TrainingContributionIds,
                    TrainingContributionConsumption,
                    TechnologyProjects,
                    TaskContributions,
                    TaskContributionSources,
                    TaskContributionIds,
                    TaskAssignments,
                    evidenceAuthorityEpoch,
                    consumptionLedgerRevision,
                    technologyRegistryRevision,
                    new Dictionary<Guid, AIModelContributionSettlement>(
                        taskContributionSettlements),
                    workAllocationLedger,
                    ModelSequence,
                    ProjectSequence,
                    BaseComputeCapacity,
                    LastProcessedTrainingWeek);
            }
        }

        internal decimal DefaultComputeCapacity => _defaultComputeCapacity;

        internal static AIModelManagerState EmptyState(decimal baseComputeCapacity = 1m)
        {
            return new AIModelManagerState(
                Array.Empty<AIModel>(),
                Array.Empty<AIModelTrainingProject>(),
                new Dictionary<int, string>(),
                0,
                0,
                Array.Empty<AIModelTrainingContribution>(),
                baseComputeCapacity);
        }

        internal sealed class AIModelManagerState
        {
            public AIModel[] Models { get; }
            public AIModelTrainingProject[] Projects { get; }
            public Dictionary<int, string> Assignments { get; }
            public int ModelSequence { get; }
            public int ProjectSequence { get; }
            public AIModelTrainingContribution[] TrainingContributions { get; }
            public decimal BaseComputeCapacity { get; }
            public AIModelTrainingWeekIdentity? LastProcessedTrainingWeek { get; }
            public Dictionary<Guid, decimal> TrainingContributionConsumption { get; }
            public AIModelTaskAssignment[] TaskAssignments { get; }
            public AIModelTaskContribution[] TaskContributions { get; }
            public Dictionary<string, AIModelProjectTechnologyState> TechnologyProjects { get; }
            public AIStudioAssignmentManager.AIStudioAssignmentState AIStudioState { get; }
            public JToken AIStudioPayload { get; }
            public bool AIStudioPayloadRequired { get; }

            public AIModelManagerState(
                IEnumerable<AIModel> models,
                IEnumerable<AIModelTrainingProject> projects,
                IDictionary<int, string> assignments,
                int modelSequence,
                int projectSequence,
                IEnumerable<AIModelTrainingContribution> trainingContributions = null,
                decimal baseComputeCapacity = 1m,
                AIModelTrainingWeekIdentity? lastProcessedTrainingWeek = null,
                IDictionary<Guid, decimal> trainingContributionConsumption = null,
                JToken aiStudioPayload = null,
                AIStudioAssignmentManager.AIStudioAssignmentState aiStudioState = null,
                bool aiStudioPayloadRequired = false,
                IEnumerable<AIModelTaskAssignment> taskAssignments = null,
                IEnumerable<AIModelTaskContribution> taskContributions = null,
                IDictionary<string, AIModelProjectTechnologyState> technologyProjects = null)
            {
                if (baseComputeCapacity <= 0m)
                    throw new ArgumentOutOfRangeException(nameof(baseComputeCapacity));
                Models = models.ToArray();
                Projects = projects.ToArray();
                Assignments = new Dictionary<int, string>(assignments);
                ModelSequence = modelSequence;
                ProjectSequence = projectSequence;
                TrainingContributions = (trainingContributions ??
                    Enumerable.Empty<AIModelTrainingContribution>()).ToArray();
                BaseComputeCapacity = baseComputeCapacity;
                LastProcessedTrainingWeek = lastProcessedTrainingWeek;
                TrainingContributionConsumption = new Dictionary<Guid, decimal>(
                    trainingContributionConsumption ??
                    new Dictionary<Guid, decimal>());
                TaskAssignments = (taskAssignments ??
                    Enumerable.Empty<AIModelTaskAssignment>()).ToArray();
                TaskContributions = (taskContributions ??
                    Enumerable.Empty<AIModelTaskContribution>()).ToArray();
                TechnologyProjects = new Dictionary<string, AIModelProjectTechnologyState>(
                    technologyProjects ??
                    new Dictionary<string, AIModelProjectTechnologyState>(),
                    StringComparer.Ordinal);
                AIStudioPayload = aiStudioPayload?.DeepClone();
                AIStudioState = aiStudioState ??
                    AIStudioAssignmentManager.AIStudioAssignmentState.Empty;
                AIStudioPayloadRequired = aiStudioPayloadRequired;
            }

            public AIModelManagerState WithAIStudio(
                AIStudioAssignmentManager.AIStudioAssignmentState aiStudioState,
                JToken aiStudioPayload)
            {
                return new AIModelManagerState(
                    Models,
                    Projects,
                    Assignments,
                    ModelSequence,
                    ProjectSequence,
                    TrainingContributions,
                    BaseComputeCapacity,
                    LastProcessedTrainingWeek,
                    TrainingContributionConsumption,
                    aiStudioPayload,
                    aiStudioState,
                    AIStudioPayloadRequired,
                    TaskAssignments,
                    TaskContributions,
                    TechnologyProjects);
            }

            internal AIModelManagerState CreateSerializationSnapshot()
            {
                var studioState = new AIStudioAssignmentManager.AIStudioAssignmentState(
                    AIStudioState.Bindings,
                    AIStudioState.Assignments,
                    AIStudioState.AssignmentSequence);
                return new AIModelManagerState(
                    Models,
                    Projects,
                    Assignments,
                    ModelSequence,
                    ProjectSequence,
                    TrainingContributions,
                    BaseComputeCapacity,
                    LastProcessedTrainingWeek,
                    TrainingContributionConsumption,
                    AIStudioPayload,
                    studioState,
                    AIStudioPayloadRequired,
                    TaskAssignments,
                    TaskContributions,
                    TechnologyProjects);
            }
        }

        private static bool IsEmptyAIStudioPayload(JToken token)
        {
            return token is JObject data &&
                data["StateVersion"]?.Type == JTokenType.Integer &&
                (data["StateVersion"].Value<int>() == 1 ||
                 data["StateVersion"].Value<int>() == 2) &&
                data["AssignmentSequence"]?.Type == JTokenType.Integer &&
                data["AssignmentSequence"].Value<int>() == 0 &&
                data["ProjectBindings"] is JArray bindings &&
                bindings.Count == 0 &&
                data["ModelAssignments"] is JArray assignments &&
                assignments.Count == 0;
        }
    }
}
