using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public interface IAIStudioProjectResolver
    {
        AIStudioProjectResolution Resolve(int vanillaGameId);
    }

    public sealed class AIStudioProjectResolution
    {
        public int VanillaGameId { get; }
        public int? OwnerCompanyId { get; }
        public AIStudioProjectStatus Status { get; }

        public AIStudioProjectResolution(
            int vanillaGameId,
            int? ownerCompanyId,
            AIStudioProjectStatus status)
        {
            VanillaGameId = vanillaGameId;
            OwnerCompanyId = ownerCompanyId;
            Status = status;
        }
    }

    public sealed class AIStudioEligibilityValidator
    {
        private readonly IPlayerCompanyContextProvider _contextProvider;
        private readonly IAIStudioProjectResolver _projectResolver;
        private readonly AIModelManager _modelManager;
        private readonly AIStudioWorkflowSupportCatalog _workflowCatalog;

        public AIStudioEligibilityValidator(
            IPlayerCompanyContextProvider contextProvider,
            IAIStudioProjectResolver projectResolver,
            AIModelManager modelManager,
            AIStudioWorkflowSupportCatalog workflowCatalog)
        {
            _contextProvider = contextProvider ??
                throw new ArgumentNullException(nameof(contextProvider));
            _projectResolver = projectResolver ??
                throw new ArgumentNullException(nameof(projectResolver));
            _modelManager = modelManager ??
                throw new ArgumentNullException(nameof(modelManager));
            _workflowCatalog = workflowCatalog ??
                throw new ArgumentNullException(nameof(workflowCatalog));
        }

        public bool TryValidateProject(
            int vanillaGameId,
            bool requireInDevelopment,
            out AIStudioProjectKey key,
            out AIStudioProjectResolution resolution,
            out AIStudioOperationStatus status,
            out string error)
        {
            key = default(AIStudioProjectKey);
            resolution = null;
            status = AIStudioOperationStatus.InvalidInput;
            error = null;

            if (vanillaGameId < 0)
            {
                error = "Vanilla game ID must be nonnegative.";
                return false;
            }

            PlayerCompanyContextResult context;
            try
            {
                context = _contextProvider.Resolve();
            }
            catch (Exception ex)
            {
                status = AIStudioOperationStatus.ContextUnavailable;
                error = $"Player-company context resolution failed: {ex.Message}";
                return false;
            }

            if (context == null || !context.IsAvailable ||
                !context.CampaignId.HasValue || context.CampaignId.Value == Guid.Empty ||
                !context.CompanyId.HasValue || context.CompanyId.Value <= 0)
            {
                status = AIStudioOperationStatus.ContextUnavailable;
                error = $"Player-company context is unavailable ({context?.Status.ToString() ?? "missing result"}).";
                return false;
            }

            try
            {
                resolution = _projectResolver.Resolve(vanillaGameId);
            }
            catch (Exception ex)
            {
                status = AIStudioOperationStatus.ProjectUnavailable;
                error = $"Vanilla project resolution failed: {ex.Message}";
                return false;
            }

            if (resolution == null ||
                resolution.VanillaGameId != vanillaGameId ||
                resolution.Status == AIStudioProjectStatus.Missing ||
                resolution.Status == AIStudioProjectStatus.Unverifiable ||
                !Enum.IsDefined(typeof(AIStudioProjectStatus), resolution.Status))
            {
                status = AIStudioOperationStatus.ProjectUnavailable;
                error = "The vanilla game project is missing or its identity/status cannot be verified.";
                return false;
            }

            if (!resolution.OwnerCompanyId.HasValue ||
                resolution.OwnerCompanyId.Value <= 0 ||
                resolution.OwnerCompanyId.Value != context.CompanyId.Value)
            {
                status = AIStudioOperationStatus.IdentityMismatch;
                error = "The vanilla game project is not verifiably owned by the current player company.";
                return false;
            }

            if (requireInDevelopment &&
                resolution.Status != AIStudioProjectStatus.InDevelopment)
            {
                status = AIStudioOperationStatus.ProjectNotEligible;
                error = $"The vanilla game project is {resolution.Status}, not in development.";
                return false;
            }

            key = new AIStudioProjectKey(
                context.CampaignId.Value,
                context.CompanyId.Value,
                vanillaGameId);
            status = AIStudioOperationStatus.Succeeded;
            return true;
        }

        public bool TryValidateModelVersion(
            string modelId,
            string versionId,
            AIStudioWorkCategory workCategory,
            PlayerCompanyContextResult context,
            out AIModel model,
            out AIModelVersion version,
            out AIStudioOperationStatus status,
            out string error)
        {
            model = null;
            version = null;
            status = AIStudioOperationStatus.InvalidInput;
            error = null;
            if (!AIModelCatalog.IsValidIdentifier(modelId) ||
                !AIModelCatalog.IsValidIdentifier(versionId) ||
                !Enum.IsDefined(typeof(AIStudioWorkCategory), workCategory))
            {
                error = "Model, exact version, and supported workflow identifiers must be valid.";
                return false;
            }

            if (!_modelManager.TryGetOwnedModel(modelId, out model, out error))
            {
                model = null;
                status = AIStudioOperationStatus.ModelUnavailable;
                return false;
            }
            AIModel ownedModel = model;
            return TryValidateModelVersion(
                ownedModel,
                versionId,
                workCategory,
                context,
                out model,
                out version,
                out status,
                out error);
        }

        internal bool TryValidateModelVersion(
            AIModel candidateModel,
            string versionId,
            AIStudioWorkCategory workCategory,
            PlayerCompanyContextResult context,
            out AIModel model,
            out AIModelVersion version,
            out AIStudioOperationStatus status,
            out string error)
        {
            model = null;
            version = null;
            status = AIStudioOperationStatus.InvalidInput;
            error = null;
            if (candidateModel == null ||
                !AIModelCatalog.IsValidIdentifier(versionId) ||
                !Enum.IsDefined(typeof(AIStudioWorkCategory), workCategory))
            {
                error = "Model, exact version, and supported workflow identifiers must be valid.";
                return false;
            }

            if (context == null ||
                !AIModelOwnershipValidator.IsOwnedBy(candidateModel, context))
            {
                status = AIStudioOperationStatus.IdentityMismatch;
                error = "The model is not owned by the current campaign and company.";
                return false;
            }
            if (!_workflowCatalog.Supports(candidateModel.TypeId, workCategory))
            {
                status = AIStudioOperationStatus.UnsupportedWorkflow;
                error = "The model specialization does not support the requested studio workflow.";
                return false;
            }

            foreach (AIModelVersion candidate in candidateModel.Versions)
            {
                if (string.Equals(candidate.VersionId, versionId, StringComparison.Ordinal))
                {
                    version = candidate;
                    break;
                }
            }

            if (version == null)
            {
                status = AIStudioOperationStatus.VersionUnavailable;
                error = $"Released model version '{versionId}' does not exist.";
                return false;
            }

            if (!string.Equals(version.ModelId, candidateModel.ModelId, StringComparison.Ordinal) ||
                !string.Equals(version.SpecializationId, candidateModel.TypeId, StringComparison.Ordinal) ||
                !AIModelOwnershipValidator.IsOwnedBy(
                    version.CampaignId,
                    version.OwnerCompanyId,
                    context) ||
                version.Evaluation == null ||
                !version.Evaluation.Passed ||
                !string.Equals(
                    version.Evaluation.ResultId,
                    version.EvaluationResultId,
                    StringComparison.Ordinal))
            {
                version = null;
                status = AIStudioOperationStatus.VersionUnavailable;
                error = "The selected model version is not a verified released version with a passing evaluation.";
                return false;
            }

            model = candidateModel;
            status = AIStudioOperationStatus.Succeeded;
            return true;
        }

    }
}
